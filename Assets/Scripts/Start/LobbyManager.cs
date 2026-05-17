using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using System;
/// <summary>
/// 大厅管理器 - 处理登录、房间和游戏启动
/// </summary>
public class LobbyManager : MonoBehaviourPunCallbacks
{
    public static LobbyManager Instance;
    [Header("面板")]
    public GameObject loginPanel;
    public GameObject lobbyPanel;
    public GameObject roomPanel;
    [Header("登录")]
    public InputField nickNameInput;
    public Button loginBtn;
    [Header("大厅")]
    public Button createRoomBtn;
    public InputField roomIdInput;
    public Button joinRoomBtn;
    public Text connectStatusText; // 连接状态显示
    [Header("房间")]
    public Text roomIdText;
    public Text playerListText;
    public Button startGameBtn;
    public Button leaveRoomBtn;
    [Header("重连")]
    public Button reconnectBtn; // 重新连接按钮
    // 支持最多4个玩家联机游戏
    private const int MaxPlayersPerRoom = 4;
    private string currentRoomId;
    private bool isPhotonConnected = false;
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
    void Start()
    {
        PhotonNetwork.AutomaticallySyncScene = true;
        // 初始化面板
        loginPanel.SetActive(true);
        lobbyPanel.SetActive(false);
        roomPanel.SetActive(false);
        // 初始化按钮状态，连接之前什么都不能点
        if (createRoomBtn != null) createRoomBtn.interactable = false;
        if (joinRoomBtn != null) joinRoomBtn.interactable = false;
        if (connectStatusText != null) connectStatusText.text = "正在连接Photon服务器...";
        // 绑定按钮
        loginBtn.onClick.AddListener(OnLoginClick);
        createRoomBtn.onClick.AddListener(OnCreateRoomClick);
        joinRoomBtn.onClick.AddListener(OnJoinRoomClick);
        startGameBtn.onClick.AddListener(OnStartGameClick);
        leaveRoomBtn.onClick.AddListener(OnLeaveRoomClick);
        // 绑定重新连接按钮
        if (reconnectBtn != null)
        {
            reconnectBtn.onClick.AddListener(Reconnect);
            reconnectBtn.gameObject.SetActive(false); // 初始隐藏
        }

        // 连接Photon
        if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.ConnectUsingSettings();
        }
        else
        {
            // 已经连接
            isPhotonConnected = true;
            if (connectStatusText != null) connectStatusText.text = "已连接服务器，可以开始游戏";
            if (createRoomBtn != null) createRoomBtn.interactable = true;
            if (joinRoomBtn != null) joinRoomBtn.interactable = true;
        }


    }
    #region 登录
    void OnLoginClick()
    {
        string nickName = nickNameInput.text.Trim();
        Debug.Log("你输入的昵称是：" + nickName);
        if (string.IsNullOrEmpty(nickName))
        {
            Debug.LogWarning("昵称不能为空");
            return;
        }
        // 设置Photon昵称
        PhotonNetwork.NickName = nickName;
        if (PhotonNetwork.LocalPlayer != null)
        {
            PhotonNetwork.LocalPlayer.NickName = nickName;
        }
        // 把昵称存在本地，不管Photon同步有没有问题，本地都能读到
        PlayerPrefs.SetString("MyPlayerName", nickName);


        loginPanel.SetActive(false);
        lobbyPanel.SetActive(true);
        Debug.Log($"用户 {nickName} 成功登录");
    }
    #endregion
    #region 创建房间
    void OnCreateRoomClick()
    {
        if (!PhotonNetwork.IsConnected ||
            PhotonNetwork.NetworkClientState != ClientState.ConnectedToMasterServer)
        {
            return;
        }


        if (!isPhotonConnected)
        {

            return;
        }
        // 检查连接状态
        if (!isPhotonConnected)
        {

            return;
        }
        // 自动生成6位房间号
        currentRoomId = GenerateRandomRoomId();
        Debug.Log($"自动生成房间号: {currentRoomId}");
        // 房间选项
        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = MaxPlayersPerRoom;
        roomOptions.IsOpen = true;
        roomOptions.IsVisible = true;
        // 创建房间
        PhotonNetwork.CreateRoom(currentRoomId, roomOptions, TypedLobby.Default);
    }
    // 生成6位随机房间号
    private string GenerateRandomRoomId()
    {
        System.Random random = new System.Random();
        return random.Next(100000, 999999).ToString();
    }
    #endregion
    #region 加入房间
    void OnJoinRoomClick()
    {
        if (!PhotonNetwork.IsConnected ||
            PhotonNetwork.NetworkClientState != ClientState.ConnectedToMasterServer)
        {
            Debug.LogWarning("服务器还在连接中，请稍等片刻再试！");
            return;
        }


        if (!isPhotonConnected)
        {
            Debug.LogWarning("服务器未连接，请稍后");
            return;
        }

        if (!isPhotonConnected)
        {
            Debug.LogWarning("服务器未连接，请稍后");
            return;
        }
        string roomId = roomIdInput.text.Trim();
        if (string.IsNullOrEmpty(roomId))
        {
            Debug.LogWarning("房间号不能为空");
            return;
        }
        currentRoomId = roomId;
        // 加入房间
        PhotonNetwork.JoinRoom(roomId);
    }
    #endregion
    #region Photon回调
    // 成功连接到Master服务器
    public override void OnConnectedToMaster()
    {
        isPhotonConnected = true;
        if (connectStatusText != null) connectStatusText.text = "已连接服务器，可以开始游戏";
        // 连接成功后启用按钮
        if (createRoomBtn != null) createRoomBtn.interactable = true;
        if (joinRoomBtn != null) joinRoomBtn.interactable = true;
        // 连接成功，隐藏重新连接按钮
        if (reconnectBtn != null)
            reconnectBtn.gameObject.SetActive(false);
    }


    // 断开连接/连接失败
    public override void OnDisconnected(DisconnectCause cause)
    {

        isPhotonConnected = false;
        if (connectStatusText != null)
            connectStatusText.text = $"连接失败: {cause}\n请检查网络后点击下方按钮重试";
        // 禁用按钮
        if (createRoomBtn != null) createRoomBtn.interactable = false;
        if (joinRoomBtn != null) joinRoomBtn.interactable = false;
        // 显示重新连接按钮
        if (reconnectBtn != null)
            reconnectBtn.gameObject.SetActive(true);
    }
    // 成功创建房间
    public override void OnCreatedRoom()
    {

        // 切换房间面板
        if (lobbyPanel != null) lobbyPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(true);
        // 显示房间号
        if (roomIdText != null)
            roomIdText.text = $"房间号: {currentRoomId}";
        // 更新玩家列表
        UpdatePlayerList();
        // 只有房主显示开始游戏按钮
        if (startGameBtn != null) startGameBtn.gameObject.SetActive(PhotonNetwork.IsMasterClient);
    }
    // 创建房间失败
    public override void OnCreateRoomFailed(short returnCode, string message)
    {

    }
    // 成功加入房间
    public override void OnJoinedRoom()
    {

        // 切换房间面板
        if (lobbyPanel != null) lobbyPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(true);
        // 显示房间号
        if (roomIdText != null)
            roomIdText.text = $"房间号: {currentRoomId}";
        // 更新玩家列表
        UpdatePlayerList();
        // 只有房主显示开始游戏按钮
        if (startGameBtn != null) startGameBtn.gameObject.SetActive(PhotonNetwork.IsMasterClient);
    }
    // 加入房间失败
    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"加入房间失败: {message}");
    }
    // 玩家加入房间
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        UpdatePlayerList();
    }
    // 玩家离开房间
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        UpdatePlayerList();
        // 更新开始游戏按钮显示
        if (startGameBtn != null) startGameBtn.gameObject.SetActive(PhotonNetwork.IsMasterClient);
    }
    // 房主切换
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        if (startGameBtn != null) startGameBtn.gameObject.SetActive(PhotonNetwork.IsMasterClient);
    }
    // 离开房间成功回调
    public override void OnLeftRoom()
    {
        // 只有成功离开后才切换面板，避免离开失败时面板错乱
        if (roomPanel != null) roomPanel.SetActive(false);
        if (lobbyPanel != null) lobbyPanel.SetActive(true);
    }
    #endregion
    #region 房间界面逻辑
    // 更新玩家列表显示
    void UpdatePlayerList()
    {
        // 防护：场景切换后 playerListText 可能已被销毁（LobbyManager 有 DontDestroyOnLoad，但 UI 没有）
        if (playerListText == null) return;
        // 获取PhotonNetwork.PlayerList列表
        Player[] players = PhotonNetwork.PlayerList;
        playerListText.text = "玩家列表:\n";
        foreach (Player p in players)
        {
            playerListText.text += $"- {p.NickName}" + (p.IsMasterClient ? " (房主)" : "") + "\n";
        }
        playerListText.text += $"\n当前人数: {players.Length}/{MaxPlayersPerRoom}";
    }
    // 开始游戏
    void OnStartGameClick()
    {
        if (!PhotonNetwork.IsMasterClient)
        {

            return;
        }
        if (PhotonNetwork.PlayerList.Length < 1)
        {

            return;
        }
        // Photon同步场景加载，所有客户端会自动加载
        PhotonNetwork.LoadLevel("GameScene"); // 这里"GameScene"是游戏场景名，你可以自己改
    }
    // 离开房间
    void OnLeaveRoomClick()
    {
        // 只发送离开请求，不提前切换面板，等待回调
        PhotonNetwork.LeaveRoom();
    }
    #endregion


    // 重新连接服务器
    public void Reconnect()
    {
        if (connectStatusText != null)
            connectStatusText.text = "正在重新连接服务器...";

        // 隐藏重新连接按钮，防止重复点击
        if (reconnectBtn != null)
            reconnectBtn.gameObject.SetActive(false);

        // 重新连接Photon服务器
        PhotonNetwork.ConnectUsingSettings();
    }
}