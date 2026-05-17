
using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
/// <summary>
/// 卡牌效果处理器 - 执行各种卡牌效果
/// </summary>
public class CardEffectHandler : MonoBehaviour
{
    /// <summary>
    /// 执行卡牌效果
    /// </summary>
    public static string ExecuteCardEffect(PlayerData player, CardData card)
    {
        if (player == null || card == null) return "执行失败";
        string result = "";

        switch (card.effectType)
        {
            // ========== 普通卡牌效果 ==========
            case CardEffectType.GainMoney:
                player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, player.money + card.value);
                result = $"获得 {card.value} 元钱";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, $"使用卡片获得 {card.value} 元", card.value, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.LoseMoney:
                if (HasBuff(player, BuffType.Shield))
                {
                    player.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.Shield);
                    result = "护盾抵挡了损失金钱的效果";
                }
                else
                {
                    PlayerMovement pm = player.GetComponent<PlayerMovement>();
                    if (pm != null)
                    {
                        int lossAmount = card.value;
                        pm.CheckHpExchange(lossAmount, () => {
                            player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, player.money - lossAmount);
                        }, () => {
                            player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, Mathf.Max(0, player.money - lossAmount));
                        });
                        result = $"尝试支付 {card.value} 元钱";
                    }
                    else
                    {
                        player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, player.money - card.value);
                        result = $"损失 {card.value} 元钱";
                        ActionLogManager.Log(player.playerName, ActionType.UseCard, $"使用卡片损失 {card.value} 元", card.value, player.photonView.Owner.ActorNumber);
                    }
                }
                break;
            case CardEffectType.GainHp:
                player.photonView.RPC("RPC_UpdateHp", RpcTarget.All, player.hp + card.value);
                result = $"获得 {card.value} 点生命值";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, $"使用卡片恢复 {card.value} 点生命", card.value, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.LoseHp:
                if (HasBuff(player, BuffType.Shield))
                {
                    player.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.Shield);
                    result = "护盾抵挡了损失生命的效果";
                }
                else
                {
                    player.photonView.RPC("RPC_UpdateHp", RpcTarget.All, player.hp - card.value);
                    result = $"损失 {card.value} 点生命值";
                    ActionLogManager.Log(player.playerName, ActionType.UseCard, $"使用卡片损失 {card.value} 点生命", card.value, player.photonView.Owner.ActorNumber);
                }
                break;
            // ========== 特殊卡牌效果 ==========
            case CardEffectType.StopTurn:
                // 检查白金免坑效果
                if (HasBuff(player, BuffType.BaiJinMianKeng))
                {
                    // 白金免坑抵消止步效果
                    player.baiJinMianKengRemainingTimes--;
                    if (player.baiJinMianKengRemainingTimes <= 0)
                    {
                        RemoveBuff(player, BuffType.BaiJinMianKeng);
                    }
                    else
                    {
                        player.photonView.RPC("RPC_SetBaiJinMianKengTimes", RpcTarget.All, player.baiJinMianKengRemainingTimes);
                    }
                    result = "白金免坑卡抵消了禁足的止步效果！";
                    break;
                }

                player.photonView.RPC("RPC_SetStopTurns", RpcTarget.All, 1);
                result = "该玩家一回合无法操作";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用禁足卡，目标玩家一回合无法操作", 0, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.ExtraDice:
                AddBuff(player, BuffType.ExtraDice);
                result = "获得额外掷骰子的机会";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用额外掷骰卡", 0, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.MoveForward:
                var movement = player.GetComponent<PlayerMovement>();
                if (movement != null)
                {
                    player.photonView.RPC("RPC_ExecuteMoveForward", RpcTarget.All, card.value);
                }
                result = $"前进 {card.value} 格";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, $"使用前进卡前进 {card.value} 格", card.value, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.FreeRent:
                AddBuff(player, BuffType.FreeRent);
                result = "本回合免除租金";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用免租卡", 0, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.DoubleIncome:
                AddBuff(player, BuffType.DoubleIncome);
                result = "本回合收入翻倍";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用收入翻倍卡", 0, player.photonView.Owner.ActorNumber);
                break;
            // ========== 道具卡牌效果 ==========
            case CardEffectType.Shield:
                AddBuff(player, BuffType.Shield);
                result = "获得护盾，抵挡一次负面效果";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用护盾卡", 0, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.SpeedUp:
                AddBuff(player, BuffType.SpeedUp);
                result = "获得加速，移动速度提升";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用加速卡", 0, player.photonView.Owner.ActorNumber);
                break;
            case CardEffectType.LuckyCard:
                AddBuff(player, BuffType.LuckyCard);
                result = "获得幸运卡，下次抽卡必定获得正面效果";
                ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用幸运卡", 0, player.photonView.Owner.ActorNumber);
                break;
            // ========== 黑卡效果 ==========
            case CardEffectType.BlackCard:
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        // 主机统一随机选玩家，避免不同步
                        PlayerData[] allPlayers = PlayerData.GetAllPlayers();
                        List<PlayerData> others = new List<PlayerData>();
                        foreach (var p in allPlayers)
                        {
                            if (p != null && p != player && p.gameObject.activeSelf) others.Add(p);
                        }
                        if (others.Count > 0)
                        {
                            // 随机选一个
                            int randomIndex = Random.Range(0, others.Count);
                            PlayerData target = others[randomIndex];
                            // 同步目标玩家ActorNumber给所有客户端执行传送
                            if (target.photonView != null && target.photonView.Owner != null)
                            {
                                player.photonView.RPC("RPC_SyncBlackCardTarget", RpcTarget.All, target.photonView.Owner.ActorNumber);
                            }
                        }
                    }
                    result = "随机拉了一个兄弟到你身边！";
                    ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用黑卡随机拉了一名玩家", 0, player.photonView.Owner.ActorNumber);
                    ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用黑卡随机拉了一名玩家", 0, player.photonView.Owner.ActorNumber);
                    break;
                }
            // ========== 阎王帖效果（独立作用域） ==========
            case CardEffectType.YanWangTie:
                {
                    // 先检查有没有玩家在天堂
                    bool hasHeavenPlayer = false;
                    PlayerData[] allPlayers = PlayerData.GetAllPlayers();
                    foreach (var p in allPlayers)
                    {
                        var move = p.GetComponent<PlayerMovement>();
                        if (move != null && move.isInHeaven)
                        {
                            hasHeavenPlayer = true;
                            break;
                        }
                    }
                    if (!hasHeavenPlayer)
                    {
                        result = "没有玩家在天堂，无法使用阎王帖！";
                        return result;
                    }
                    // 有天堂玩家，弹出选择UI
                    var selfMovement = player.GetComponent<PlayerMovement>();
                    if (selfMovement != null)
                    {
                        selfMovement.ShowYanWangPlayerSelect(player);
                    }
                    result = "选择要抓回的天堂玩家！";
                    break;
                }
            case CardEffectType.TianShen:
                {
                    PlayerMovement localPM = PlayerMovement.GetLocalPlayerMovement();
                    localPM.eventUI.SetActive(true);
                    localPM.tileTitleText.text = "天神卡使用";
                    localPM.tileDescText.text = "请选择你要激活的效果：";
                    localPM.ClearOrphanageButtons();
                    //修复：先标记卡片为"已使用"，在选择回调中才真正处理
                    bool[] effectSelected = new bool[1];
                    // 给自己加跳过地狱的Buff
                    GameObject btnSelf = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                    Text textSelf = btnSelf.GetComponentInChildren<Text>();
                    textSelf.text = "给自己：下次自动跳过地狱";
                    Button btnSelfBtn = btnSelf.GetComponent<Button>();
                    btnSelfBtn.onClick.AddListener(() => {
                        player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHellOnce);
                        ActionLogManager.Log(player.playerName, ActionType.UseCard,
                            "使用天神卡给自己添加了跳过地狱Buff！");
                        localPM.ClearOrphanageButtons();
                        localPM.eventUI.SetActive(false);
                        effectSelected[0] = true;
                    });
                    // 选玩家加跳过天堂的Buff
                    GameObject btnOther = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                    Text textOther = btnOther.GetComponentInChildren<Text>();
                    textOther.text = "给其他玩家：下次自动跳过天堂";
                    Button btnOtherBtn = btnOther.GetComponent<Button>();
                    btnOtherBtn.onClick.AddListener(() => {
                        localPM.ClearOrphanageButtons();
                        localPM.tileDescText.text = "请选择要生效的玩家：";
                        foreach (var targetPlayer in PlayerData.GetAllPlayers())
                        {
                            if (targetPlayer == null || targetPlayer == player) continue; //修复：排除自己
                            GameObject btn = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                            Text btnText = btn.GetComponentInChildren<Text>();
                            btnText.text = $"给 {targetPlayer.playerName} 生效";
                            Button targetBtn = btn.GetComponent<Button>();
                            PlayerData captured = targetPlayer;
                            targetBtn.onClick.AddListener(() => {
                                captured.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHeavenOnce);
                                ActionLogManager.Log(captured.playerName, ActionType.UseCard,
                                    $"被{player.playerName}使用了天神卡，获得跳过天堂Buff！");
                                localPM.ClearOrphanageButtons();
                                localPM.eventUI.SetActive(false);
                                effectSelected[0] = true;
                            });
                        }
                    });
                    //修复：通知UseCard此卡片需要异步处理，不要立即移除
                    result = "ASYNC_TIANSHEN";
                    return result;
                }
            case CardEffectType.BaiJinMianKeng:
                {
                    AddBuff(player, BuffType.BaiJinMianKeng);
                    player.photonView.RPC("RPC_SetBaiJinMianKengTimes", RpcTarget.All, 2);
                    result = "获得白金免坑效果，可抵挡2次止步倒退效果！";
                    ActionLogManager.Log(player.playerName, ActionType.UseCard, "使用白金免坑卡，可抵挡2次止步倒退", 0, player.photonView.Owner.ActorNumber);
                    break;
                }
            case CardEffectType.BlackGold:
                {
                    //修复：RPC_AddBuff只接受1个参数，移除多余的参数
                    player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BlackGoldFreeRent);
                    // 初始化免租次数
                    player.photonView.RPC("RPC_SetBlackGoldFreeRentTimes", RpcTarget.All, 2);
                    // 下次摇骰子+1步
                    player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BlackGoldAddStep);
                    ActionLogManager.Log(player.playerName, ActionType.UseCard,
                        "使用黑金卡！获得2次免租和下次骰子+1步！");
                    Debug.Log("黑金卡生效：免2次交租，下次骰子+1步！");
                    result = "黑金卡使用成功！";
                }
                break;
        }
        // 刷新UI，调用PlayerMovement的刷新方法
        var playerMovement = player.GetComponent<PlayerMovement>();
        if (playerMovement != null)
            playerMovement.RefreshPlayerInfo();
        return result;
    }
    // 检查玩家是否拥有指定的Buff
    static bool HasBuff(PlayerData player, BuffType buff)
    {
        return player != null && player.buffs.Contains(buff);
    }
    //给玩家添加Buff
    static void AddBuff(PlayerData player, BuffType buff)
    {
        if (player != null && !player.buffs.Contains(buff))
        {
            player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)buff);
        }
    }
    // 移除玩家的Buff
    static void RemoveBuff(PlayerData player, BuffType buff)
    {
        if (player != null && player.buffs.Contains(buff))
        {
            player.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)buff);
        }
    }
}