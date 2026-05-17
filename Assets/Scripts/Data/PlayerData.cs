
using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using System.Linq;
using UnityEngine.UI;
public class PlayerData : MonoBehaviourPun, IPunObservable
{
    // 修复：静态字典，映射 ActorNumber 到 PlayerData，支持跨场景查找
    // FindObjectsOfType 只在当前场景查找，玩家进入天堂/地狱后就找不到了
    private static Dictionary<int, PlayerData> allPlayersByActorNumber = new Dictionary<int, PlayerData>();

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
    public int stopTurnsRemaining = 0;//暂停的剩余回合数
    public List<CardData> playerBackpack = new List<CardData>();
    public int breakFortuneRemainingTimes = 0;//破财不消灾剩余回合数
    public int stopRemainingTurns = 0;//另一个停止回合数
    public bool nextStepDouble = false;//下一次步数翻倍
    public bool hasNoDamageFlipCard = false;//无伤翻卡
    public int baiJinMianKengRemainingTimes = 0;//白金免坑

    //关联的photon玩家的Actor编号，在爱我吗事件中用到
    public int linkedPlayerActorNumber = -1;

    //免利息次数
    public int blackGoldFreeRentRemainingTimes = 0;
    public bool canRollExtraDice = false;//是否有额外掷骰子机会

    public static event System.Action OnLocalPlayerTurnStart;

    // 修复：注册到静态字典，支持跨场景查找
    void Awake()
    {
        if (photonView != null && photonView.Owner != null)
        {
            int actorNumber = photonView.Owner.ActorNumber;
            allPlayersByActorNumber[actorNumber] = this;
        }
    }

    // 修复：从静态字典注销
    void OnDestroy()
    {
        if (photonView != null && photonView.Owner != null)
        {
            int actorNumber = photonView.Owner.ActorNumber;
            if (allPlayersByActorNumber.ContainsKey(actorNumber) && allPlayersByActorNumber[actorNumber] == this)
            {
                allPlayersByActorNumber.Remove(actorNumber);
            }
        }
    }

    // 修复：通过 ActorNumber 查找 PlayerData，支持跨场景
    public static PlayerData GetPlayerByActorNumber(int actorNumber)
    {
        if (allPlayersByActorNumber.TryGetValue(actorNumber, out PlayerData pd))
        {
            return pd;
        }
        return null;
    }

