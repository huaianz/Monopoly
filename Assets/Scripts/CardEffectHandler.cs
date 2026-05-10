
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
        Debug.Log($"[CardEffect] 对玩家 {player.playerName} 执行卡牌效果: {card.cardName}");
        switch (card.effectType)
        {
            // ========== 普通卡牌效果 ==========
            case CardEffectType.GainMoney:
                player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, player.money + card.value);
                result = $"获得 {card.value} 元钱";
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
                    }
                }
                break;
            case CardEffectType.GainHp:
                player.photonView.RPC("RPC_UpdateHp", RpcTarget.All, player.hp + card.value);
                result = $"获得 {card.value} 点生命值";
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
                // 修复：设置停止回合计数，而不是临时修改IsRoll（回合开始会重置IsRoll）
                player.photonView.RPC("RPC_SetStopTurns", RpcTarget.All, 1);
                result = "该玩家一回合无法操作";
                break;
            case CardEffectType.ExtraDice:
                AddBuff(player, BuffType.ExtraDice);
                result = "获得额外掷骰子的机会";
                break;
            case CardEffectType.MoveForward:
                // 修复：发送RPC让目标玩家自己执行移动，保证所有客户端都能看到动画
                var movement = player.GetComponent<PlayerMovement>();
                if (movement != null)
                {
                    player.photonView.RPC("RPC_ExecuteMoveForward", RpcTarget.All, card.value);
                }
                result = $"前进 {card.value} 格";
                break;
            case CardEffectType.FreeRent:
                AddBuff(player, BuffType.FreeRent);
                result = "本回合免除租金";
                break;
            case CardEffectType.DoubleIncome:
                AddBuff(player, BuffType.DoubleIncome);
                result = "本回合收入翻倍";
                break;
            // ========== 道具卡牌效果 ==========
            case CardEffectType.Shield:
                AddBuff(player, BuffType.Shield);
                result = "获得护盾，抵挡一次负面效果";
                break;
            case CardEffectType.SpeedUp:
                AddBuff(player, BuffType.SpeedUp);
                result = "获得加速，移动速度提升";
                break;
            case CardEffectType.LuckyCard:
                AddBuff(player, BuffType.LuckyCard);
                result = "获得幸运卡，下次抽卡必定获得正面效果";
                break;
            // ========== 新增：黑卡效果 ==========
            case CardEffectType.BlackCard:
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        // 主机统一随机选玩家，避免不同步
                        PlayerData[] allPlayers = PlayerData.GetAllPlayers();
                        List<PlayerData> others = new List<PlayerData>();
                        foreach (var p in allPlayers)
                        {
                            if (p != player) others.Add(p);
                        }
                        if (others.Count > 0)
                        {
                            // 随机选一个
                            int randomIndex = Random.Range(0, others.Count);
                            PlayerData target = others[randomIndex];
                            // 同步：让目标玩家移动到当前玩家的位置
                            Vector3 targetPos = player.transform.position;
                            var targetMovement = target.GetComponent<PlayerMovement>();
                            if (targetMovement != null)
                            {
                                targetMovement.photonView.RPC("RPC_TeleportToPosition", RpcTarget.All, targetPos.x, targetPos.y, targetPos.z);
                            }
                        }
                    }
                    result = "随机拉了一个兄弟到你身边！";
                    break;
                }
            // ========== 新增：阎王帖效果（独立作用域） ==========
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
                    // 选项1：给自己加跳过地狱的Buff
                    GameObject btnSelf = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                    Text textSelf = btnSelf.GetComponentInChildren<Text>();
                    textSelf.text = "给自己：下次自动跳过地狱";
                    Button btnSelfBtn = btnSelf.GetComponent<Button>();
                    btnSelfBtn.onClick.AddListener(() => {
                        player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHellOnce);
                        // 移除硬编码删除卡片的代码，UseCard会自动处理
                        localPM.ClearOrphanageButtons();
                        localPM.eventUI.SetActive(false);
                    });
                    // 选项2：选玩家加跳过天堂的Buff
                    GameObject btnOther = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                    Text textOther = btnOther.GetComponentInChildren<Text>();
                    textOther.text = "给其他玩家：下次自动跳过天堂";
                    Button btnOtherBtn = btnOther.GetComponent<Button>();
                    btnOtherBtn.onClick.AddListener(() => {
                        localPM.ClearOrphanageButtons();
                        localPM.tileDescText.text = "请选择要生效的玩家：";
                        foreach (var targetPlayer in PlayerData.GetAllPlayers())
                        {
                            if (targetPlayer == null) continue;
                            GameObject btn = Instantiate(localPM.orphanageButtonPrefab, localPM.orphanageButtonContainer);
                            Text btnText = btn.GetComponentInChildren<Text>();
                            btnText.text = $"给 {targetPlayer.playerName} 生效";
                            Button targetBtn = btn.GetComponent<Button>();
                            PlayerData captured = targetPlayer;
                            targetBtn.onClick.AddListener(() => {
                                captured.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHeavenOnce);
                                // 移除硬编码删除卡片的代码，UseCard会自动处理
                                localPM.ClearOrphanageButtons();
                                localPM.eventUI.SetActive(false);
                            });
                        }
                    });
                    return "天神卡已激活，请选择效果";
                }
            case CardEffectType.BaiJinMianKeng:
                {
                    AddBuff(player, BuffType.BaiJinMianKeng);
                    player.photonView.RPC("RPC_SetBaiJinMianKengTimes", RpcTarget.All, 2);
                    result = "获得白金免坑效果，可抵挡2次止步倒退效果！";
                    break;
                }
            case CardEffectType.BlackGold:
                {
                    // 免两次交租
                    player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BlackGoldFreeRent, 2);
                    // 初始化免租次数
                    player.photonView.RPC("RPC_SetBlackGoldFreeRentTimes", RpcTarget.All, 2);
                    // 下次摇骰子+1步
                    player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BlackGoldAddStep, 1);
                    Debug.Log("黑金卡生效：免2次交租，下次骰子+1步！");
                    result = "黑金卡使用成功！";
                }
                break;
        }
        // 刷新UI：调用PlayerMovement的刷新方法
        var playerMovement = player.GetComponent<PlayerMovement>();
        if (playerMovement != null)
            playerMovement.RefreshPlayerInfo();
        return result;
    }
    // 辅助方法：检查玩家是否拥有指定的Buff
    static bool HasBuff(PlayerData player, BuffType buff)
    {
        return player != null && player.buffs.Contains(buff);
    }
    // 辅助方法：给玩家添加Buff
    static void AddBuff(PlayerData player, BuffType buff)
    {
        if (player != null && !player.buffs.Contains(buff))
        {
            player.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)buff);
        }
    }
    // 辅助方法：移除玩家的Buff
    static void RemoveBuff(PlayerData player, BuffType buff)
    {
        if (player != null && player.buffs.Contains(buff))
        {
            player.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)buff);
        }
    }
}