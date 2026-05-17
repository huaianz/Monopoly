using Photon.Pun;
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 操作类型枚举 - 定义游戏中所有可记录的操作
/// </summary>
public enum ActionType
{
    RollDice,       // 掷骰子
    Move,           // 移动
    EnterHeaven,    // 进入天堂
    ExitHeaven,     // 离开天堂
    EnterHell,      // 进入地狱
    ExitHell,       // 离开地狱
    GainMoney,      // 获得金钱
    LoseMoney,      // 失去金钱
    GainHp,         // 获得生命
    LoseHp,         // 失去生命
    TriggerEvent,   // 触发格子事件
    UseCard,        // 使用卡片
    GetCard,        // 获得卡片（存入背包）
    BuyProperty,    // 购买地产
    PayRent,        // 交租
    StealProperty,  // 强占地产
    StopTurn,       // 止步/禁足
    ExtraDice,      // 额外掷骰
    TurnStart,      // 回合开始
    TurnEnd,        // 回合结束
    GameStart,      // 游戏开始
    Eliminated,     // 玩家淘汰
    BindPlayer,     // 绑定玩家（爱我吗事件）
    System          // 系统消息
}

/// <summary>
/// 单条操作记录数据结构
/// </summary>
[Serializable]
public class ActionLogEntry
{
    public string playerName;
    public ActionType actionType;
    public string description;
    public string timestamp;
    public int value;           // 相关数值（如金钱变化量、骰子点数等）
    public int actorNumber;     // 玩家ActorNumber，用于颜色匹配

    public ActionLogEntry(string playerName, ActionType actionType, string description, int value = 0, int actorNumber = -1)
    {
        this.playerName = playerName;
        this.actionType = actionType;
        this.description = description;
        this.value = value;
        this.actorNumber = actorNumber;
        this.timestamp = DateTime.Now.ToString("HH:mm:ss");
    }

    // 用于Json序列化的无参构造函数
    public ActionLogEntry() { }
}

/// <summary>
/// 操作历史记录管理器 - 单机管理 + Photon网络同步
/// </summary>
public class ActionLogManager : MonoBehaviourPun
{
    public static ActionLogManager Instance;

    [Header("设置")]
    public int maxLogEntries = 100;         // 最大保留记录数
    public bool showTimestamp = true;       // 是否显示时间戳

    // 操作历史列表（最新在最前面）
    private List<ActionLogEntry> actionHistory = new List<ActionLogEntry>();

    // 回调事件：当新记录添加时触发
    public static event System.Action<ActionLogEntry> OnActionLogged;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    #region 本地记录

    /// <summary>
    /// 添加一条操作记录（本地调用，自动同步给所有客户端）
    /// </summary>
    public void LogAction(string playerName, ActionType actionType, string description, int value = 0, int actorNumber = -1)
    {
        ActionLogEntry entry = new ActionLogEntry(playerName, actionType, description, value, actorNumber);
        AddEntryLocal(entry);

        // 通过网络同步给所有客户端
        if (PhotonNetwork.IsConnected && photonView != null)
        {
            string json = JsonUtility.ToJson(entry);
            photonView.RPC("RPC_SyncActionLog", RpcTarget.Others, json);
        }
    }

    /// <summary>
    /// 便捷的静态方法 - 不需要获取Instance即可记录
    /// </summary>
    public static void Log(string playerName, ActionType actionType, string description, int value = 0, int actorNumber = -1)
    {
        if (Instance != null)
        {
            Instance.LogAction(playerName, actionType, description, value, actorNumber);
        }
        else
        {
            Debug.LogWarning("[ActionLogManager] Instance为空，无法记录操作: " + description);
        }
    }

    /// <summary>
    /// 系统消息记录
    /// </summary>
    public static void LogSystem(string message)
    {
        Log("系统", ActionType.System, message);
    }

    /// <summary>
    /// 本地添加记录（不触发网络同步）
    /// </summary>
    private void AddEntryLocal(ActionLogEntry entry)
    {
        // 插入到列表头部（最新记录在最上面）
        actionHistory.Insert(0, entry);

        // 超出最大数量时移除最旧的记录
        if (actionHistory.Count > maxLogEntries)
        {
            actionHistory.RemoveAt(actionHistory.Count - 1);
        }

        // 触发UI更新事件
        OnActionLogged?.Invoke(entry);
    }

    #endregion

    #region 网络同步

    /// <summary>
    /// RPC: 接收其他客户端发送的操作记录
    /// </summary>
    [PunRPC]
    private void RPC_SyncActionLog(string entryJson)
    {
        ActionLogEntry entry = JsonUtility.FromJson<ActionLogEntry>(entryJson);
        if (entry != null)
        {
            AddEntryLocal(entry);
        }
    }

    /// <summary>
    /// RPC: 主机向新加入的玩家发送完整的历史记录
    /// </summary>
    [PunRPC]
    private void RPC_RequestFullHistory(int requesterActorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        // 将历史记录分批发送（Photon消息大小限制）
        foreach (var entry in actionHistory)
        {
            string json = JsonUtility.ToJson(entry);
            photonView.RPC("RPC_SyncActionLog", PhotonNetwork.CurrentRoom.GetPlayer(requesterActorNumber), json);
        }
    }

    /// <summary>
    /// 新加入的玩家请求完整历史记录
    /// </summary>
    public void RequestFullHistory()
    {
        if (photonView != null && PhotonNetwork.IsConnected)
        {
            photonView.RPC("RPC_RequestFullHistory", RpcTarget.MasterClient, PhotonNetwork.LocalPlayer.ActorNumber);
        }
    }

