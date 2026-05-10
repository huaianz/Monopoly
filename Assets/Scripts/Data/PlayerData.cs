
using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using System.Linq;
using UnityEngine.UI;
public class PlayerData : MonoBehaviourPun, IPunObservable
{
    [Header("玩家信息")]
    public int playerId;
    public string playerName;
    public int currentGridIndex;
    public int money = 5000;
    public int hp = 3;
    public int baseStep = 1;
    public bool isInLifeDeathArea;
    [Header("回合状态")]
    public bool IsRoll = true;
    public bool isMoving;
    [Header("Buff和地产")]
    public List<BuffType> buffs = new List<BuffType>();
    public List<int> ownedPropertyIds = new List<int>();
    public int stopTurnsRemaining = 0;
    public List<CardData> playerBackpack = new List<CardData>();
    public int breakFortuneRemainingTimes = 0;
    public int stopRemainingTurns = 0;
    public bool nextStepDouble = false;
    public bool hasNoDamageFlipCard = false;
    public int linkedPlayerActorNumber = -1;
    public int baiJinMianKengRemainingTimes = 0;
    // 新增字段
    public int blackGoldFreeRentRemainingTimes = 0;
    // ✅ 新增：标记是否可以额外投掷一次骰子（爱我吗事件奖励）
    public bool canRollExtraDice = false;


    private void Start()
    {
        if (photonView != null && photonView.Owner != null)
        {
            // ✅ 初始化时设置一次昵称即可，不需要每帧更新
            playerName = photonView.Owner.NickName;
        }
        if (UIManager.Instance != null)
        {
            UIManager.Instance.AddPlayerInfoItem(this);
        }
    }

    // ✅ 删除原来的Update方法，原来的每帧覆盖昵称会导致同步冲突
    // 原来的Update方法每帧检查昵称，浪费性能还会覆盖同步数据，删除它！

    public void CheckMoney() { money = Mathf.Max(0, money); }
    public void CheckHp()
    {
        hp = Mathf.Max(0, hp);
        if (hp <= 0)
        {
            photonView.RPC("RPC_PlayerEliminate", RpcTarget.All, photonView.Owner.ActorNumber);
        }
    }

    #region RPC方法
    [PunRPC]
    public void RPC_SetIsRoll(bool value)
    {
        IsRoll = value;
        Debug.Log($"[RPC_SetIsRoll] 玩家 {playerName} 的 IsRoll 状态为 {value}");
    }

    [PunRPC]
    public void RPC_SetStopTurns(int value)
    {
        stopTurnsRemaining = value;
        Debug.Log($"[RPC_SetStopTurns] 玩家 {playerName} 的停止回合数变为 {value}");
    }

