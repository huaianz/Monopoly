using System.Collections.Generic;
using UnityEngine;
using Photon.Pun; // ✅ 新增Photon引用
using Photon.Realtime;

// ✅ 修复：继承MonoBehaviourPun，这样才能用photonView和RPC
public class CardManager : MonoBehaviourPun
{
    public static CardManager Instance;
    public List<CardData> allCards = new List<CardData>();
    public List<CardData> positiveCards = new List<CardData>();
    public List<CardData> negativeCards = new List<CardData>();

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitAllCards();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void InitAllCards()
    {
        // 你的原有初始化代码不变...
        List<CardData> normalCards = new List<CardData>();
        List<CardData> specialCards = new List<CardData>();
        List<CardData> itemCards = new List<CardData>();
        normalCards.Add(new CardData(1, "发财", "获得1000元", CardType.Normal, CardEffectType.GainMoney, 1000));
        normalCards.Add(new CardData(2, "红包", "获得2000元", CardType.Normal, CardEffectType.GainMoney, 2000));
        normalCards.Add(new CardData(3, "小零钱", "获得500元", CardType.Normal, CardEffectType.GainMoney, 500));
        normalCards.Add(new CardData(4, "意外之财", "获得3000元", CardType.Normal, CardEffectType.GainMoney, 3000));
        normalCards.Add(new CardData(5, "罚款", "扣除500元", CardType.Normal, CardEffectType.LoseMoney, 500));
        normalCards.Add(new CardData(6, "重罚", "扣除1000元", CardType.Normal, CardEffectType.LoseMoney, 1000));
        normalCards.Add(new CardData(7, "巨额罚款", "扣除2000元", CardType.Normal, CardEffectType.LoseMoney, 2000));
        normalCards.Add(new CardData(8, "治疗", "恢复1点生命", CardType.Normal, CardEffectType.GainHp, 1));
        normalCards.Add(new CardData(9, "大治疗", "恢复2点生命", CardType.Normal, CardEffectType.GainHp, 2));
        normalCards.Add(new CardData(10, "伤害", "扣除1点生命", CardType.Normal, CardEffectType.LoseHp, 1));
        normalCards.Add(new CardData(11, "重伤", "扣除2点生命", CardType.Normal, CardEffectType.LoseHp, 2));
        specialCards.Add(new CardData(12, "禁足", "停止对手一回合", CardType.Special, CardEffectType.StopTurn));
        specialCards.Add(new CardData(13, "再掷一次", "可以额外掷一次骰子", CardType.Special, CardEffectType.ExtraDice));
        specialCards.Add(new CardData(14, "跃进", "前进2格", CardType.Special, CardEffectType.MoveForward, 2));
        specialCards.Add(new CardData(15, "大跃进", "前进5格", CardType.Special, CardEffectType.MoveForward, 5));
        specialCards.Add(new CardData(16, "免租卡", "本回合免交过路费", CardType.Special, CardEffectType.FreeRent));
        specialCards.Add(new CardData(17, "双倍收入", "本回合地产收益翻倍", CardType.Special, CardEffectType.DoubleIncome));
        itemCards.Add(new CardData(18, "护盾", "抵挡一次负面事件", CardType.Item, CardEffectType.Shield));
        itemCards.Add(new CardData(19, "加速", "本回合移动速度提升", CardType.Item, CardEffectType.SpeedUp));
        itemCards.Add(new CardData(20, "幸运卡", "下次抽卡必定获得好结果", CardType.Item, CardEffectType.LuckyCard));
        itemCards.Add(new CardData(21, "黑卡", "随机拉一个兄弟到你身边", CardType.Item, CardEffectType.BlackCard));
        itemCards.Add(new CardData(22, "阎王帖", "把天堂的兄弟抓回普通起点", CardType.Item, CardEffectType.YanWangTie));
        itemCards.Add(new CardData(23, "天神卡", "使用时二选一：自己跳过一次地狱，或让任意玩家跳过一次天堂", CardType.Item, CardEffectType.TianShen));
        itemCards.Add(new CardData(24, "白金免坑卡", "允许自身不受止步倒退效果两次", CardType.Item, CardEffectType.BaiJinMianKeng, 2));
        itemCards.Add(new CardData(25, "黑金卡", "使用后：免两次交租，并且下次行走自动+1步", CardType.Item, CardEffectType.BlackGold, 1));

        allCards.AddRange(normalCards);
        allCards.AddRange(specialCards);
        allCards.AddRange(itemCards);
        positiveCards.AddRange(normalCards.FindAll(c =>
            c.effectType == CardEffectType.GainMoney ||
            c.effectType == CardEffectType.GainHp));
        positiveCards.AddRange(specialCards.FindAll(c =>
            c.effectType != CardEffectType.StopTurn));
        positiveCards.AddRange(itemCards);
        negativeCards.AddRange(normalCards.FindAll(c =>
            c.effectType == CardEffectType.LoseMoney ||
            c.effectType == CardEffectType.LoseHp));
        negativeCards.Add(new CardData(12, "禁足", "停止对手一回合", CardType.Special, CardEffectType.StopTurn));
    }

