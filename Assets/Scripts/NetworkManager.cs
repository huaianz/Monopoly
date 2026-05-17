using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
public class NetworkManager : MonoBehaviourPunCallbacks
{
    public static NetworkManager Instance;
    public List<Player> turnOrderList = new List<Player>();
    public int currentTurnIndex = 0;
    public int currentTurnPlayerActorNumber = -1;
    public bool gameStarted = false;
    public int WIN_ASSET_TARGET = 50000;
    public int WIN_MAX_ROUND = 30;
    public int totalRound = 0;

    // ✅ 新增：防重复处理回合结束的标记
    private bool isProcessingTurnEnd = false;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        Debug.Log("NetworkManager 启动，自动开始游戏...");
        if (PhotonNetwork.IsMasterClient)
        {

            StartCoroutine(WaitAllPlayersLoadedAndStart());
        }
    }


    private List<int> loadedPlayers = new List<int>();
    [PunRPC]
    public void RPC_PlayerLoaded(int actorNum)
    {

        if (!loadedPlayers.Contains(actorNum))
        {
            loadedPlayers.Add(actorNum);
        }
        Debug.Log($"玩家 {PhotonNetwork.LocalPlayer.NickName} 加载完成，已加载：{loadedPlayers.Count}/{PhotonNetwork.PlayerList.Length}");
    }

    IEnumerator WaitAllPlayersLoadedAndStart()
    {
        // 先告诉主机，我自己加载完了
        photonView.RPC("RPC_PlayerLoaded", RpcTarget.MasterClient, PhotonNetwork.LocalPlayer.ActorNumber);

        // 等待所有玩家都加载完成，最多等10秒
        float waitTime = 0;
        while (waitTime < 10f)
        {
            if (loadedPlayers.Count >= PhotonNetwork.PlayerList.Length)
            {
                break;
            }
            waitTime += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        Debug.Log($"所有玩家加载完成，开始游戏！");
        InitTurnOrder();
        StartGame();
    }


    #region 玩家加入/离开
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("玩家 " + newPlayer.NickName + " 加入房间");
        ActionLogManager.LogSystem($"玩家 {newPlayer.NickName} 加入了房间");
        StartCoroutine(DelayedInitTurnOrder());
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log("玩家 " + otherPlayer.NickName + " 离开房间");
        ActionLogManager.LogSystem($"玩家 {otherPlayer.NickName} 离开了房间");
        int leftIndex = -1;
        for (int i = 0; i < turnOrderList.Count; i++)
        {
            if (turnOrderList[i].ActorNumber == otherPlayer.ActorNumber)
            {
                leftIndex = i;
                break;
            }
        }
        if (leftIndex != -1)
        {
            if (leftIndex < currentTurnIndex)
            {
                currentTurnIndex--;
            }
            // ✅ 如果离开的是当前回合玩家，直接结束他的回合
            if (leftIndex == currentTurnIndex)
            {
                Debug.Log("当前回合玩家离开，自动切换到下一个");
                currentTurnIndex++;
            }
        }
        // 清理离开玩家的游戏数据
        CleanupLeftPlayer(otherPlayer.ActorNumber);

        loadedPlayers.Remove(otherPlayer.ActorNumber);
        StartCoroutine(DelayedInitTurnOrder());
    }

    /// <summary>
    /// 清理离开玩家的游戏数据：释放房产、隐藏对象、触发胜利检查
    /// </summary>
    void CleanupLeftPlayer(int actorNumber)
    {
        // 找到离开玩家的 PlayerData
        PlayerData leftPlayer = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner != null
                && p.photonView.Owner.ActorNumber == actorNumber)
            {
                leftPlayer = p;
                break;
            }
        }
        if (leftPlayer == null) return;

        // 1. 释放该玩家拥有的所有房产（变为无主状态）
        if (leftPlayer.ownedPropertyIds != null && leftPlayer.ownedPropertyIds.Count > 0)
        {
            int releasedCount = leftPlayer.ownedPropertyIds.Count;
            leftPlayer.ownedPropertyIds.Clear();
            ActionLogManager.LogSystem($"玩家 {leftPlayer.playerName} 离开，其 {releasedCount} 处房产已释放");
        }

        // 2. 隐藏该玩家的 GameObject，防止后续逻辑遍历到"幽灵"玩家
        if (leftPlayer.gameObject != null && leftPlayer.gameObject.activeSelf)
        {
            leftPlayer.gameObject.SetActive(false);
        }

        // 3. 触发胜利条件检查（如果只剩一人则判定胜利）
        if (gameStarted) CheckGameOver();
    }

    IEnumerator DelayedInitTurnOrder()
    {
        yield return new WaitForSeconds(0.5f);
        InitTurnOrder();
    }

    void InitTurnOrder()
    {
        Player[] players = PhotonNetwork.PlayerList;
        Debug.Log("初始化回合顺序，玩家数量：" + players.Length);
        int oldCurrentActorNumber = currentTurnPlayerActorNumber;
        turnOrderList.Clear();
        for (int i = 0; i < players.Length; i++)
        {
            turnOrderList.Add(players[i]);
        }
        if (gameStarted)
        {
            int oldIndex = -1;
            for (int i = 0; i < turnOrderList.Count; i++)
            {
                if (turnOrderList[i].ActorNumber == oldCurrentActorNumber)
                {
                    oldIndex = i;
                    break;
                }
            }
            if (oldIndex != -1)
            {
                currentTurnIndex = oldIndex;
                Player oldPlayer = turnOrderList[oldIndex];
                Debug.Log("保留当前回合玩家：" + oldPlayer.NickName + "，索引：" + currentTurnIndex);
            }
            else
            {
                currentTurnIndex = 0;
                Debug.Log("原来的当前玩家已离开，重置回合索引到0");
            }
        }
        else
        {
            currentTurnIndex = 0;
        }
        if (photonView != null)
        {
            int[] actorNumbers = new int[turnOrderList.Count];
            for (int i = 0; i < turnOrderList.Count; i++)
            {
                actorNumbers[i] = turnOrderList[i].ActorNumber;
            }
            photonView.RPC("RPC_SyncTurnOrder", RpcTarget.All, actorNumbers);
        }
    }

    [PunRPC]
    public void RPC_SyncTurnOrder(int[] actorNumbers)
    {
        turnOrderList.Clear();
        Player[] allPlayers = PhotonNetwork.PlayerList;
        for (int i = 0; i < actorNumbers.Length; i++)
        {
            int actor = actorNumbers[i];
            for (int j = 0; j < allPlayers.Length; j++)
            {
                if (allPlayers[j].ActorNumber == actor)
                {
                    turnOrderList.Add(allPlayers[j]);
                    break;
                }
            }
        }
        Debug.Log("同步回合顺序完成，共 " + turnOrderList.Count + " 个玩家");
    }
    #endregion

    #region 回合制逻辑
    public void StartGame()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            if (photonView != null)
            {
                photonView.RPC("RPC_StartGame", RpcTarget.MasterClient);
            }
            return;
        }
        gameStarted = true;
        ActionLogManager.LogSystem("游戏开始！所有玩家准备就绪");
        Debug.Log("游戏开始！通知所有客户端生成玩家");
        if (photonView != null)
        {
            photonView.RPC("RPC_SpawnSelf", RpcTarget.All);
        }
        StartCoroutine(WaitForPlayersSpawnedAndStartTurn());
    }

    IEnumerator WaitForPlayersSpawnedAndStartTurn()
    {
        yield return new WaitForSeconds(1f);
        Debug.Log("玩家生成完成，开始第一个玩家的回合");
        InitTurnOrder();
        StartCurrentTurn();
    }

    [PunRPC]
    public void RPC_StartGame()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        StartGame();
    }

    void StartCurrentTurn()
    {
        // 重置防重标记
        isProcessingTurnEnd = false;

        if (currentTurnIndex >= turnOrderList.Count)
        {
            currentTurnIndex = 0;
        }
        Player targetPlayer = turnOrderList[currentTurnIndex];
        if (targetPlayer == null || !PhotonNetwork.PlayerList.Contains(targetPlayer))
        {
            currentTurnIndex++;
            StartCurrentTurn();
            return;
        }
        currentTurnPlayerActorNumber = targetPlayer.ActorNumber;
        Debug.Log("当前回合：" + targetPlayer.NickName + "，ActorNumber：" + currentTurnPlayerActorNumber);
        PlayerData playerData = GetPlayerData(targetPlayer);
        if (playerData == null || !playerData.gameObject.activeSelf)
        {
            Debug.Log("玩家 " + targetPlayer.NickName + " 已被淘汰，跳过回合");
            currentTurnIndex++;
            StartCurrentTurn();
            return;
        }
        if (playerData.stopTurnsRemaining > 0)
        {
            Debug.Log("玩家 " + targetPlayer.NickName + " 被禁足，跳过回合");
            playerData.stopTurnsRemaining--;
            currentTurnIndex++;
            StartCurrentTurn();
            return;
        }
        if (photonView != null)
        {
            //修复：同步totalRound给所有客户端，确保回合数UI在所有客户端正确显示
            photonView.RPC("RPC_StartPlayerTurn", RpcTarget.All, targetPlayer.ActorNumber, totalRound);
        }
    }

    [PunRPC]
    //修复：增加totalRound参数，同步回合数给所有客户端
    public void RPC_StartPlayerTurn(int actorNumber, int syncTotalRound)
    {
        currentTurnPlayerActorNumber = actorNumber;
        //修复：同步主机的回合数到本地
        totalRound = syncTotalRound;

        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers != null && allPlayers.Length > 0)
        {
            for (int i = 0; i < allPlayers.Length; i++)
            {
                PlayerData p = allPlayers[i];
                if (p != null && p.photonView != null)
                {
                    // 修复：使用 RPC_SetIsRoll 代替直接赋值，避免与 OnPhotonSerializeView 的同步竞争
                    // OnPhotonSerializeView 的 stream 可能携带旧的 IsRoll=false，在 RPC 之后到达并覆盖正确值
                    bool shouldRoll = (p.photonView.Owner.ActorNumber == actorNumber);
                    p.photonView.RPC("RPC_SetIsRoll", RpcTarget.All, shouldRoll);
                    Debug.Log("玩家 " + p.playerName + " 的IsRoll将通过RPC同步为：" + shouldRoll);
                    Debug.Log("玩家 " + p.playerName + " 的IsRoll：" + p.IsRoll);

                    // ✅ 新增：如果是当前回合玩家，调用OnTurnStart重置所有状态
                    if (shouldRoll)
                    {
                        PlayerMovement movement = p.GetComponent<PlayerMovement>();
                        if (movement != null)
                        {
                            movement.OnTurnStart();
                        }
                    }
                }
            }
        }
        if (UIManager.Instance != null)
        {
            UIManager.Instance.RefreshTurnUI(actorNumber);
            //修复：同时刷新回合数UI
            UIManager.Instance.RefreshRoundUI();
        }

        //修复：记录回合开始
        PlayerData turnPlayer = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner.ActorNumber == actorNumber)
            {
                turnPlayer = p;
                break;
            }
        }
        if (turnPlayer != null)
        {
            ActionLogManager.Log(turnPlayer.playerName, ActionType.TurnStart,
                $"第{totalRound}回合开始", 0, actorNumber);
        }
    }
    #endregion

    #region 辅助方法
    public static PlayerData GetPlayerData(Player player)
    {
        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers == null) return null;
        for (int i = 0; i < allPlayers.Length; i++)
        {
            PlayerData p = allPlayers[i];
            if (p != null && p.photonView != null && p.photonView.Owner == player)
            {
                return p;
            }
        }
        return null;
    }

    public bool IsCurrentTurnPlayer(int actorNumber)
    {
        Debug.Log("检查回合权限：当前回合Actor：" + currentTurnPlayerActorNumber + "，玩家Actor：" + actorNumber);
        return currentTurnPlayerActorNumber == actorNumber;
    }
    #endregion

    public void CheckGameOver()
    {
        if (!gameStarted) return;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p == null) continue;
            int totalAsset = p.GetTotalAsset();
            if (totalAsset >= WIN_ASSET_TARGET)
            {
                ShowGameWin(p.playerName);
                return;
            }
        }
        List<PlayerData> alivePlayers = new List<PlayerData>();
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.gameObject.activeSelf)
            {
                alivePlayers.Add(p);
            }
        }
        if (alivePlayers.Count == 1)
        {
            ShowGameWin(alivePlayers[0].playerName);
            return;
        }
        if (totalRound >= WIN_MAX_ROUND)
        {
            PlayerData winner = null;
            int maxAsset = -1;
            foreach (var p in alivePlayers)
            {
                int asset = p.GetTotalAsset();
                if (asset > maxAsset)
                {
                    maxAsset = asset;
                    winner = p;
                }
            }
            if (winner != null)
            {
                ShowGameWin(winner.playerName);
            }
            return;
        }
    }

    private void ShowGameWin(string winnerName)
    {
        gameStarted = false;
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowGameOverWin(winnerName);
        }
        Debug.Log($"游戏结束！胜利者是：{winnerName}");
    }

    #region 回合结束逻辑
    public void NotifyTurnEnd()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("RPC_RequestTurnEnd", RpcTarget.MasterClient);
            return;
        }
        Debug.Log("[NotifyTurnEnd] 主机处理回合结束");
        EndTurn();
    }

    [PunRPC]
    public void RPC_RequestTurnEnd()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        Debug.Log("[RPC_RequestTurnEnd] 收到回合结束请求");
        EndTurn();
    }

    public void EndTurn()
    {
        // ✅ 防重：如果已经在处理回合结束，直接返回
        if (isProcessingTurnEnd)
        {
            Debug.LogWarning("已经在处理回合结束，忽略重复请求");
            return;
        }
        isProcessingTurnEnd = true;

        if (!PhotonNetwork.IsMasterClient) return;
        //修复：记录回合结束
        PlayerData endTurnPlayer = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner.ActorNumber == currentTurnPlayerActorNumber)
            {
                endTurnPlayer = p;
                break;
            }
        }
        if (endTurnPlayer != null)
        {
            ActionLogManager.Log(endTurnPlayer.playerName, ActionType.TurnEnd,
                $"第{totalRound}回合结束", 0, currentTurnPlayerActorNumber);
        }
        Debug.Log("[EndTurn] 当前回合结束，currentTurnIndex: " + currentTurnIndex);

        currentTurnIndex++;
        if (currentTurnIndex >= turnOrderList.Count)
        {
            currentTurnIndex = 0;
            totalRound++;
            Debug.Log($"全局回合：{totalRound}/{WIN_MAX_ROUND}");
        }
        Debug.Log("[EndTurn] 切换到下一个玩家，新索引: " + currentTurnIndex);

        CheckGameOver();
        if (!gameStarted) return;

        StartCurrentTurn();
        StartCoroutine(ResetProcessingFlagAfterDelay());
    }
    #endregion

    private IEnumerator ResetProcessingFlagAfterDelay()
    {
        yield return new WaitForSeconds(1f);
        isProcessingTurnEnd = false;
    }
    #region 玩家生成位置修复
    [PunRPC]
    public void RPC_SpawnSelf()
    {
        Debug.Log("客户端 " + PhotonNetwork.LocalPlayer.NickName + " 尝试生成玩家");
        // ✅ 修复生成位置，避免重叠
        int actorNum = PhotonNetwork.LocalPlayer.ActorNumber;
        // 用ActorNumber来算偏移，保证每个玩家的位置唯一
        int playerIndex = actorNum - 1; // ActorNumber从1开始

        Vector3 spawnPos = CalculateSpawnPosition(playerIndex);
        GameObject player = PhotonNetwork.Instantiate("Player", spawnPos, Quaternion.Euler(0, 90, 0), 0);
        if (player == null)
        {
            Debug.LogError("玩家预制体找不到！请把Player预制体放到Assets/Resources文件夹里！");
        }
        else
        {
            PlayerData playerData = player.GetComponent<PlayerData>();
            if (playerData != null)
            {
                playerData.playerName = PhotonNetwork.LocalPlayer.NickName;
            }
            Debug.Log("玩家生成成功！位置：" + spawnPos);
        }

        // ✅ 告诉主机，我加载完了
        if (photonView != null)
        {
            photonView.RPC("RPC_PlayerLoaded", RpcTarget.MasterClient, PhotonNetwork.LocalPlayer.ActorNumber);
        }
    }

    private Vector3 CalculateSpawnPosition(int playerIndex)
    {
        Vector3 startPos = Vector3.zero;
        GameObject wpContainer = GameObject.Find("Waypoints");
        if (wpContainer != null && wpContainer.transform.childCount > 0)
        {
            startPos = wpContainer.transform.GetChild(0).position;
        }
        float spacing = 2.0f;
        // 改成网格排列，避免所有玩家排成一条线
        float offsetX = (playerIndex % 2) * spacing;
        float offsetZ = (playerIndex / 2) * spacing;
        return new Vector3(startPos.x + offsetX, startPos.y, startPos.z + offsetZ);
    }
    #endregion

    #region 骰子红包事件处理
    /// <summary>
    /// 客户端请求主机处理骰子红包事件
    /// 由走到格子的玩家客户端发起，主机统一处理保证同步
    /// </summary>
    [PunRPC]
    public void RPC_RequestDiceRedPacket(int triggerActorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        // 找到触发者
        PlayerData triggerPlayer = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner != null
                && p.photonView.Owner.ActorNumber == triggerActorNumber)
            {
                triggerPlayer = p;
                break;
            }
        }

        // 给触发者+1血
        if (triggerPlayer != null)
        {
            triggerPlayer.photonView.RPC("RPC_UpdateHp", RpcTarget.All, triggerPlayer.hp + 1);
        }

        // 遍历所有玩家摇骰子、发钱
        StringBuilder resultBuilder = new StringBuilder();
        resultBuilder.AppendLine("所有玩家摇两次骰子，点数总和×100为奖励！");
        resultBuilder.AppendLine();

        foreach (var targetPlayer in PlayerData.GetAllPlayers())
        {
            if (targetPlayer == null || targetPlayer.photonView == null || targetPlayer.photonView.Owner == null)
                continue;

            int dice1 = Random.Range(1, 7);
            int dice2 = Random.Range(1, 7);
            int total = dice1 + dice2;
            int reward = total * 100;

            // 给对应玩家发放奖励
            targetPlayer.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, targetPlayer.money + reward);
            resultBuilder.AppendLine($"  {targetPlayer.playerName}: {dice1}+{dice2}={total}点 → +{reward}元");
        }

        if (triggerPlayer != null)
        {
            resultBuilder.AppendLine();
            resultBuilder.AppendLine($"触发者 {triggerPlayer.playerName} 额外恢复1点生命值！");
        }

        string resultDesc = resultBuilder.ToString();

        // 记录历史日志
        ActionLogManager.Log(triggerPlayer != null ? triggerPlayer.playerName : "未知玩家",
            ActionType.TriggerEvent, "触发骰子红包，所有玩家摇骰子获得金钱", 0, triggerActorNumber);

        // 同步结果给所有客户端显示
        if (photonView != null)
        {
            photonView.RPC("RPC_SyncDiceRedPacketResult", RpcTarget.All, resultDesc, triggerActorNumber);
        }
    }

    /// <summary>
    /// 主机同步骰子红包结果给所有客户端
    /// 触发者显示确认UI结束回合，其他玩家显示3秒提示
    /// </summary>
    [PunRPC]
    public void RPC_SyncDiceRedPacketResult(string resultDesc, int triggerActorNumber)
    {
        // 找到本地玩家
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null) return;

        PlayerMovement pm = localPlayer.GetComponent<PlayerMovement>();
        if (pm == null) return;

        // 只有触发者显示确认UI并控制回合结束
        bool isTrigger = (localPlayer.photonView.Owner.ActorNumber == triggerActorNumber);
        pm.ShowDiceRedPacketResult(resultDesc, isTrigger);
    }

    /// <summary>
    /// 客户端请求主机处理舍己为人大红包事件
    /// 由走到格子的玩家客户端发起，主机统一处理保证同步
    /// </summary>
    [PunRPC]
    public void RPC_RequestSheJiWeiRen(int triggerActorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        // 找到触发者
        PlayerData triggerPlayer = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.photonView != null && p.photonView.Owner != null
                && p.photonView.Owner.ActorNumber == triggerActorNumber)
            {
                triggerPlayer = p;
                break;
            }
        }

        if (triggerPlayer == null) return;

        // 1. 触发者+2000元
        triggerPlayer.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, triggerPlayer.money + 2000);

        // 2. 主机统一摇骰子
        int dicePoint = Random.Range(1, 7);
        int giveMoney = dicePoint * 100;

        // 3. 收集有效其他玩家（排除自己、已淘汰、null）
        List<PlayerData> validOthers = new List<PlayerData>();
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p == null) continue;
            if (!p.gameObject.activeSelf) continue; // 过滤淘汰玩家
            if (p.photonView == null || p.photonView.Owner == null) continue;
            if (p.photonView.Owner.ActorNumber == triggerActorNumber) continue; // 排除自己
            validOthers.Add(p);
        }

        // 4. 分钱并构建结果描述
        StringBuilder resultBuilder = new StringBuilder();
        resultBuilder.AppendLine($"骰子点数：{dicePoint}，每名玩家分得 {giveMoney} 元");
        resultBuilder.AppendLine();

        if (validOthers.Count >= 2)
        {
            validOthers[0].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, validOthers[0].money + giveMoney);
            validOthers[1].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, validOthers[1].money + giveMoney);
            resultBuilder.AppendLine($"给 {validOthers[0].playerName}、{validOthers[1].playerName} 各 {giveMoney} 元");
        }
        else if (validOthers.Count == 1)
        {
            validOthers[0].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, validOthers[0].money + giveMoney);
            resultBuilder.AppendLine($"给 {validOthers[0].playerName} {giveMoney} 元");
        }
        else
        {
            resultBuilder.AppendLine("当前没有其他玩家可以分配");
        }

        string resultDesc = resultBuilder.ToString();

        // 记录历史日志
        ActionLogManager.Log(triggerPlayer.playerName, ActionType.GainMoney,
            $"舍己为人获得了2000元！{resultDesc}", 2000, triggerActorNumber);

        // 同步结果给所有客户端
        if (photonView != null)
        {
            photonView.RPC("RPC_SyncSheJiWeiRenResult", RpcTarget.All, resultDesc, triggerActorNumber, dicePoint, giveMoney);
        }
    }

    /// <summary>
    /// 主机同步舍己为人结果给所有客户端
    /// </summary>
    [PunRPC]
    public void RPC_SyncSheJiWeiRenResult(string resultDesc, int triggerActorNumber, int dicePoint, int giveMoney)
    {
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null) return;

        PlayerMovement pm = localPlayer.GetComponent<PlayerMovement>();
        if (pm == null) return;

        bool isTrigger = (localPlayer.photonView.Owner.ActorNumber == triggerActorNumber);
        pm.ShowSheJiWeiRenResult(resultDesc, isTrigger, dicePoint, giveMoney);
    }
    #endregion
}