    [PunRPC]
    public void RPC_UpdateMoney(int newMoney, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的金钱");
            return;
        }
        money = newMoney;
        CheckMoney();
        Debug.Log($"[RPC_UpdateMoney] 玩家 {playerName} 的金钱变为 {money}");
        if (UIManager.Instance != null)
            UIManager.Instance.RefreshPlayerInfo(this);
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.CheckGameOver();
        }
    }

    [PunRPC]
    public void RPC_PlayerEliminate(int actorNumber)
    {
        PlayerData eliminated = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView.Owner.ActorNumber == actorNumber)
            {
                eliminated = p;
                break;
            }
        }
        if (eliminated != null)
        {
            eliminated.gameObject.SetActive(false);
            Debug.Log($"玩家 {eliminated.playerName} 破产淘汰！");

            // ✅ 核心修复：由主机统一处理回合结束，避免客户端RPC丢失
            if (PhotonNetwork.IsMasterClient
                && NetworkManager.Instance != null
                && NetworkManager.Instance.IsCurrentTurnPlayer(actorNumber))
            {
                // 主机直接结束回合，不需要等客户端调用
                NetworkManager.Instance.EndTurn();
            }

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.CheckGameOver();
            }
        }
    }


    // ✅ 新增：设置额外投掷骰子标志的RPC（带权限校验）
    [PunRPC]
    public void RPC_SetCanRollExtraDice(bool value, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能修改此状态，防止作弊
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的额外投掷状态");
            return;
        }
        canRollExtraDice = value;
        Debug.Log($"[RPC_SetCanRollExtraDice] 玩家 {playerName} 的额外投掷状态变为 {value}");
    }

    [PunRPC]
    public void RPC_UpdateHp(int newHp, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的生命");
            return;
        }
        hp = newHp;
        CheckHp();
        Debug.Log($"[RPC_UpdateHp] 玩家 {playerName} 的生命变为 {hp}");
        if (UIManager.Instance != null)
            UIManager.Instance.RefreshPlayerInfo(this);
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.CheckGameOver();
        }
    }

    [PunRPC]
    public void RPC_AddProperty(int id, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的地产");
            return;
        }
        if (!ownedPropertyIds.Contains(id))
        {
            ownedPropertyIds.Add(id);
            Debug.Log($"[RPC_AddProperty] 玩家 {playerName} 获得地产 {id}");
            // ✅ 新增：强制刷新所有客户端的地产UI
            if (UIManager.Instance != null)
            {
                // 刷新玩家信息面板
                UIManager.Instance.RefreshAllPlayerInfo();
                // 刷新地图上的地产格子视觉效果
                UIManager.Instance.RefreshAllPropertyGridUI();
            }
        }
    }

    [PunRPC]
    public void RPC_RemoveProperty(int id, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的地产");
            return;
        }
        if (ownedPropertyIds.Remove(id))
        {
            Debug.Log($"[RPC_RemoveProperty] 玩家 {playerName} 失去地产 {id}");

            // ✅ 新增：强制刷新所有客户端的地产UI
            if (UIManager.Instance != null)
            {
                UIManager.Instance.RefreshAllPlayerInfo();
                UIManager.Instance.RefreshAllPropertyGridUI();
            }
        }
    }

    [PunRPC]
    public void RPC_AddBuff(int buffInt)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        BuffType buff = (BuffType)buffInt;
        if (!buffs.Contains(buff))
        {
            buffs.Add(buff);
            Debug.Log($"[RPC_AddBuff] 玩家 {playerName} 获得Buff {buff}");
        }
    }

    // ✅ 修复：给RPC_RemoveBuff加上权限校验
    [PunRPC]
    public void RPC_RemoveBuff(int buffInt, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能删除Buff
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的Buff");
            return;
        }
        BuffType buff = (BuffType)buffInt;
        if (buffs.Remove(buff))
        {
            Debug.Log($"[RPC_RemoveBuff] 玩家 {playerName} 失去Buff {buff}");
        }
    }

    // ✅ 修复：给RPC_AddCardToBackpack加上权限校验
    [PunRPC]
    public void RPC_AddCardToBackpack(string cardJson, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能给自己加卡片
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图给 {playerName} 添加卡片");
            return;
        }
        CardData card = JsonUtility.FromJson<CardData>(cardJson);
        playerBackpack.Add(card);
        Debug.Log($"[{playerName}] 获得卡片：{card.cardName}，背包总数：{playerBackpack.Count}");
        if (UIManager.Instance != null && photonView.IsMine)
        {
            UIManager.Instance.UpdatePlayerBackpackUI(this);
        }
    }

    // ✅ 修复：给RPC_RemoveCardFromBackpack加上权限校验
    [PunRPC]
    public void RPC_RemoveCardFromBackpack(int cardIndex, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能删除自己的卡片
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图删除 {playerName} 的卡片");
            return;
        }
        if (cardIndex >= 0 && cardIndex < playerBackpack.Count)
        {
            Debug.Log($"[{playerName}] 使用卡片：{playerBackpack[cardIndex].cardName}");
            playerBackpack.RemoveAt(cardIndex);
            if (UIManager.Instance != null && photonView.IsMine)
            {
                UIManager.Instance.UpdatePlayerBackpackUI(this);
            }
        }
    }

    [PunRPC]
    public void RPC_SetBreakFortuneTimes(int times)
    {
        breakFortuneRemainingTimes = times;
    }

    [PunRPC]
    public void RPC_SetStopRemainingTurns(int turns)
    {
        stopRemainingTurns = turns;
    }

    [PunRPC]
    public void RPC_SetNextStepDouble(bool value)
    {
        nextStepDouble = value;
    }

    [PunRPC]
    public void RPC_SetNoDamageFlipCard(bool value)
    {
        hasNoDamageFlipCard = value;
    }

    [PunRPC]
    public void RPC_SetBaiJinMianKengTimes(int times)
    {
        baiJinMianKengRemainingTimes = times;
    }

    [PunRPC]
    public void RPC_ReceiveBindRequest(int requesterActorNumber)
    {
        PlayerData requester = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView.Owner.ActorNumber == requesterActorNumber)
            {
                requester = p;
                break;
            }
        }
        if (requester == null) return;

        PlayerMovement myMovement = GetComponent<PlayerMovement>();
        if (myMovement != null && myMovement.eventUI != null)
        {
            myMovement.eventUI.SetActive(true);
            myMovement.tileTitleText.text = "绑定请求";
            myMovement.tileDescText.text = $"{requester.playerName} 想和你绑定，他进特殊地图时你会跟随他，是否同意？";

            // 清空旧按钮
            foreach (Transform child in myMovement.orphanageButtonContainer)
            {
                Destroy(child.gameObject);
            }

            GameObject agreeBtn = Instantiate(myMovement.orphanageButtonPrefab, myMovement.orphanageButtonContainer);
            agreeBtn.GetComponentInChildren<Text>().text = "同意";
            agreeBtn.GetComponent<Button>().onClick.AddListener(() => {
                requester.photonView.RPC("RPC_SetLinkedPlayer", RpcTarget.All, photonView.Owner.ActorNumber);
                myMovement.eventUI.SetActive(false);
                foreach (Transform child in myMovement.orphanageButtonContainer) Destroy(child.gameObject);
            });

            GameObject refuseBtn = Instantiate(myMovement.orphanageButtonPrefab, myMovement.orphanageButtonContainer);
            refuseBtn.GetComponentInChildren<Text>().text = "拒绝";
            refuseBtn.GetComponent<Button>().onClick.AddListener(() => {
                myMovement.eventUI.SetActive(false);
                foreach (Transform child in myMovement.orphanageButtonContainer) Destroy(child.gameObject);
            });
        }
    }

    [PunRPC]
    public void RPC_RequestAddBuff(int buffInt, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图修改 {playerName} 的状态");
            return;
        }
        if (!NetworkManager.Instance.IsCurrentTurnPlayer(info.Sender.ActorNumber))
        {
            Debug.LogWarning($"检测到恶意请求：非当前回合玩家试图使用Buff");
            return;
        }
        photonView.RPC("RPC_AddBuff", RpcTarget.All, buffInt);
    }

    [PunRPC]
    public void RPC_SetLinkedPlayer(int linkedActorNumber)
    {
        linkedPlayerActorNumber = linkedActorNumber;
        Debug.Log($"[{playerName}] 绑定了玩家 Actor:{linkedActorNumber}，有福同享有难同当！");
    }

    [PunRPC]
    public void RPC_ExchangeHpForMoney(PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning($"检测到恶意请求：{info.Sender.NickName} 试图为 {playerName} 兑换生命值");
            return;
        }

        // 确保至少保留1点生命值
        if (hp <= 1)
        {
            Debug.LogWarning($"玩家 {playerName} 生命值不足，无法兑换");
            return;
        }

        hp -= 1;
        money += 1500;
        CheckHp();

        Debug.Log($"[RPC_ExchangeHpForMoney] 玩家 {playerName} 用1点生命值换取1500元，当前生命：{hp}，金钱：{money}");

        if (UIManager.Instance != null)
            UIManager.Instance.RefreshPlayerInfo(this);
    }

    // 新增RPC方法
    [PunRPC]
    public void RPC_SetBlackGoldFreeRentTimes(int times)
    {
        blackGoldFreeRentRemainingTimes = times;
    }
    public void UseCard(int cardIndex)
    {
        if (!photonView.IsMine) return;
        if (cardIndex < 0 || cardIndex >= playerBackpack.Count) return;
        if (!NetworkManager.Instance.IsCurrentTurnPlayer(photonView.Owner.ActorNumber))
        {
            Debug.LogWarning("不是你的回合，无法使用卡片！");
            return;
        }
        CardData card = playerBackpack[cardIndex];
        string result = CardEffectHandler.ExecuteCardEffect(this, card);
        Debug.Log($"使用卡片结果：{result}");
        // ✅ 调用RPC时带上info参数，让服务端校验
        photonView.RPC("RPC_RemoveCardFromBackpack", RpcTarget.All, cardIndex);
        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseBackpack();
        }
    }
    #endregion

    #region Photon同步
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(playerName);
            stream.SendNext(money);
            stream.SendNext(hp);
            stream.SendNext(currentGridIndex);
            stream.SendNext(IsRoll);
            stream.SendNext(isMoving);
            stream.SendNext(breakFortuneRemainingTimes);
            stream.SendNext(nextStepDouble);
            stream.SendNext(stopTurnsRemaining);
            stream.SendNext(stopRemainingTurns);
            stream.SendNext(hasNoDamageFlipCard);
            stream.SendNext(ownedPropertyIds.Count);
            stream.SendNext(baiJinMianKengRemainingTimes);
            foreach (int id in ownedPropertyIds)
            {
                stream.SendNext(id);
            }
            stream.SendNext(buffs.Count);
            foreach (BuffType buff in buffs)
            {
                stream.SendNext((int)buff);
            }
            stream.SendNext(linkedPlayerActorNumber);
            stream.SendNext(playerBackpack.Count);
            foreach (var card in playerBackpack)
            {
                stream.SendNext(JsonUtility.ToJson(card));
            }
            stream.SendNext(canRollExtraDice);
        }
        else
        {
            playerName = (string)stream.ReceiveNext();
            money = (int)stream.ReceiveNext();
            hp = (int)stream.ReceiveNext();
            currentGridIndex = (int)stream.ReceiveNext();
            IsRoll = (bool)stream.ReceiveNext();
            isMoving = (bool)stream.ReceiveNext();
            breakFortuneRemainingTimes = (int)stream.ReceiveNext();
            nextStepDouble = (bool)stream.ReceiveNext();
            stopTurnsRemaining = (int)stream.ReceiveNext();
            stopRemainingTurns = (int)stream.ReceiveNext();
            hasNoDamageFlipCard = (bool)stream.ReceiveNext();
            int propCount = (int)stream.ReceiveNext();
            baiJinMianKengRemainingTimes = (int)stream.ReceiveNext();
            ownedPropertyIds.Clear();
            for (int i = 0; i < propCount; i++)
            {
                ownedPropertyIds.Add((int)stream.ReceiveNext());
            }
            int buffCount = (int)stream.ReceiveNext();
            buffs.Clear();
            for (int i = 0; i < buffCount; i++)
            {
                buffs.Add((BuffType)stream.ReceiveNext());
            }
            linkedPlayerActorNumber = (int)stream.ReceiveNext();
            int cardCount = (int)stream.ReceiveNext();
            playerBackpack.Clear();
            for (int i = 0; i < cardCount; i++)
            {
                string cardJson = (string)stream.ReceiveNext();
                playerBackpack.Add(JsonUtility.FromJson<CardData>(cardJson));
            }

            // ✅ 新增：接收额外投掷骰子标志
            canRollExtraDice = (bool)stream.ReceiveNext();
        }
    }
    #endregion

    public int GetTotalAsset()
    {
        int total = money;
        // 这里可以加上地产的价值，根据你的游戏逻辑补充
        return total;
    }

    public static PlayerData GetLocalPlayer()
    {
        foreach (var p in GetAllPlayers())
        {
            if (p != null && p.photonView.IsMine) return p;
        }
        return null;
    }

    public static PlayerData[] GetAllPlayers()
    {
        return FindObjectsOfType<PlayerData>();
    }
}