    // ✅ 新增主机端的抽卡RPC处理
    [PunRPC]
    public void RPC_RequestDrawCard(bool luckyMode, int requesterActor, PhotonMessageInfo info)
    {
        // ✅ 新增：空引用防护
        if (!PhotonNetwork.IsMasterClient) return;
        if (NetworkManager.Instance == null) return;
        if (info.Sender == null) return;

        if (!NetworkManager.Instance.IsCurrentTurnPlayer(requesterActor))
        {
            Debug.LogWarning($"非当前回合玩家请求抽卡，拒绝：{info.Sender.NickName}");
            return;
        }
        // 主机统一抽卡
        CardData card;
        if (luckyMode)
        {
            if (positiveCards.Count > 0)
            {
                int index = Random.Range(0, positiveCards.Count);
                card = positiveCards[index];
            }
            else
            {
                int index = Random.Range(0, allCards.Count);
                card = allCards[index];
            }
        }
        else
        {
            int index = Random.Range(0, allCards.Count);
            card = allCards[index];
        }

        // 把抽卡结果同步给所有客户端
        photonView.RPC("RPC_SyncDrawCardResult", RpcTarget.All, requesterActor, JsonUtility.ToJson(card));
    }

    [PunRPC]
    public void RPC_SyncDrawCardResult(int playerActor, string cardJson)
    {
        // 只在本地玩家的客户端执行翻卡动画
        if (PhotonNetwork.LocalPlayer.ActorNumber == playerActor)
        {
            PlayerData localPlayer = PlayerData.GetLocalPlayer();
            if (localPlayer != null)
            {
                CardData card = JsonUtility.FromJson<CardData>(cardJson);

                // ✅ 修复：只有道具卡（Item类型）才添加到背包，普通卡和特殊卡即时生效
                if (card.cardType == CardType.Item)
                {
                    localPlayer.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, cardJson);
                }

                // 显示翻卡动画
                PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
                if (movement != null)
                {
                    movement.ShowCardDrawResult(card);
                }
            }
        }
        else
        {
            // 非本地玩家，只有道具卡才同步添加到背包
            foreach (var p in PlayerData.GetAllPlayers())
            {
                if (p != null && p.photonView != null && p.photonView.Owner != null
                    && p.photonView.Owner.ActorNumber == playerActor)
                {
                    CardData card = JsonUtility.FromJson<CardData>(cardJson);
                    if (card.cardType == CardType.Item)
                    {
                        p.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, cardJson);
                    }
                    break;
                }
            }
        }
    }

    // ✅ 客户端调用这个方法来请求抽卡，给luckyMode加默认值，和原来的方法兼容
    public void RequestDrawCard(bool luckyMode = false)
    {
        // ✅ 新增：空引用防护
        if (PhotonNetwork.LocalPlayer == null)
        {
            Debug.LogWarning("[RequestDrawCard] LocalPlayer is null, skipping draw card");
            return;
        }
        if (photonView == null)
        {
            Debug.LogWarning("[RequestDrawCard] photonView is null");
            return;
        }

        int localActor = PhotonNetwork.LocalPlayer.ActorNumber;
        photonView.RPC("RPC_RequestDrawCard", RpcTarget.MasterClient, luckyMode, localActor);
    }

    // 原有方法保留，给本地调用用
    public CardData DrawRandomCard(bool luckyMode = false)
    {
        if (luckyMode)
        {
            if (positiveCards.Count > 0)
            {
                int index = Random.Range(0, positiveCards.Count);
                return positiveCards[index];
            }
        }
        if (allCards.Count > 0)
        {
            int index = Random.Range(0, allCards.Count);
            return allCards[index];
        }
        return null;
    }

    public CardData DrawNegativeCard()
    {
        if (negativeCards.Count > 0)
        {
            int index = Random.Range(0, negativeCards.Count);
            return negativeCards[index];
        }
        return null;
    }

    public CardData GetCardById(int id)
    {
        return allCards.Find(c => c.id == id);
    }
}