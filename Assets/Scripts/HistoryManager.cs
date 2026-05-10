using UnityEngine;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using System;

public enum HistoryActionType
{
    PlayerMove,
    BuyProperty,
    BuyBuilding,
    UseItem,
    MoneyGain,
    MoneyLoss,
    PayFine,
    PayRent,
    PlayerEliminated,
    GameEvent,
    CardDraw,
    TurnStart,
    TurnEnd,
    RollDice,
    UseCard
}

[Serializable]
public class HistoryRecord
{
    public int recordId;
    public int playerActorNumber;
    public string playerName;
    public HistoryActionType actionType;
    public string actionContent;
    public string timestamp;
    public int amount;

    public HistoryRecord(int id, int actor, string name, HistoryActionType type, string content, int amt = 0)
    {
        recordId = id;
        playerActorNumber = actor;
        playerName = name;
        actionType = type;
        actionContent = content;
        timestamp = DateTime.Now.ToString("HH:mm:ss");
        amount = amt;
    }
}

public class HistoryManager : MonoBehaviourPunCallbacks
{
    public static HistoryManager Instance;

    [Header("��ʷ��¼����")]
    public int maxHistoryCount = 50;

    private List<HistoryRecord> historyRecords = new List<HistoryRecord>();
    private int nextRecordId = 1;

    public event System.Action OnHistoryUpdated;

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

    public void AddRecord(HistoryActionType actionType, string playerName, int playerActorNumber, string content, int amount = 0)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("RPC_RequestAddRecord", RpcTarget.MasterClient,
                (int)actionType, playerName, playerActorNumber, content, amount);
            return;
        }
        AddRecordInternal(actionType, playerName, playerActorNumber, content, amount);
    }

    private void AddRecordInternal(HistoryActionType actionType, string playerName, int playerActorNumber, string content, int amount)
    {
        HistoryRecord record = new HistoryRecord(
            nextRecordId++,
            playerActorNumber,
            playerName,
            actionType,
            content,
            amount
        );

        historyRecords.Add(record);
        if (historyRecords.Count > maxHistoryCount)
            historyRecords.RemoveAt(0);

        photonView.RPC("RPC_SyncRecord", RpcTarget.All,
            record.recordId, record.playerActorNumber, record.playerName,
            (int)record.actionType, record.actionContent, record.timestamp, record.amount);
    }

    [PunRPC]
    private void RPC_RequestAddRecord(int actionTypeInt, string playerName, int playerActorNumber, string content, int amount, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (info.Sender.ActorNumber != playerActorNumber) return;
        if (NetworkManager.Instance != null &&
            !NetworkManager.Instance.IsCurrentTurnPlayer(playerActorNumber)) return;

        AddRecordInternal((HistoryActionType)actionTypeInt, playerName, playerActorNumber, content, amount);
    }

    [PunRPC]
    private void RPC_SyncRecord(int recordId, int playerActorNumber, string playerName, int actionTypeInt, string content, string timestamp, int amount)
    {
        if (historyRecords.Exists(r => r.recordId == recordId)) return;

        HistoryRecord record = new HistoryRecord(recordId, playerActorNumber, playerName, (HistoryActionType)actionTypeInt, content, amount);
        record.timestamp = timestamp;
        historyRecords.Add(record);

        if (historyRecords.Count > maxHistoryCount)
            historyRecords.RemoveAt(0);

        OnHistoryUpdated?.Invoke();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        foreach (var record in historyRecords)
        {
            photonView.RPC("RPC_SyncRecord", newPlayer,
                record.recordId, record.playerActorNumber, record.playerName,
                (int)record.actionType, record.actionContent, record.timestamp, record.amount);
        }
    }

    public List<HistoryRecord> GetAllRecords()
    {
        List<HistoryRecord> reversed = new List<HistoryRecord>(historyRecords);
        reversed.Reverse();
        return reversed;
    }

    public static void RecordRollDice(string playerName, int playerActor, int diceResult)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.RollDice, playerName, playerActor,
                string.Format("������ [{0}] ��", diceResult));
        }
    }

    public static void RecordPlayerMove(string playerName, int playerActor, string gridName)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.PlayerMove, playerName, playerActor,
                string.Format("�����ˡ�{0}��", gridName));
        }
    }

    public static void RecordBuyProperty(string playerName, int playerActor, string propertyName, int price)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.BuyProperty, playerName, playerActor,
                string.Format("�����˵ز���{0}�������� {1} Ԫ", propertyName, price), price);
        }
    }

    public static void RecordPayRent(string payerName, int payerActor, string ownerName, int amount, string propertyName)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.PayRent, payerName, payerActor,
                string.Format("�� [{0}] ֧����� {1} Ԫ��{2}��", ownerName, amount, propertyName), amount);
        }
    }

    public static void RecordGameEvent(string playerName, int playerActor, string eventName, string detail)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.GameEvent, playerName, playerActor,
                string.Format("{0}: {1}", eventName, detail));
        }
    }

    public static void RecordCardDraw(string playerName, int playerActor, string cardName)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.CardDraw, playerName, playerActor,
                string.Format("�鵽�˿�Ƭ��{0}��", cardName));
        }
    }

    public static void RecordUseCard(string playerName, int playerActor, string cardName, string effect)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.UseCard, playerName, playerActor,
                string.Format("ʹ�ÿ�Ƭ��{0}��- {1}", cardName, effect));
        }
    }

    public static void RecordTurnStart(string playerName, int playerActor, int roundNumber)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.TurnStart, playerName, playerActor,
                string.Format("�� {0} �غϿ�ʼ", roundNumber));
        }
    }

    public static void RecordMoneyChange(string playerName, int playerActor, int amount, string reason)
    {
        if (Instance == null) return;
        HistoryActionType type = amount >= 0 ? HistoryActionType.MoneyGain : HistoryActionType.MoneyLoss;
        string action = amount >= 0 ? "���" : "ʧȥ";
        Instance.AddRecord(type, playerName, playerActor,
            string.Format("{0} {1} Ԫ - {2}", action, Mathf.Abs(amount), reason), Mathf.Abs(amount));
    }

    public static void RecordPlayerEliminated(string playerName, int playerActor, string reason)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.PlayerEliminated, playerName, playerActor,
                string.Format("����̭��ԭ��{0}", reason));
        }
    }

    public static void RecordBuyBuilding(string playerName, int playerActor, string propertyName, int buildingLevel, int cost)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.BuyBuilding, playerName, playerActor,
                string.Format("�ڡ�{0}���������ȼ� {1}������ {2} Ԫ", propertyName, buildingLevel, cost), cost);
        }
    }

    public static void RecordPayFine(string playerName, int playerActor, int amount, string reason)
    {
        if (Instance != null)
        {
            Instance.AddRecord(HistoryActionType.PayFine, playerName, playerActor,
                string.Format("֧������ {0} Ԫ - {1}", amount, reason), amount);
        }
    }
}