    private void Start()
    {
        if (photonView != null && photonView.Owner != null)
        {
            //读取玩家进入房间时设置的昵称
            playerName = photonView.Owner.NickName;
        }
        if (UIManager.Instance != null)
        {
            UIManager.Instance.AddPlayerInfoItem(this);
        }
    }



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
        if (value)
        {
            OnLocalPlayerTurnStart?.Invoke();
        }
    }

    [PunRPC]
    public void RPC_SetStopTurns(int value)
    {
        stopTurnsRemaining = value;

    }

    [PunRPC]
    public void RPC_UpdateMoney(int newMoney, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            return;
        }
        money = newMoney;
        CheckMoney();

        if (UIManager.Instance != null)
            UIManager.Instance.RefreshPlayerInfo(this);
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.CheckGameOver();
        }
    }

    //玩家淘汰的网络同步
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

            // 修复：从回合顺序列表中移除被淘汰的玩家，防止回合切换到已淘汰玩家空转
            if (NetworkManager.Instance != null)
            {
                var turnOrder = NetworkManager.Instance.turnOrderList;
                var removedPlayer = turnOrder.Find(p => p.ActorNumber == actorNumber);
                if (removedPlayer != null)
                {
                    turnOrder.Remove(removedPlayer);
                    Debug.Log($"[淘汰] 玩家 {eliminated.playerName} 已从回合列表移除");
                }
            }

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



    [PunRPC]
    public void RPC_SetCanRollExtraDice(bool value, PhotonMessageInfo info)
    {

        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            return;
        }
        canRollExtraDice = value;

    }

    [PunRPC]
    public void RPC_UpdateHp(int newHp, PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {

            return;
        }
        hp = newHp;
        CheckHp();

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

            return;
        }
        if (!ownedPropertyIds.Contains(id))
        {
            ownedPropertyIds.Add(id);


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

            return;
        }
        if (ownedPropertyIds.Remove(id))
        {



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

        }
    }


    [PunRPC]
    public void RPC_RemoveBuff(int buffInt, PhotonMessageInfo info)
    {

        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {
            return;
        }
        BuffType buff = (BuffType)buffInt;
        if (buffs.Remove(buff))
        {

        }
    }


    [PunRPC]
    public void RPC_AddCardToBackpack(string cardJson, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能给自己加卡片
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {

            return;
        }
        CardData card = JsonUtility.FromJson<CardData>(cardJson);
        playerBackpack.Add(card);

        if (UIManager.Instance != null && photonView.IsMine)
        {
            UIManager.Instance.UpdatePlayerBackpackUI(this);
        }
    }


    [PunRPC]
    public void RPC_RemoveCardFromBackpack(int cardIndex, PhotonMessageInfo info)
    {
        // 只有玩家自己或主机才能删除自己的卡片
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {

            return;
        }
        if (cardIndex >= 0 && cardIndex < playerBackpack.Count)
        {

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
    // 修复：处理目标玩家在天堂/地狱场景（跨场景）时 GetAllPlayers() 找不到的问题
    public void RPC_ReceiveBindRequest(int requesterActorNumber)
    {
        // 修复：使用 Photon 房间玩家列表查找 requester，不依赖 GetAllPlayers（跨场景找不到）
        Photon.Realtime.Player requesterPhotonPlayer = PhotonNetwork.CurrentRoom.GetPlayer(requesterActorNumber);
        if (requesterPhotonPlayer == null)
        {
            Debug.LogWarning($"[RPC_ReceiveBindRequest] 找不到请求者 ActorNumber={requesterActorNumber}");
            return;
        }

        Debug.Log($"[RPC_ReceiveBindRequest] 收到绑定请求，requester={requesterPhotonPlayer.NickName} (ActorNumber={requesterActorNumber})");

        // 修复：通过当前玩家的 photonView 调用 RPC_SetLinkedPlayer，RpcTarget.All 确保所有场景同步
        photonView.RPC("RPC_SetLinkedPlayer", RpcTarget.All, requesterActorNumber);

        // 修复：只让目标玩家（自己）显示提示UI，避免所有客户端都弹窗
        if (!photonView.IsMine) return;

        PlayerMovement myMovement = GetComponent<PlayerMovement>();
        if (myMovement != null && myMovement.eventUI != null)
        {
            myMovement.eventUI.SetActive(true);
            myMovement.tileTitleText.text = "绑定成功";
            myMovement.tileDescText.text = $"{requesterPhotonPlayer.NickName} 已与你绑定，当他进入天堂或地狱时你会跟随！";

            // 清理旧按钮
            foreach (Transform child in myMovement.orphanageButtonContainer)
            {
                Destroy(child.gameObject);
            }

            // 只显示一个确定按钮
            GameObject okBtn = Instantiate(myMovement.orphanageButtonPrefab, myMovement.orphanageButtonContainer);
            okBtn.GetComponentInChildren<Text>().text = "确定";
            okBtn.GetComponent<Button>().onClick.AddListener(() => {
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

            return;
        }
        if (!NetworkManager.Instance.IsCurrentTurnPlayer(info.Sender.ActorNumber))
        {

            return;
        }
        photonView.RPC("RPC_AddBuff", RpcTarget.All, buffInt);
    }

    [PunRPC]
    public void RPC_SetLinkedPlayer(int linkedActorNumber)
    {
        linkedPlayerActorNumber = linkedActorNumber;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView.Owner.ActorNumber == linkedActorNumber)
            {
                p.linkedPlayerActorNumber = photonView.Owner.ActorNumber;
                break;
            }
        }
    }

    [PunRPC]
    public void RPC_ExchangeHpForMoney(PhotonMessageInfo info)
    {
        if (info.Sender.ActorNumber != photonView.Owner.ActorNumber && !PhotonNetwork.IsMasterClient)
        {

            return;
        }

        // 确保至少保留1点生命值
        if (hp <= 1)
        {

            return;
        }

        hp -= 1;
        money += 1500;
        CheckHp();



        if (UIManager.Instance != null)
            UIManager.Instance.RefreshPlayerInfo(this);
    }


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

            return;
        }
        CardData card = playerBackpack[cardIndex];
        string result = CardEffectHandler.ExecuteCardEffect(this, card);

        //修复：天神卡是异步的（需要玩家选择效果），不要在此时移除卡片
        //卡片将在玩家做出选择后由CardEffectHandler的回调自动处理
        if (result == "ASYNC_TIANSHEN")
        {
            // 异步卡片，立即关闭背包，不移除卡片
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseBackpack();
            }
            // 启动协程等待玩家选择后移除卡片
            StartCoroutine(RemoveTianShenCardAfterSelection(cardIndex));
            return;
        }

        photonView.RPC("RPC_RemoveCardFromBackpack", RpcTarget.All, cardIndex);
        if (UIManager.Instance != null)
        {
            UIManager.Instance.CloseBackpack();
        }
    }

    //修复：天神卡异步选择完成后移除卡片
    System.Collections.IEnumerator RemoveTianShenCardAfterSelection(int cardIndex)
    {
        // 等待玩家做出选择（eventUI关闭表示选择完成）
        var localPM = PlayerMovement.GetLocalPlayerMovement();
        if (localPM != null)
        {
            yield return new WaitUntil(() => !localPM.eventUI.activeSelf);
        }
        else
        {
            yield return new WaitForSeconds(5f); // 超时保护
        }
        // 再次检查索引有效性（卡片列表可能已经变化）
        if (cardIndex >= 0 && cardIndex < playerBackpack.Count)
        {
            photonView.RPC("RPC_RemoveCardFromBackpack", RpcTarget.All, cardIndex);
        }
    }

    /// <summary>
    /// 黑卡目标同步RPC：主机选择目标后同步给所有客户端执行传送
    /// </summary>
    [PunRPC]
    public void RPC_SyncBlackCardTarget(int targetActorNumber)
    {
        // 找到目标玩家
        PlayerData target = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner != null
                && p.photonView.Owner.ActorNumber == targetActorNumber)
            {
                target = p;
                break;
            }
        }
        if (target == null) return;

        // 将目标玩家传送到黑卡使用者身边
        Vector3 targetPos = transform.position;
        var targetMovement = target.GetComponent<PlayerMovement>();
        if (targetMovement != null)
        {
            targetMovement.photonView.RPC("RPC_TeleportToPosition", RpcTarget.All, targetPos.x, targetPos.y, targetPos.z);
        }

        // 记录日志
        ActionLogManager.Log(target.playerName, ActionType.UseCard,
            $"被 {playerName} 的黑卡拉到身边", 0, targetActorNumber);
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
            stream.ReceiveNext(); // IsRoll已由RPC_SetIsRoll同步，忽略stream值避免竞争覆盖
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


            canRollExtraDice = (bool)stream.ReceiveNext();
        }
    }
    #endregion

    public int GetTotalAsset()
    {
        int total = money;

        // 累加所有房产的当前市场价值（sellPrice）
        // 修复：使用 MapType.Normal 获取普通地图的格子数据
        // 房产是在普通地图上购买的，即使在天堂/地狱地图中也要用普通地图的数据
        foreach (int propertyId in ownedPropertyIds)
        {
            if (MapManager.Instance == null)
                continue;

            // 使用 GetGridData 方法，指定 MapType.Normal 获取普通地图格子
            GridData grid = MapManager.Instance.GetGridData(MapType.Normal, propertyId);
            if (grid != null)
            {
                total += grid.sellPrice;  // 房产出售价计入总资产
            }
        }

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