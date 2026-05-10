using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        StartCoroutine(DelayedInitTurnOrder());
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log("玩家 " + otherPlayer.NickName + " 离开房间");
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
        loadedPlayers.Remove(otherPlayer.ActorNumber);
        StartCoroutine(DelayedInitTurnOrder());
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
            photonView.RPC("RPC_StartPlayerTurn", RpcTarget.All, targetPlayer.ActorNumber);
        }
    }

    [PunRPC]
    public void RPC_StartPlayerTurn(int actorNumber)
    {
        Debug.Log("收到回合开始RPC，当前玩家Actor：" + actorNumber);
        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers != null && allPlayers.Length > 0)
        {
            for (int i = 0; i < allPlayers.Length; i++)
            {
                PlayerData p = allPlayers[i];
                if (p != null && p.photonView != null)
                {
                    p.IsRoll = (p.photonView.Owner.ActorNumber == actorNumber);
                    Debug.Log("玩家 " + p.playerName + " 的IsRoll：" + p.IsRoll);
                    // ✅ 新增：如果是当前回合玩家，调用OnTurnStart重置所有状态
                    if (p.IsRoll)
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
            UIManager.Instance.RefreshRoundUI();  // 新增：刷新回合数显示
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
        Debug.Log("[EndTurn] 当前回合结束，currentTurnIndex: " + currentTurnIndex);

        currentTurnIndex++;
        if (currentTurnIndex >= turnOrderList.Count)
        {
            currentTurnIndex = 0;
            totalRound++;
            Debug.Log($"全局回合：{totalRound}/{WIN_MAX_ROUND}");

            // 新增：同步回合数变化到所有客户端并更新UI
            photonView.RPC("RPC_SyncRoundNumber", RpcTarget.All, totalRound);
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


    /// <summary>
    /// 同步回合数到所有客户端并更新UI
    /// </summary>
    [PunRPC]
    public void RPC_SyncRoundNumber(int newTotalRound)
    {
        totalRound = newTotalRound;
        Debug.Log($"[RPC] 同步回合数：第 {totalRound + 1} 回合");

        // 更新UI显示
        if (UIManager.Instance != null)
        {
            UIManager.Instance.RefreshRoundUI();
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
}