    #endregion

    #region 查询接口

    /// <summary>
    /// 获取所有操作记录（最新在前）
    /// </summary>
    public List<ActionLogEntry> GetAllLogs()
    {
        return new List<ActionLogEntry>(actionHistory);
    }

    /// <summary>
    /// 获取指定玩家的操作记录
    /// </summary>
    public List<ActionLogEntry> GetLogsByPlayer(string playerName)
    {
        return actionHistory.FindAll(e => e.playerName == playerName);
    }

    /// <summary>
    /// 获取最近N条记录
    /// </summary>
    public List<ActionLogEntry> GetRecentLogs(int count)
    {
        int actualCount = Mathf.Min(count, actionHistory.Count);
        return actionHistory.GetRange(0, actualCount);
    }

    /// <summary>
    /// 获取记录总数
    /// </summary>
    public int GetLogCount()
    {
        return actionHistory.Count;
    }

    /// <summary>
    /// 清空历史记录
    /// </summary>
    public void ClearHistory()
    {
        actionHistory.Clear();
        OnActionLogged?.Invoke(null); // 通知UI刷新
    }

    #endregion

    #region 颜色工具

    /// <summary>
    /// 获取操作类型对应的颜色（用于UI显示）
    /// </summary>
    public static Color GetActionColor(ActionType type)
    {
        switch (type)
        {
            case ActionType.RollDice: return new Color(0.3f, 0.7f, 1f);     // 浅蓝
            case ActionType.Move: return new Color(0.7f, 0.7f, 0.7f);   // 灰色
            case ActionType.EnterHeaven: return new Color(1f, 0.85f, 0.3f);    // 金色
            case ActionType.ExitHeaven: return new Color(1f, 0.9f, 0.5f);     // 浅金
            case ActionType.EnterHell: return new Color(0.8f, 0.2f, 0.2f);   // 深红
            case ActionType.ExitHell: return new Color(1f, 0.4f, 0.4f);     // 浅红
            case ActionType.GainMoney: return new Color(0.2f, 0.9f, 0.3f);   // 翠绿
            case ActionType.LoseMoney: return new Color(0.9f, 0.2f, 0.2f);   // 红色
            case ActionType.GainHp: return new Color(0.2f, 0.8f, 0.6f);   // 青绿
            case ActionType.LoseHp: return new Color(0.9f, 0.3f, 0.1f);   // 橙红
            case ActionType.TriggerEvent: return new Color(0.8f, 0.5f, 0.9f);   // 紫色
            case ActionType.UseCard: return new Color(0.4f, 0.7f, 1f);     // 天蓝
            case ActionType.GetCard: return new Color(0.5f, 0.8f, 1f);     // 淡蓝
            case ActionType.BuyProperty: return new Color(0.3f, 0.8f, 0.4f);   // 绿色
            case ActionType.PayRent: return new Color(1f, 0.5f, 0.2f);     // 橙色
            case ActionType.StealProperty: return new Color(0.9f, 0.2f, 0.5f);   // 品红
            case ActionType.StopTurn: return new Color(0.6f, 0.3f, 0.1f);   // 棕色
            case ActionType.ExtraDice: return new Color(0.2f, 0.6f, 1f);     // 亮蓝
            case ActionType.TurnStart: return new Color(1f, 1f, 0.6f);       // 淡黄
            case ActionType.TurnEnd: return new Color(0.5f, 0.5f, 0.5f);   // 深灰
            case ActionType.GameStart: return new Color(0.2f, 1f, 0.4f);     // 亮绿
            case ActionType.Eliminated: return new Color(0.3f, 0.3f, 0.3f);   // 暗灰
            case ActionType.BindPlayer: return new Color(1f, 0.4f, 0.7f);   // 粉色（绑定/爱心主题）
            case ActionType.System: return new Color(0.9f, 0.9f, 0.9f);   // 接近白色
            default: return Color.white;
        }
    }

    /// <summary>
    /// 获取操作类型的中文名称
    /// </summary>
    public static string GetActionTypeName(ActionType type)
    {
        switch (type)
        {
            case ActionType.RollDice: return "掷骰";
            case ActionType.Move: return "移动";
            case ActionType.EnterHeaven: return "进天堂";
            case ActionType.ExitHeaven: return "出天堂";
            case ActionType.EnterHell: return "进地狱";
            case ActionType.ExitHell: return "出地狱";
            case ActionType.GainMoney: return "获得";
            case ActionType.LoseMoney: return "损失";
            case ActionType.GainHp: return "回血";
            case ActionType.LoseHp: return "受伤";
            case ActionType.TriggerEvent: return "事件";
            case ActionType.UseCard: return "用卡";
            case ActionType.GetCard: return "得卡";
            case ActionType.BuyProperty: return "购地";
            case ActionType.PayRent: return "交租";
            case ActionType.StealProperty: return "强占";
            case ActionType.StopTurn: return "禁足";
            case ActionType.ExtraDice: return "额外骰";
            case ActionType.TurnStart: return "回合";
            case ActionType.TurnEnd: return "结束";
            case ActionType.GameStart: return "开局";
            case ActionType.Eliminated: return "淘汰";
            case ActionType.BindPlayer: return "绑定";
            case ActionType.System: return "系统";
            default: return "其他";
        }
    }

    #endregion
}