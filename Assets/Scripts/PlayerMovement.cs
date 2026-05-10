using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
/// <summary>
/// 玩家移动控制器 - 处理玩家移动、格子事件交互和回合流程
/// </summary>
public class PlayerMovement : MonoBehaviourPun, IPunObservable
{
    // 在 PlayerMovement.cs 中添加：
    public static PlayerMovement GetLocalPlayerMovement()
    {
        foreach (var pm in FindObjectsOfType<PlayerMovement>())
        {
            if (pm.photonView.IsMine) return pm;
        }
        return null;
    }

    public MapType currentMapType = MapType.Normal;

    [Header("基础设置")]
    public Transform[] waypoints;
    public float moveSpeed = 5f;
    [Header("相机设置")]
    public Camera mainCamera;
    public float cameraMoveSpeed = 2f;
    public float cameraRotateSpeed = 2f;
    public Vector3 topCameraOffset = new Vector3(0, 15, 0);
    public Vector3 topCameraRotation = new Vector3(90, 0, 0);
    public Vector3 backCameraOffset = new Vector3(0, 5, -8);
    public float lookAtHeight = 1f;

    [Header("骰子摄像机设置")]
    public Vector3 diceCameraOffset = new Vector3(0, 25, 0); // 骰子视角的摄像机偏移，可在Inspector调整
    [Header("UI设置")]
    public GameObject eventUI;
    public Text tileTitleText;
    public Text tileDescText;
    public Button confirmButton;
    public Button actionButton;
    [Header("孤儿院按钮预制体")]
    public GameObject orphanageButtonPrefab;
    public Transform orphanageButtonContainer;
    [Header("翻卡事件设置")]
    public GameObject cardDrawPanel;
    public Image cardImage;
    public Text cardNameText;
    public Text cardDescText;
    public float cardFlipDuration = 1f;
    [Header("翻卡事件按钮预制体")]
    public GameObject cardEventButtonPrefab;
    public Transform cardEventButtonContainer;
    [Header("运气真好按钮预制体")]
    public GameObject yunQiButtonPrefab;
    public Transform yunQiButtonContainer;

    [Header("地狱分支路径点")]
    public Transform[] hellNormalWaypoints; // 地狱正常分支：恶魔盛宴→黑洞
    public Transform[] hellViolationWaypoints; // 地狱违规分支：恶魔盛宴→违规
    [Header("天堂分支路径点")]
    public Transform[] heavenNormalWaypoints; // 天堂正常分支：天降甘露→派红包
    public Transform[] heavenPickBranchWaypoints; // 天堂捡钱分支：天降甘露→舍己为人
    [Header("听天由命翻卡设置")]
    public GameObject destinyDrawPanel;
    public Image destinyCardImage;
    public Text destinyCardNameText;
    public Text destinyCardDescText;
    public float destinyFlipDuration = 1f;
    [Header("玩家信息UI")]
    public Text text_Name;
    public Text text_HP;
    public Text text_Money;
    public Text text_Property;

    // 新增：数值滚动组件，自动绑定
    private NumberScroll moneyScroll;
    private NumberScroll hpScroll;

    [Header("生命值兑换设置")]
    public GameObject hpExchangePanel;
    public Text hpExchangeText;
    public Button hpExchangeConfirmBtn;
    public Button hpExchangeCancelBtn;
    [Header("玩家数据")]
    public PlayerData playerData;
    // 不同地图对应的天空盒材质，你之后在Inspector里拖进去就行
    public Material normalSkybox;
    public Material heavenSkybox;
    public Material hellSkybox;
    // 私有变量
    private int currentPoint = 0;
    private bool isMoving = false;
    private bool canRollDice = true;
    private bool isSwitchingToBack = false;
    private bool isSwitchingToTop = false;

    // 👇 新增这行
    private bool isSwitchingToDice = false;

    private GridData currentGrid = null;
    private enum GridState { Normal, Buy, Recycle, Orphanage, CardEvent, NiuMo, YunQiZhenHao, HeHeDa, YueJin, FirstAidKit, FanBa, ChoiceEvent, PropertyChoice }
    private GridState currentGridState = GridState.Normal;
    private Button dynamicOrphanageOption1 = null;
    private Button dynamicOrphanageOption2 = null;
    private CardData pendingCard = null;
    private bool isCardEvent = false;
    public bool hasDrawnCard = false;
    private Button cardOptionMoney = null;
    private Button cardOptionHp = null;
    private Button yunQiOptionMoney = null;
    private Button yunQiOptionHp = null;
    private bool isDrawingDestiny = false;
    private bool destinyResultReady = false;
    private bool goToHeavenResult = false;
    public bool isInHeaven = false;
    private bool isInHell = false;
    private Transform[] normalWaypoints = null;

    // 天堂小屋的全局状态（所有玩家共享）
    public static PlayerData heavenHouseOwner = null;
    public static int heavenHouseRemainingTurns = 0;




    // ========== 新增：HOME系列格子映射：骰子点数(1-6) -> 对应的格子ID ==========
    // ！！重要：你需要根据你自己的地图，把HOME1~HOME6的实际格子ID填进去！！
    private Dictionary<int, int> homeGridMap = new Dictionary<int, int>()
{
    {1, 1},   // 点数1 → HOME1的格子ID
    {2, 2},  // 点数2 → HOME2的格子ID
    {3, 3},  // 点数3 → HOME3的格子ID
    {4, 4},  // 点数4 → HOME4的格子ID
    {5, 5},  // 点数5 → HOME5的格子ID
    {6, 6},  // 点数6 → HOME6的格子ID
};

    // 引用你的骰子对象
    public Dice recycleDice; // 你可以在Inspector里拖进去，或者代码里找
    // 【关键修复】添加移动状态锁，防止重复触发移动
    private bool isProcessingMovement = false;

    // 【关键修复】标记当前格子事件是否需要玩家确认后才能结束回合
    private bool needConfirmToEndTurn = true;
    // 【关键修复】标记回合是否已经结束（防止重复结束）
    private bool isTurnEnded = false;

    // ✅ 修复：添加超时协程引用字段，用于正确停止协程
    private Coroutine drawCardTimeoutCoroutine;

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(currentPoint);
            stream.SendNext(isMoving);
            stream.SendNext(isProcessingMovement);
            stream.SendNext((int)currentMapType); // ✅ 新增：同步玩家自己的地图状态
        }
        else
        {
            currentPoint = (int)stream.ReceiveNext();
            isMoving = (bool)stream.ReceiveNext();
            isProcessingMovement = (bool)stream.ReceiveNext();
            currentMapType = (MapType)stream.ReceiveNext(); // ✅ 接收地图状态
        }
    }

    void Start()
    {
        Debug.Log("[Start] 开始初始化");
        // 获取PlayerData组件
        if (playerData == null)
        {
            playerData = GetComponent<PlayerData>();
            Debug.Log($"[Start] 获取PlayerData组件，玩家名：{playerData?.playerName}");
        }
        // 只有本地玩家创建UI和摄像机
        if (photonView.IsMine)
        {
            Debug.Log("[Start] 是本地玩家，创建UI");
            CreatePlayerUI();


            // 自动绑定数值滚动组件（新增的）
            if (text_Money != null)
            {
                moneyScroll = text_Money.GetComponent<NumberScroll>();
                if (moneyScroll == null) moneyScroll = text_Money.gameObject.AddComponent<NumberScroll>();
            }
            if (text_HP != null)
            {
                hpScroll = text_HP.GetComponent<NumberScroll>();
                if (hpScroll == null) hpScroll = text_HP.gameObject.AddComponent<NumberScroll>();
            }
        }

        // 所有玩家都需要初始化位置
        StartCoroutine(InitPlayerAtFirstGrid());

        // 【紧急修复】如果2秒后waypoints还是空的，强制初始化
        StartCoroutine(ForceInitWaypoints());


    }

    void Awake()
    {
        // 自动加载孤儿院的按钮预制体
        if (orphanageButtonPrefab == null)
        {
            orphanageButtonPrefab = Resources.Load<GameObject>("UI/OrphanageButton");
        }
        // 自动找按钮容器
        if (orphanageButtonContainer == null && eventUI != null)
        {
            orphanageButtonContainer = eventUI.transform.Find("OrphanageButtonContainer");
        }
    }

    IEnumerator ForceInitWaypoints()
    {
        yield return new WaitForSeconds(2f);

        if (waypoints == null || waypoints.Length == 0)
        {
            Debug.LogWarning($"[ForceInitWaypoints] 玩家 {playerData?.playerName} 的waypoints为空，强制初始化");

            GameObject wpContainer = GameObject.Find("Waypoints");
            if (wpContainer != null)
            {
                Transform[] allChildren = wpContainer.GetComponentsInChildren<Transform>();
                List<Transform> validWaypoints = new List<Transform>();
                foreach (Transform t in allChildren)
                {
                    if (t != wpContainer.transform)
                        validWaypoints.Add(t);
                }

                waypoints = validWaypoints.ToArray();
                Debug.Log($"[ForceInitWaypoints] 强制初始化 {waypoints.Length} 个路径点");

                // 设置到第一个路径点
                if (waypoints.Length > 0)
                {
                    transform.position = waypoints[0].position;
                    currentPoint = 0;
                }
            }
        }
    }

    void CreatePlayerUI()
    {
        Debug.Log("[CreatePlayerUI] 开始创建UI");
        // 1. 获取或创建 Canvas
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }
        // ========== 2. 绑定场景中已有的EventPanel ==========
        if (eventUI == null)
        {
            eventUI = canvas.transform.Find("EventPanel")?.gameObject;
            if (eventUI != null)
            {
                tileTitleText = eventUI.transform.Find("Title")?.GetComponent<Text>();
                tileDescText = eventUI.transform.Find("Desc")?.GetComponent<Text>();
                confirmButton = eventUI.transform.Find("ConfirmButton")?.GetComponent<Button>();
                actionButton = eventUI.transform.Find("ActionButton")?.GetComponent<Button>();
                orphanageButtonContainer = eventUI.transform.Find("OrphanageButtonContainer");
                yunQiButtonContainer = eventUI.transform.Find("yunQiButtonContainer");
                eventUI.SetActive(false);
                Debug.Log("[CreatePlayerUI] 成功绑定场景中的EventPanel");
            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到EventPanel！");
            }
        }
        // ========== 3. 绑定场景中已有的CardDrawPanel ==========
        if (cardDrawPanel == null)
        {
            cardDrawPanel = canvas.transform.Find("CardDrawPanel")?.gameObject;
            if (cardDrawPanel != null)
            {
                cardImage = cardDrawPanel.transform.Find("CardImage")?.GetComponent<Image>();
                cardNameText = cardDrawPanel.transform.Find("CardNameText")?.GetComponent<Text>();
                cardDescText = cardDrawPanel.transform.Find("CardDescText")?.GetComponent<Text>();
                cardEventButtonContainer = cardDrawPanel.transform.Find("cardEventButtonContainer");
                cardDrawPanel.SetActive(false);
                Debug.Log("[CreatePlayerUI] 成功绑定场景中的CardDrawPanel");
            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到CardDrawPanel！");
            }
        }
        // ========== 4. 绑定场景中已有的destinyDrawPanel ==========
        if (destinyDrawPanel == null)
        {
            destinyDrawPanel = canvas.transform.Find("destinyDrawPanel")?.gameObject;
            if (destinyDrawPanel != null)
            {
                destinyCardImage = destinyDrawPanel.transform.Find("destinyCardImage")?.GetComponent<Image>();
                destinyCardNameText = destinyDrawPanel.transform.Find("destinyCardNameText")?.GetComponent<Text>();
                destinyCardDescText = destinyDrawPanel.transform.Find("destinyCardDescText")?.GetComponent<Text>();
                destinyDrawPanel.SetActive(false);
                Debug.Log("[CreatePlayerUI] 成功绑定场景中的destinyDrawPanel");
            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到destinyDrawPanel！");
            }
        }
        // ========== 5. 绑定场景中已有的PlayerInfoPanel ==========
        if (text_Name == null)
        {
            Transform infoPanel = canvas.transform.Find("PlayerInfoPanel");
            if (infoPanel != null)
            {
                text_Name = infoPanel.transform.Find("Name")?.GetComponent<Text>();
                text_HP = infoPanel.transform.Find("HP")?.GetComponent<Text>();
                text_Money = infoPanel.transform.Find("Money")?.GetComponent<Text>();
                text_Property = infoPanel.transform.Find("Property")?.GetComponent<Text>();
                Debug.Log("[CreatePlayerUI] 成功绑定场景中的PlayerInfoPanel");
            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到PlayerInfoPanel！");
            }
        }
        // ========== 6. 加载按钮预制体 ==========
        if (orphanageButtonPrefab == null)
            orphanageButtonPrefab = Resources.Load<GameObject>("UI/OrphanageButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");
        if (cardEventButtonPrefab == null)
            cardEventButtonPrefab = Resources.Load<GameObject>("UI/CardEventButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");
        if (yunQiButtonPrefab == null)
            yunQiButtonPrefab = Resources.Load<GameObject>("UI/YunQiButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");


        // ========== 7. 创建并激活本地玩家的摄像机 ==========
        CreateAndActivateLocalCamera();
        // ========== 8. 获取天堂和地狱地图路径点 ==========
        LoadMapWaypoints();

        // ========== 生命值兑换面板绑定 ==========
        if (hpExchangePanel == null)
        {
            hpExchangePanel = canvas.transform.Find("HpExchangePanel")?.gameObject;
            if (hpExchangePanel != null)
            {
                hpExchangeText = hpExchangePanel.transform.Find("ExchangeText")?.GetComponent<Text>();
                hpExchangeConfirmBtn = hpExchangePanel.transform.Find("ConfirmBtn")?.GetComponent<Button>();
                hpExchangeCancelBtn = hpExchangePanel.transform.Find("CancelBtn")?.GetComponent<Button>();
                hpExchangePanel.SetActive(false);
                Debug.Log("[CreatePlayerUI] 成功绑定生命值兑换面板");
            }
        }
    }

    void CreateAndActivateLocalCamera()
    {
        int actorNum = photonView.Owner.ActorNumber;
        if (mainCamera != null)
        {
            Debug.Log("[CreateAndActivateLocalCamera] mainCamera 已存在，跳过创建");
            return;
        }
        Debug.Log("[CreateAndActivateLocalCamera] 开始创建本地玩家摄像机");
        GameObject camPrefab = Resources.Load<GameObject>("UI/MainCamera");
        GameObject camObj;
        if (camPrefab != null)
        {
            camObj = Instantiate(camPrefab, transform);
            Debug.Log("[CreateAndActivateLocalCamera] 使用预制体创建摄像机");
        }
        else
        {
            camObj = new GameObject($"MainCamera_Player{actorNum}");
            camObj.transform.SetParent(transform, false);
            mainCamera = camObj.AddComponent<Camera>();
            mainCamera.tag = "MainCamera";
            mainCamera.clearFlags = CameraClearFlags.Skybox;
            mainCamera.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
            mainCamera.fieldOfView = 60;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 1000f;
            camObj.AddComponent<AudioListener>();
            Debug.Log("[CreateAndActivateLocalCamera] 动态创建摄像机");
        }
        camObj.name = $"MainCamera_Player{actorNum}";
        mainCamera = camObj.GetComponent<Camera>();
        camObj.SetActive(true);
        mainCamera.enabled = true;
        mainCamera.transform.position = transform.position + topCameraOffset;
        mainCamera.transform.rotation = Quaternion.Euler(topCameraRotation);
        DisableSceneMainCamera();
        Debug.Log($"[CreateAndActivateLocalCamera] 本地玩家摄像机创建并激活完成: {camObj.name}");
    }

    void DisableSceneMainCamera()
    {
        Camera[] allCameras = FindObjectsOfType<Camera>();
        foreach (Camera cam in allCameras)
        {
            if (!cam.transform.IsChildOf(transform))
            {
                Debug.Log($"[DisableSceneMainCamera] 禁用场景摄像机: {cam.name}");
                cam.gameObject.SetActive(false);
                cam.enabled = false;
            }
        }
    }

    //IEnumerator InitPlayerAtFirstGrid()
    //{
    //    yield return null;
    //    yield return null;
    //    GameObject wpContainer = GameObject.Find("Waypoints");
    //    if (wpContainer == null)
    //    {
    //        Debug.LogError("[Init] 场景中没有Waypoints物体！");
    //        yield break;
    //    }
    //    Transform[] allChildren = wpContainer.GetComponentsInChildren<Transform>();
    //    List<Transform> validWaypoints = new List<Transform>();
    //    foreach (Transform t in allChildren)
    //    {
    //        if (t != wpContainer.transform)
    //            validWaypoints.Add(t);
    //    }
    //    waypoints = validWaypoints.ToArray();
    //    if (waypoints.Length == 0)
    //    {
    //        Debug.LogError("[Init] Waypoints下没有子物体！");
    //        yield break;
    //    }
    //    Debug.Log($"[Init] 找到 {waypoints.Length} 个路径点");
    //    transform.SetParent(wpContainer.transform, true);
    //    if (photonView.IsMine)
    //    {
    //        Vector3 targetPos = waypoints[0].position;
    //        transform.position = targetPos;
    //        Rigidbody rb = GetComponent<Rigidbody>();
    //        if (rb != null)
    //        {
    //            rb.position = targetPos;
    //            rb.velocity = Vector3.zero;
    //            rb.angularVelocity = Vector3.zero;
    //        }
    //        playerData.currentGridIndex = 0;
    //        currentPoint = 0;
    //        photonView.RPC("RPC_SyncPosition", RpcTarget.Others, targetPos, 0);
    //    }
    //    // 修复：不要禁用远程玩家的PlayerMovement，否则远程玩家的移动动画无法播放
    //    if (!photonView.IsMine)
    //    {
    //        if (mainCamera != null)
    //        {
    //            mainCamera.enabled = false;
    //            mainCamera.gameObject.SetActive(false);
    //        }
    //        if (eventUI != null)
    //            eventUI.SetActive(false);
    //        yield break;
    //    }
    //    if (mainCamera == null)
    //    {
    //        Debug.LogError("[Init] mainCamera 未赋值！");
    //        mainCamera = Camera.main;
    //    }
    //    if (eventUI == null)
    //        Debug.LogError("[Init] eventUI 未赋值！");
    //    else
    //        eventUI.SetActive(false);
    //    if (confirmButton == null)
    //        Debug.LogError("[Init] confirmButton 未赋值！");
    //    if (actionButton == null)
    //        Debug.LogError("[Init] actionButton 未赋值！");
    //    if (playerData == null) playerData = GetComponent<PlayerData>();
    //    if (confirmButton != null)
    //    {
    //        confirmButton.onClick.RemoveAllListeners();
    //        confirmButton.onClick.AddListener(OnConfirmClick);
    //    }
    //    if (actionButton != null)
    //    {
    //        actionButton.onClick.RemoveAllListeners();
    //        actionButton.onClick.AddListener(OnActionClick);
    //    }
    //    if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
    //    if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
    //    RefreshPlayerInfo();
    //    Debug.Log("[Init] 初始化完成");
    //}

    void LoadMapWaypoints()
    {
        // 加载天堂的两个分支路径点
        if (heavenNormalWaypoints == null || heavenNormalWaypoints.Length == 0)
        {
            GameObject heavenNormalObj = GameObject.Find("HeavenNormalWaypoints");
            if (heavenNormalObj != null)
            {
                Transform[] allPoints = heavenNormalObj.GetComponentsInChildren<Transform>();
                List<Transform> validWaypoints = new List<Transform>();
                foreach (Transform t in allPoints)
                {
                    if (t != heavenNormalObj.transform)
                    {
                        validWaypoints.Add(t);
                    }
                }
                heavenNormalWaypoints = validWaypoints.ToArray();
                Debug.Log($"[LoadMapWaypoints] HeavenNormalWaypoints 加载完成，共 {heavenNormalWaypoints.Length} 个点");
            }
        }
        if (heavenPickBranchWaypoints == null || heavenPickBranchWaypoints.Length == 0)
        {
            GameObject heavenPickObj = GameObject.Find("HeavenPickBranchWaypoints");
            if (heavenPickObj != null)
            {
                Transform[] allPoints = heavenPickObj.GetComponentsInChildren<Transform>();
                List<Transform> validWaypoints = new List<Transform>();
                foreach (Transform t in allPoints)
                {
                    if (t != heavenPickObj.transform)
                    {
                        validWaypoints.Add(t);
                    }
                }
                heavenPickBranchWaypoints = validWaypoints.ToArray();
                Debug.Log($"[LoadMapWaypoints] HeavenPickBranchWaypoints 加载完成，共 {heavenPickBranchWaypoints.Length} 个点");
            }
        }
        // 备份普通地图路径点
        if (normalWaypoints == null || normalWaypoints.Length == 0)
        {
            if (waypoints != null && waypoints.Length > 0)
            {
                normalWaypoints = waypoints;
                Debug.Log($"[LoadMapWaypoints] 已备份普通地图路径点，共 {normalWaypoints.Length} 个点");
            }
        }
        // 获取地狱分支路径点
        if (hellNormalWaypoints == null || hellNormalWaypoints.Length == 0)
        {
            GameObject hellNormalObj = GameObject.Find("HellNormalWaypoints");
            if (hellNormalObj != null)
            {
                Transform[] allChildren = hellNormalObj.GetComponentsInChildren<Transform>();
                List<Transform> validWaypoints = new List<Transform>();
                foreach (Transform t in allChildren)
                {
                    if (t != hellNormalObj.transform)
                        validWaypoints.Add(t);
                }
                hellNormalWaypoints = validWaypoints.ToArray();
                Debug.Log($"[LoadMapWaypoints] HellNormalWaypoints 加载完成，共 {hellNormalWaypoints.Length} 个点");
            }
        }
        if (hellViolationWaypoints == null || hellViolationWaypoints.Length == 0)
        {
            GameObject hellViolationObj = GameObject.Find("HellViolationWaypoints");
            if (hellViolationObj != null)
            {
                Transform[] allChildren = hellViolationObj.GetComponentsInChildren<Transform>();
                List<Transform> validWaypoints = new List<Transform>();
                foreach (Transform t in allChildren)
                {
                    if (t != hellViolationObj.transform)
                        validWaypoints.Add(t);
                }
                hellViolationWaypoints = validWaypoints.ToArray();
                Debug.Log($"[LoadMapWaypoints] HellViolationWaypoints 加载完成，共 {hellViolationWaypoints.Length} 个点");
            }
        }
    }

    void Update()
    {
        if (!photonView.IsMine) return;
        if (isSwitchingToBack)
            SmoothSwitchToBackCamera();
        if (isSwitchingToTop)
            SmoothSwitchToTopCamera();

        // 👇 新增这两行
        if (isSwitchingToDice)
            SmoothSwitchToDiceCamera();
    }

    public void ResetMoveFlag()
    {
        canRollDice = true;
        isMoving = false;
        isProcessingMovement = false;
        // ✅ 移除 isTurnEnded = false; 这一行
        // isTurnEnded 只应该在 OnTurnStart() 中重置，不应该在回合结束流程中重置
    }



    /// <summary>
    /// 当轮到当前玩家时调用（由NetworkManager调用）
    /// </summary>
    public void OnTurnStart()
    {
        // 处理天堂小屋的占领状态倒计时
        if (PlayerMovement.heavenHouseRemainingTurns > 0)
        {
            PlayerMovement.heavenHouseRemainingTurns--;
            // 2回合到期，自动清空占领状态
            if (PlayerMovement.heavenHouseRemainingTurns == 0)
            {
                photonView.RPC("RPC_ClearHeavenHouseOwner", RpcTarget.All);
            }
        }

        // 处理地狱止步停留逻辑
        if (playerData.stopRemainingTurns > 0)
        {
            Debug.Log($"[地狱止步] 玩家 {playerData.playerName} 本回合停留，剩余停留次数：{playerData.stopRemainingTurns - 1}");
            // 剩余次数减1
            playerData.photonView.RPC("RPC_SetStopRemainingTurns", RpcTarget.All, playerData.stopRemainingTurns - 1);

            // 停留结束，取消生死有别效果
            if (playerData.stopRemainingTurns - 1 == 0)
            {
                // 同步清除生死有别状态
                playerData.photonView.RPC("RPC_SetLifeDeathArea", RpcTarget.All, false);
                // 同步清除地狱标记（或者通过地图切换来自然处理）
                photonView.RPC("RPC_SetInHell", RpcTarget.All, false);
            }

            // 直接结束本回合，玩家无法行动
            NetworkManager.Instance.NotifyTurnEnd();
            return;
        }

        if (!photonView.IsMine)
        {
            Debug.LogWarning("[OnTurnStart] 不是本地玩家，忽略");
            return;
        }
        Debug.Log($"[OnTurnStart] ==================== {playerData?.playerName} 的回合开始 ====================");

        // 【修复】强制停止所有移动和事件协程
        StopAllCoroutines();

        // 重置所有移动相关标志
        canRollDice = true;
        isMoving = false;
        isProcessingMovement = false; // 【修复】重置处理状态
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;
        needConfirmToEndTurn = true; // 默认需要确认
        isTurnEnded = false;

        // 重置玩家数据中的回合标志
        if (playerData != null)
        {
            playerData.IsRoll = true;

            playerData.canRollExtraDice = false;
        }



        // 确保所有面板关闭
        if (eventUI != null) eventUI.SetActive(false);
        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);

        // 清理动态按钮
        ClearOrphanageButtons();
        ClearCardEventButtons();
        ClearYunQiButtons();

        // 切换到俯视相机
        isSwitchingToTop = true;
        isSwitchingToBack = false;

        // 刷新UI显示
        RefreshPlayerInfo();
        Debug.Log("[OnTurnStart] 玩家现在可以丢骰子了！");
    }

    /// <summary>
    /// 【修复】根据骰子点数移动
    /// </summary>
    public void MoveByDice(int stepCount)
    {
        Debug.Log($"[MoveByDice] 玩家 {playerData.playerName} 开始移动，步数: {stepCount}");
        // 新增：处理中招的步数翻倍效果
        if (playerData.nextStepDouble)
        {
            Debug.Log($"[中招] 步数翻倍：原步数{stepCount} -> 新步数{stepCount * 2}");
            stepCount = stepCount * 2;
            // 翻倍后取消效果，只生效一次
            playerData.photonView.RPC("RPC_SetNextStepDouble", RpcTarget.All, false);
        }

        if (isMoving || isProcessingMovement)
        {
            Debug.LogWarning($"[MoveByDice] 玩家 {playerData.playerName} 已经在移动中");
            return;
        }

        if (!playerData.IsRoll)
        {
            Debug.LogError($"[MoveByDice] 玩家 {playerData.playerName} 不是当前回合，不能移动！");
            return;
        }

        if (waypoints == null || waypoints.Length == 0)
        {
            Debug.LogError($"[MoveByDice] 玩家 {playerData.playerName} 路径点未初始化！");
            return;
        }

        canRollDice = false;
        StartCoroutine(MoveStepByStep(stepCount));
    }

    /// <summary>
    /// 卡牌前进效果的RPC执行
    /// </summary>
    [PunRPC]
    public void RPC_ExecuteMoveForward(int steps)
    {
        if (photonView.IsMine)
        {
            // 【修复】检查移动状态
            if (isMoving || isProcessingMovement)
            {
                Debug.LogWarning("[RPC_ExecuteMoveForward] 正在移动中，忽略新的移动请求");
                return;
            }

            // 只有本地玩家执行移动协程，保证所有客户端同步
            StartCoroutine(MoveStepByStep(steps));
        }
    }

    /// <summary>
    /// 【修复】移动协程
    /// </summary>
    public IEnumerator MoveStepByStep(int steps)
    {
        Debug.Log($"[MoveStepByStep] 玩家 {playerData.playerName} 开始移动 {steps} 步");

        isMoving = true;
        isProcessingMovement = true;

        for (int i = 0; i < steps; i++)
        {
            // 计算下一个点
            currentPoint = (currentPoint + 1) % waypoints.Length;

            if (currentPoint >= waypoints.Length)
            {
                Debug.LogError($"[MoveStepByStep] 当前点 {currentPoint} 超出范围，重置为0");
                currentPoint = 0;
            }

            Vector3 targetPos = waypoints[currentPoint].position;

            Debug.Log($"[MoveStepByStep] 第{i + 1}步，移动到点 {currentPoint}, 位置: {targetPos}");

            //// 平滑移动到目标位置
            //float elapsedTime = 0f;
            //Vector3 startPos = transform.position;
            //float moveTime = 0.5f; // 每步移动时间

            //while (elapsedTime < moveTime)
            //{
            //    if (transform == null) yield break;

            //    transform.position = Vector3.Lerp(startPos, targetPos, elapsedTime / moveTime);
            //    elapsedTime += Time.deltaTime;
            //    yield return null;
            //}

            //// 确保最终位置准确
            //transform.position = targetPos;



            float elapsedTime = 0f;
            Vector3 startPos = transform.position;
            float moveTime = 0.5f;
            while (elapsedTime < moveTime)
            {
                if (transform == null) yield break;
                elapsedTime += Time.deltaTime;
                float t = elapsedTime / moveTime;
                // 核心优化：三次方缓动，起步加速、到点减速，不再是生硬的匀速
                float easedT = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPos, targetPos, easedT);

                // 同步让相机也平滑跟随，不会生硬的跟着跳
                if (mainCamera != null)
                {
                    Vector3 targetCamPos = transform.position + topCameraOffset;
                    mainCamera.transform.position = Vector3.Lerp(
                        mainCamera.transform.position,
                        targetCamPos,
                        easedT * cameraMoveSpeed * Time.deltaTime
                    );
                }
                yield return null;
            }
            // 确保最终位置准确
            transform.position = targetPos;
            // 每到一个格子，播放弹跳反馈
            yield return PlayBounceAnimation();
            // 更新玩家数据
            playerData.currentGridIndex = currentPoint;

            // 同步位置给其他玩家
            photonView.RPC("RPC_SyncPosition", RpcTarget.OthersBuffered, targetPos, currentPoint);

            // 【修复】路过起点逻辑
            if (currentPoint == 0 && i != steps - 1)
            {
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                Debug.Log($"[MoveStepByStep] 玩家 {playerData.playerName} 路过起点，获得1000元");
            }

            yield return new WaitForSeconds(0.1f);
        }

        isMoving = false;
        isProcessingMovement = false;

        Debug.Log($"[MoveStepByStep] 玩家 {playerData.playerName} 移动完成，当前点: {currentPoint}");

        // 移动完成后执行格子事件
        ExecuteGridEffect(currentPoint);

        // 切换到背后视角
        isSwitchingToBack = true;
        isSwitchingToTop = false;
    }
    // 【修复】移除PunRPC标记，RPC不支持out参数
    void HandleBlackHole(out string title, out string desc)
    {
        // 初始化输出参数
        title = "黑洞事件";
        desc = "触发黑洞事件！你扣除1000元，其他所有玩家扣除500元！";

        // ✅ 修复1：防御性检查 - 确保玩家数据有效
        if (playerData == null)
        {
            Debug.LogWarning("[HandleBlackHole] playerData 为 null，跳过黑洞事件处理");
            return;
        }

        // ✅ 修复2：防御性检查 - 确保玩家列表有效
        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers == null)
        {
            Debug.LogWarning("[HandleBlackHole] GetAllPlayers() 返回 null");
            return;
        }

        // 触发黑洞事件：所有基础地图中成员-500元，指定成员除外，他扣除1000元
        foreach (var p in allPlayers)
        {
            // ✅ 修复3：多层防御性检查
            if (p == null) continue;
            if (p.photonView == null)
            {
                Debug.LogWarning($"[HandleBlackHole] 玩家 {p.playerName} 的 photonView 为 null，跳过");
                continue;
            }
            if (!p.gameObject.activeSelf)
            {
                Debug.Log($"[HandleBlackHole] 玩家 {p.playerName} 已被淘汰，跳过");
                continue;
            }

            // ✅ 修复4：网络同步优化 - 只在本地玩家执行，避免重复RPC
            // （因为 RPC_UpdateMoney 会同步到所有客户端，所以每个玩家只需要在自己的客户端执行一次）
            if (p == playerData)
            {
                // 自己扣1000
                p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money - 1000);
            }
            else
            {
                // 其他人扣500
                p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money - 500);
            }
        }
    }

    void HandleViolation(out string title, out string desc)
    {
        // 触发违规事件，-2000元
        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 2000);
        title = "违规事件";
        desc = "触发违规事件！扣除2000元！";
    }

    /// <summary>
    /// 【修复】同步位置RPC
    /// </summary>
    [PunRPC]
    public void RPC_SyncPosition(Vector3 pos, int gridIndex, PhotonMessageInfo info)
    {
        // 【修复】确保所有客户端都更新位置
        if (photonView.Owner.ActorNumber == info.Sender.ActorNumber)
        {
            transform.position = pos;
            currentPoint = gridIndex;

            if (playerData == null)
                playerData = GetComponent<PlayerData>();

            playerData.currentGridIndex = gridIndex;

            Debug.Log($"[RPC_SyncPosition] 更新玩家 {playerData?.playerName} 位置: {pos}");
        }
    }

    /// <summary>
    /// 向后移动指定步数
    /// </summary>
    IEnumerator MoveBackward(int steps)
    {
        // 【修复】检查是否已经在移动
        if (isMoving || isProcessingMovement)
        {
            Debug.LogWarning("[MoveBackward] 已经在移动中，忽略后退请求");
            yield break;
        }

        isMoving = true;
        isProcessingMovement = true; // 【修复】标记正在处理移动

        Debug.Log($"[MoveBackward] 开始后退 {steps} 步");

        for (int i = 0; i < steps; i++)
        {
            currentPoint = (currentPoint - 1 + waypoints.Length) % waypoints.Length;
            Vector3 targetPos = waypoints[currentPoint].position;

            //while (Vector3.Distance(transform.position, targetPos) > 0.1f)
            //{
            //    transform.position = Vector3.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);
            //    yield return null;
            //}

            //transform.position = targetPos;

            Vector3 startPos = transform.position;
            float moveTime = 0.5f;
            float elapsedTime = 0f;
            while (elapsedTime < moveTime)
            {
                if (transform == null) yield break;
                elapsedTime += Time.deltaTime;
                float t = elapsedTime / moveTime;
                // 后退也用一样的缓动，前后体验一致
                float easedT = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPos, targetPos, easedT);

                // 同步相机的平滑跟随
                if (mainCamera != null)
                {
                    Vector3 targetCamPos = transform.position + topCameraOffset;
                    mainCamera.transform.position = Vector3.Lerp(
                        mainCamera.transform.position,
                        targetCamPos,
                        easedT * cameraMoveSpeed * Time.deltaTime
                    );
                }
                yield return null;
            }
            transform.position = targetPos;
            // 后退到达也播放弹跳反馈
            yield return PlayBounceAnimation();
            photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, currentPoint);
            yield return new WaitForSeconds(0.1f);
        }

        isMoving = false;
        playerData.currentGridIndex = currentPoint;
        playerData.CheckHp();
        RefreshPlayerInfo();

        // 延迟执行格子效果
        yield return new WaitForSeconds(0.5f);

        // 检查是否还在移动状态
        if (!isMoving)
        {
            ExecuteGridEffect(currentPoint);
        }

        isProcessingMovement = false; // 【修复】标记移动处理完成
    }

    void SmoothSwitchToBackCamera()
    {
        if (mainCamera == null)
        {
            isSwitchingToBack = false;
            return;
        }
        Vector3 targetPos = transform.position + backCameraOffset;
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPos, cameraMoveSpeed * Time.deltaTime);
        Vector3 lookDir = transform.position + Vector3.up * lookAtHeight - mainCamera.transform.position;
        Quaternion targetRot = Quaternion.LookRotation(lookDir, Vector3.up);  // ✅ 修复：用Vector3.up而不是mainCamera.transform.up
        mainCamera.transform.rotation = Quaternion.Lerp(mainCamera.transform.rotation, targetRot, cameraRotateSpeed * Time.deltaTime);
        if (Vector3.Distance(mainCamera.transform.position, targetPos) < 0.1f)
            isSwitchingToBack = false;
    }

    void SmoothSwitchToTopCamera()
    {
        if (mainCamera == null)
        {
            isSwitchingToTop = false;
            return;
        }
        Vector3 targetPos = transform.position + topCameraOffset;
        Quaternion targetRot = Quaternion.Euler(topCameraRotation);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPos, cameraMoveSpeed * Time.deltaTime);
        mainCamera.transform.rotation = Quaternion.Lerp(mainCamera.transform.rotation, targetRot, cameraRotateSpeed * Time.deltaTime);
        if (Vector3.Distance(mainCamera.transform.position, targetPos) < 0.1f)
        {
            isSwitchingToTop = false;
            canRollDice = true;
        }
    }



    /// <summary>
    /// 平滑切换到骰子摄像机视角
    /// </summary>
    void SmoothSwitchToDiceCamera()
    {
        if (mainCamera == null || Dice.Instance == null)
        {
            isSwitchingToDice = false;
            return;
        }
        Vector3 targetPos = Dice.Instance.transform.position + diceCameraOffset;
        Quaternion targetRot = Quaternion.Euler(90, 0, 0);
        mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, targetPos, cameraMoveSpeed * Time.deltaTime);
        mainCamera.transform.rotation = Quaternion.Lerp(mainCamera.transform.rotation, targetRot, cameraRotateSpeed * Time.deltaTime);
        if (Vector3.Distance(mainCamera.transform.position, targetPos) < 0.1f)
        {
            isSwitchingToDice = false;
        }
    }

    /// <summary>
    /// 切换到骰子摄像机视角，用于查看骰子滚动
    /// </summary>
    public void SwitchToDiceCamera()
    {
        if (!photonView.IsMine) return;
        isSwitchingToDice = true;
        isSwitchingToBack = false;
        isSwitchingToTop = false;
    }

    /// <summary>
    /// 切换回玩家的顶视角摄像机
    /// </summary>
    public void SwitchBackToPlayerCamera()
    {
        if (!photonView.IsMine) return;
        isSwitchingToTop = true;
        isSwitchingToBack = false;
        isSwitchingToDice = false;
    }



    /// <summary>
    /// 执行格子效果 - 【关键修复】统一处理回合结束逻辑
    /// </summary>
    void ExecuteGridEffect(int gridIndex)
    {
        Debug.Log($"[ExecuteGridEffect] 被调用，格子索引：{gridIndex}, isProcessingMovement:{isProcessingMovement}");

        if (!photonView.IsMine) return;

        // 【修复】检查是否正在处理移动，避免重复触发
        if (isProcessingMovement)
        {
            Debug.LogWarning("[ExecuteGridEffect] 正在处理移动中，延迟执行格子效果");
            StartCoroutine(DelayedExecuteGridEffect(gridIndex, 1.0f));
            return;
        }

        // 应用生死有别效果
        ApplyLifeDeathEffect();

        if (MapManager.Instance == null)
        {
            Debug.LogError("[ExecuteGridEffect] MapManager.Instance 为 null！");
            return;
        }

        if (MapManager.Instance.gridList == null || gridIndex >= MapManager.Instance.gridList.Count)
        {
            Debug.LogError($"[ExecuteGridEffect] 格子数据错误");
            return;
        }

        currentGrid = MapManager.Instance.gridList[gridIndex];
        Debug.Log($"[ExecuteGridEffect] 当前格子：{currentGrid.gridName}, 类型：{currentGrid.type}");

        currentGridState = GridState.Normal;
        isCardEvent = false;
        hasDrawnCard = false;
        needConfirmToEndTurn = true; // 默认需要确认

        string title = "";
        string desc = "";
        bool showActionButton = false;

        switch (currentGrid.type)
        {
            case GridType.Start:
                HandleStartGrid(out title, out desc);
                break;
            case GridType.Home:
            case GridType.RichMan:
            case GridType.GreatHouse:
            case GridType.ThatchedCottage:
                HandlePropertyGrid(out title, out desc, out showActionButton);
                break;
            case GridType.Prison:
                // 【关键修复】监狱直接结束回合，不需要确认
                needConfirmToEndTurn = false;
                playerData.photonView.RPC("RPC_SetIsRoll", RpcTarget.All, false);
                title = "监狱";
                desc = "坐牢，本回合结束！";
                ShowEventUI(title, desc, false);
                // 延迟后自动结束回合
                StartCoroutine(AutoEndTurnAfterDelay(2f));
                return;
            case GridType.WelfareHome:
                HandleWelfareHome(out title, out desc, out showActionButton);
                break;
            case GridType.Orphanage:
                HandleOrphanage(out title, out desc, out showActionButton);
                break;
            case GridType.Normal:
                title = "普通地块";
                desc = "无特殊事件，安心休息。";
                break;
            case GridType.NiuMoEvent:
                if (CheckBaiJinMianKeng())
                {
                    title = "白金免坑！";
                    desc = "你的白金免坑卡抵消了后退效果！";
                    break;
                }
                // 【关键修复】去牛魔的 - 扣生命并后退
                needConfirmToEndTurn = false; // 不需要确认，因为会触发后退
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
                currentGridState = GridState.NiuMo;
                title = "去牛魔的";
                desc = "扣除1条生命，并后退6格！";
                ShowEventUI(title, desc, false);
                StartCoroutine(MoveBackward(6));
                return;
            case GridType.HeHeDa:
                if (CheckBaiJinMianKeng())
                {
                    title = "白金免坑！";
                    desc = "你的白金免坑卡抵消了止步效果！";
                }
                else
                {
                    HandleStopEvent(out title, out desc);
                }
                // 【关键修复】呵呵哒 - 后退3格
                needConfirmToEndTurn = false;
                currentGridState = GridState.HeHeDa;
                title = "呵呵哒";
                desc = "触发后退事件，后退3格！";
                ShowEventUI(title, desc, false);
                StartCoroutine(MoveBackward(3));
                return;
            case GridType.YunQiZhenHao:
                HandleYunQiZhenHao(out title, out desc, out showActionButton);
                break;
            case GridType.YueJin:
                // 【关键修复】跃进 - 前进3格
                needConfirmToEndTurn = false;
                currentGridState = GridState.YueJin;
                title = "跃进";
                desc = "触发跃进事件，飞跃三格！";
                ShowEventUI(title, desc, false);
                StartCoroutine(MoveStepByStep(3));
                return;
            case GridType.FirstAidKit:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                currentGridState = GridState.FirstAidKit;
                title = "急救包";
                desc = "触发急救包事件，回复1点生命！";
                break;
            case GridType.FanBa:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, Mathf.Max(1, playerData.hp - 1));
                isCardEvent = true;
                hasDrawnCard = false;
                currentGridState = GridState.FanBa;
                title = "翻吧";
                desc = "触发翻卡事件！\n已扣除1点生命，准备抽卡...";
                needConfirmToEndTurn = false; // 翻卡过程会处理
                ShowEventUI(title, desc, false);
                StartCoroutine(FanBaDrawCard());
                return;
            case GridType.ChoiceEvent:
                HandleChoiceEvent(out title, out desc);
                break;
            case GridType.HeavenGate:
                HandleHeavenGate(out title, out desc);
                break;
            case GridType.HellGate:
                HandleHellGate(out title, out desc);
                break;
            case GridType.DebuffStepHalveMinusOne:
                HandleDebuffGrid(out title, out desc);
                break;
            case GridType.LoseMoneyEvent:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1000);
                title = "掉钱";
                desc = "损失 1000 元！";
                break;
            case GridType.HuoLuanDrawEvent:
                // 【关键修复】霍乱翻卡 - 特殊处理
                needConfirmToEndTurn = false;
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, Mathf.Max(1, playerData.hp - 1));
                RefreshPlayerInfo();
                tileTitleText.text = "霍乱翻卡";
                tileDescText.text = "扣除 1 点生命，强制抽取一张负面卡片...";
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false);
                actionButton.gameObject.SetActive(false);
                StartCoroutine(HuoLuanDrawCardSequence());
                return;
            case GridType.Trap:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
                title = "陷阱";
                desc = "触发陷阱，失去 1 点生命！";
                break;
            case GridType.HeavenMoney1000:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                title = "捡钱";
                desc = "你捡到了 1000 元！";
                break;
            case GridType.HeavenMoney50:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 50);
                title = "小零钱";
                desc = "你在地上发现 50 元。";
                break;
            case GridType.HeavenHp1:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                title = "生命药水";
                desc = "你喝下生命药水，恢复 1 点生命！";
                break;
            case GridType.StopEvent:
                HandleStopEvent(out title, out desc);
                break;
            //case GridType.NormalCardEvent:
            //    HandleNormalCardEvent(out title, out desc, out showActionButton);
            //    break;
            case GridType.CardEvent:
            case GridType.NormalCardEvent:
                isCardEvent = true;
                hasDrawnCard = false;
                title = "普通道具翻卡事件";
                desc = "立马获得一次普通翻卡，代价是选择扣除500元或一条生命";
                showActionButton = false;
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false);

                // ✅ 修复：用孤儿院的按钮系统替代，保证一定能显示按钮
                ClearOrphanageButtons(); // 先清理旧按钮

                // 强制用孤儿院的按钮预制体和容器，避免赋值问题
                if (orphanageButtonContainer != null && orphanageButtonPrefab != null)
                {
                    Debug.Log("[CardEvent] 正在生成翻卡选项按钮...");

                    // 选项1：扣500元
                    GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text btn1Text = btn1.GetComponentInChildren<Text>();
                    if (btn1Text != null)
                    {
                        btn1Text.text = "扣除500元";
                        btn1Text.color = Color.white; // 强制设置文字颜色，防止透明
                    }
                    Button btn1Comp = btn1.GetComponent<Button>();
                    if (btn1Comp != null)
                    {
                        btn1Comp.onClick.RemoveAllListeners();
                        btn1Comp.onClick.AddListener(() => {
                            Debug.Log("[CardEvent] 点击了扣除500元");
                            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 500);
                            ProceedToDrawCard("已扣除500元");
                        });
                    }
                    btn1.SetActive(true); // 强制激活按钮

                    // 选项2：扣1条命
                    GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text btn2Text = btn2.GetComponentInChildren<Text>();
                    if (btn2Text != null)
                    {
                        btn2Text.text = "扣除1条生命";
                        btn2Text.color = Color.white;
                    }
                    Button btn2Comp = btn2.GetComponent<Button>();
                    if (btn2Comp != null)
                    {
                        btn2Comp.onClick.RemoveAllListeners();
                        btn2Comp.onClick.AddListener(() => {
                            Debug.Log("[CardEvent] 点击了扣除1条生命");
                            playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
                            ProceedToDrawCard("已扣除1条生命");
                        });
                    }
                    btn2.SetActive(true); // 强制激活按钮

                    Debug.Log("[CardEvent] 翻卡选项按钮生成完成！");
                }
                else
                {
                    Debug.LogError("[CardEvent] 孤儿院按钮系统未赋值！请检查PlayerMovement组件的orphanageButtonPrefab和orphanageButtonContainer");
                    // 兜底方案：直接显示确认按钮，默认扣500元
                    confirmButton.gameObject.SetActive(true);
                    confirmButton.GetComponentInChildren<Text>().text = "默认扣除500元";
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 500);
                        ProceedToDrawCard("已扣除500元");
                    });
                }
                break;
            case GridType.DemonFeast:
                HandleDemonFeast(out title, out desc);
                break;
            case GridType.Violation:
                HandleViolation(out title, out desc);
                break;
            case GridType.BlackHole:
                HandleBlackHole(out title, out desc);
                break;
            // 在你原来的格子事件处理的switch里加这个
            case GridType.GoodBrother:
                currentGridState = GridState.ChoiceEvent;
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 显示事件UI
                tileTitleText.text = "好兄弟";
                tileDescText.text = "好兄弟帮你付钱！请选择：";
                eventUI.SetActive(true);
                ClearDynamicButtons();

                // 选项1：自己扛，扣750
                GameObject btnSelf = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                Text textSelf = btnSelf.GetComponentInChildren<Text>();
                textSelf.text = "自己扛 (-750)";
                Button buttonSelf = btnSelf.GetComponent<Button>();
                buttonSelf.onClick.AddListener(() =>
                {
                    // 扣自己750，同步所有客户端
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 750);
                    ClearDynamicButtons();
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });

                // 选项2：坑兄弟，自己扣1200，兄弟扣350
                GameObject btnBrother = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                Text textBrother = btnBrother.GetComponentInChildren<Text>();
                textBrother.text = "坑兄弟 (-1200，他付350)";
                Button buttonBrother = btnBrother.GetComponent<Button>();
                buttonBrother.onClick.AddListener(() =>
                {
                    // 弹出玩家选择列表
                    ShowGoodBrotherPlayerSelect();
                });
                break;

            // 新增：黑卡格子的事件
            case GridType.BlackCardGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 给玩家加一张黑卡到背包（同步所有客户端）
                CardData blackCard = CardManager.Instance.GetCardById(21);
                playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(blackCard));

                // 显示提示UI
                tileTitleText.text = "获得黑卡！";
                tileDescText.text = "你获得了黑卡！使用它可以随机拉一个兄弟到你身边~";
                eventUI.SetActive(true);

                // 确认按钮，点完结束回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });
                break;
            // 新增：阎王帖格子事件
            case GridType.YanWangTieGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 给玩家加阎王帖到背包，同步所有客户端
                CardData yanCard = CardManager.Instance.GetCardById(22);
                playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(yanCard));

                // 显示提示
                tileTitleText.text = "获得阎王帖！";
                tileDescText.text = "你获得了阎王帖！可以把天堂的兄弟抓回普通起点~";
                eventUI.SetActive(true);

                // 确认后结束回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });
                break;
            // ========== 新增：牛逼的拆房子事件 ==========
            case GridType.RecycleHomeEvent:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 显示事件UI
                tileTitleText.text = "牛逼的拆房子！";
                tileDescText.text = "掷骰子决定回收哪个HOME房子！";
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false); // 先隐藏确认按钮

                // 只有主机能生成点数，保证所有客户端同步
                if (PhotonNetwork.IsMasterClient)
                {
                    int dicePoint = Random.Range(1, 7);
                    photonView.RPC("RPC_ProcessRecycleHome", RpcTarget.All, dicePoint);
                }
                break;

            // 新增：剥削事件格子
            case GridType.BoXueEvent:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;
                // 触发者自身扣除2000元
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 2000);

                // 显示事件UI，弹出玩家选择
                tileTitleText.text = "剥削事件";
                tileDescText.text = "你扣除了2000元，请选择要剥削的玩家，该玩家将扣除1000元给银行：";
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false);
                ClearOrphanageButtons();

                // 遍历所有其他玩家，创建选择按钮
                foreach (var targetPlayer in PlayerData.GetAllPlayers())
                {
                    if (targetPlayer == playerData) continue; // 不能剥削自己

                    GameObject btn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text btnText = btn.GetComponentInChildren<Text>();
                    btnText.text = $"剥削 {targetPlayer.playerName} (-1000)";
                    Button targetBtn = btn.GetComponent<Button>();

                    // 闭包捕获变量
                    PlayerData capturedTarget = targetPlayer;
                    targetBtn.onClick.AddListener(() =>
                    {
                        // 扣除目标玩家1000元给银行
                        capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money - 1000);

                        // 清理UI，结束回合
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            // 新增：破财不消灾事件格子
            case GridType.PoCaiEvent:
                // 设置剩余触发次数为2
                playerData.photonView.RPC("RPC_SetBreakFortuneTimes", RpcTarget.All, 2);
                title = "破财不消灾";
                desc = "触发破财不消灾事件！接下来2次收取收益时，利息将翻倍，并且你将扣除1点生命！";
                break;

            case GridType.QiongSuanEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    tileTitleText.text = "穷酸事件";
                    tileDescText.text = "你触发了穷酸事件，请选择惩罚方式：";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "扣钱 -1000元";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() =>
                    {
                        if (playerData != null && playerData.photonView != null)
                        {
                            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1000);
                        }
                        ClearOrphanageButtons();

                        // 核心判断：如果是在地狱违规分支，选完就跳到普通地图16号
                        if (MapManager.Instance.currentMapType == MapType.HellViolation)
                        {
                            StartCoroutine(JumpToNormalGrid16());
                        }
                        else
                        {
                            // 普通地图的穷酸事件，还是你原来的逻辑
                            eventUI.SetActive(false);
                            isProcessingMovement = false;
                            NetworkManager.Instance.NotifyTurnEnd();
                        }
                    });

                    GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text2 = btn2.GetComponentInChildren<Text>();
                    text2.text = "扣钱+生命 -200元、-1生命";
                    Button button2 = btn2.GetComponent<Button>();
                    button2.onClick.AddListener(() =>
                    {
                        if (playerData != null && playerData.photonView != null)
                        {
                            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 200);
                            playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
                        }
                        ClearOrphanageButtons();

                        // 核心判断：如果是在地狱违规分支，选完就跳到普通地图16号
                        if (MapManager.Instance.currentMapType == MapType.HellViolation)
                        {
                            StartCoroutine(JumpToNormalGrid16());
                        }
                        else
                        {
                            // 普通地图的穷酸事件，还是你原来的逻辑
                            eventUI.SetActive(false);
                            isProcessingMovement = false;
                            NetworkManager.Instance.NotifyTurnEnd();
                        }
                    });
                }
                break;
            // 新增：地狱止步事件
            case GridType.HellStopEvent:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 设置停留次数和生死有别状态
                playerData.photonView.RPC("RPC_SetStopRemainingTurns", RpcTarget.All, 2);
                playerData.isInLifeDeathArea = true;
                isInHell = true;

                // 显示提示
                tileTitleText.text = "地狱止步";
                tileDescText.text = "触发地狱止步事件！你将停留2回合，期间触发生死有别效果（每回合扣100元）";
                eventUI.SetActive(true);

                // 确认后结束本回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });
                break;

            // 天降甘霖：全体成员+2血
            case GridType.TianJiangGanLinEvent:
                {
                    // 因为MoveStepByStep只会在最终停下的格子执行ExecuteGridEffect
                    // 所以能走到这里，说明玩家已经停在天降甘露格子上了
                    // （如果只是经过，不会触发这个方法）

                    // 1. 原有逻辑：全体加2血
                    foreach (var p in PlayerData.GetAllPlayers())
                    {
                        if (p == null) continue;
                        p.photonView.RPC("RPC_UpdateHp", RpcTarget.All, p.hp + 2);
                    }

                    // 2. 停在这个格子，切换到捡钱分支
                    waypoints = heavenPickBranchWaypoints;
                    // 同步切换地图数据，这样格子数据才能和路径点匹配
                    MapManager.Instance.SwitchMap(MapType.HeavenPickBranch, currentPoint);

                    // 3. 移动到捡钱分支的下一个格子
                    currentPoint = 1;
                    if (waypoints != null && waypoints.Length > currentPoint)
                    {
                        transform.position = waypoints[currentPoint].position;
                        playerData.currentGridIndex = currentPoint;
                        photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, currentPoint);
                    }

                    title = "天降甘露";
                    desc = "你停在了天降甘露，进入了捡钱分支路线！";
                }
                break;

            case GridType.TianTangChoiceEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    tileTitleText.text = "幸运选择";
                    tileDescText.text = "你触发了天堂增益事件，请选择奖励：";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "领取 +1000元";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });

                    GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text2 = btn2.GetComponentInChildren<Text>();
                    text2.text = "领取 +500元、+1生命";
                    Button button2 = btn2.GetComponent<Button>();
                    button2.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 500);
                        playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            // 捡钱+500
            case GridType.TianTangPick500Event:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 500);
                title = "捡钱";
                desc = "你捡到了500元！";
                break;
            // 捡钱+2000
            case GridType.TianTangPick2000Event:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 2000);
                title = "捡钱";
                desc = "你捡到了2000元！";
                break;

            case GridType.PaiHongBaoEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    // 1. 自己先获得1000元
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);

                    // 2. 显示选择UI
                    tileTitleText.text = "派红包";
                    tileDescText.text = "你获得了1000元，请选择要发红包的玩家，他将获得500元：";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    // 3. 遍历所有其他玩家，创建选择按钮
                    foreach (var targetPlayer in PlayerData.GetAllPlayers())
                    {
                        if (targetPlayer == playerData) continue; // 不能给自己发

                        GameObject btn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                        Text btnText = btn.GetComponentInChildren<Text>();
                        btnText.text = $"给 {targetPlayer.playerName} 发红包 (+500)";
                        Button targetBtn = btn.GetComponent<Button>();

                        // 闭包捕获变量
                        PlayerData capturedTarget = targetPlayer;
                        targetBtn.onClick.AddListener(() =>
                        {
                            // 给选中的玩家加500元
                            capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money + 500);

                            // 清理UI，结束回合
                            ClearOrphanageButtons();
                            eventUI.SetActive(false);
                            isProcessingMovement = false;
                            NetworkManager.Instance.NotifyTurnEnd();
                        });
                    }
                }
                break;

            // 捡钱+1000
            case GridType.TianTangPick1000Event:
                {
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                    title = "捡钱";
                    desc = "你捡到了1000元！";
                }
                break;

            // 中招：下一次步数翻倍
            case GridType.ZhongZhaoEvent:
                {
                    // 设置步数翻倍标记
                    playerData.photonView.RPC("RPC_SetNextStepDouble", RpcTarget.All, true);
                    title = "中招";
                    desc = "触发中招事件！下一次行走步数将翻倍！";
                }
                break;

            // +1血
            case GridType.TianTangAddHp1Event:
                {
                    playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                    title = "生命恢复";
                    desc = "你恢复了1点生命！";
                }
                break;

            // +50元
            case GridType.TianTangAddMoney50Event:
                {
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 50);
                    title = "捡零钱";
                    desc = "你捡到了50元！";
                }
                break;

            case GridType.SuiJiFangChanEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    tileTitleText.text = "随机房产证";
                    tileDescText.text = "掷骰子随机获得一个HOME房子！";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);

                    // 只有主机生成随机点数，同步给所有客户端
                    if (PhotonNetwork.IsMasterClient)
                    {
                        int dicePoint = Random.Range(1, 7);
                        photonView.RPC("RPC_ProcessRandomHome", RpcTarget.All, dicePoint);
                    }
                }
                break;

            case GridType.TianTangMoneyChoiceEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    tileTitleText.text = "幸运奖励";
                    tileDescText.text = "请选择你的奖励：";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    // 选项1：直接获得750元
                    GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "直接领取 750元";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 750);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });

                    // 选项2：获得1200元，然后选一个玩家发600
                    GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text2 = btn2.GetComponentInChildren<Text>();
                    text2.text = "领取1200元，给其他玩家发600元";
                    Button button2 = btn2.GetComponent<Button>();
                    button2.onClick.AddListener(() =>
                    {
                        // 自己先加1200
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1200);

                        // 切换到玩家选择界面
                        ClearOrphanageButtons();
                        tileDescText.text = "你获得了1200元，请选择要发600元的玩家：";

                        // 遍历所有其他玩家，创建选择按钮
                        foreach (var targetPlayer in PlayerData.GetAllPlayers())
                        {
                            if (targetPlayer == playerData) continue;

                            GameObject btn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                            Text btnText = btn.GetComponentInChildren<Text>();
                            btnText.text = $"给 {targetPlayer.playerName} 发600元";
                            Button targetBtn = btn.GetComponent<Button>();

                            PlayerData capturedTarget = targetPlayer;
                            targetBtn.onClick.AddListener(() =>
                            {
                                // 给选中的玩家加600
                                capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money + 600);

                                ClearOrphanageButtons();
                                eventUI.SetActive(false);
                                isProcessingMovement = false;
                                NetworkManager.Instance.NotifyTurnEnd();
                            });
                        }
                    });
                }
                break;

            case GridType.TianTangXiaoWuEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;
                    eventUI.SetActive(true);
                    if (heavenHouseOwner != null && heavenHouseRemainingTurns > 0)
                    {
                        // 已经有占领者了
                        if (playerData != heavenHouseOwner)
                        {
                            // 其他玩家踩到，给占领者加1000，经过者扣1000
                            heavenHouseOwner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, heavenHouseOwner.money + 1000);
                            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1000); // 新增：经过者扣1000
                            tileTitleText.text = "天堂小屋";
                            tileDescText.text = $"这个小屋被{heavenHouseOwner.playerName}占领了，你支付了1000元过路费！";
                        }
                        else
                        {
                            // 占领者自己踩到，无额外效果
                            tileTitleText.text = "天堂小屋";
                            tileDescText.text = $"这是你占领的小屋，剩余有效时间：{heavenHouseRemainingTurns}回合";
                        }
                    }
                    else
                    {
                        // 没有占领者，当前玩家成为新的占领者
                        photonView.RPC("RPC_SetHeavenHouseOwner", RpcTarget.All, playerData.photonView.ViewID, 2);
                        tileTitleText.text = "天堂小屋";
                        tileDescText.text = "你占领了天堂小屋！接下来2回合，其他玩家踩到这里你都会收到1000元！";
                    }
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            case GridType.TopFlipCardEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    // 加空判断，防止崩溃
                    if (playerData != null && playerData.photonView != null)
                    {
                        // 1. 给你加1点生命，和你图片里的一样
                        playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                        // 2. 给你加无伤翻卡Buff，下一次翻卡无视debuff
                        playerData.photonView.RPC("RPC_SetNoDamageFlipCard", RpcTarget.All, true);
                    }

                    // 显示提示，不会再空白了
                    title = "顶级翻卡";
                    desc = "你恢复了1点生命！获得了无伤翻卡能力：下一次翻卡将无视所有debuff，不会受到任何伤害！";

                    // 确认按钮的逻辑
                    eventUI.SetActive(true);
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            case GridType.DiceRedPacketEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    // 1. 触发格子的玩家，立即恢复1点生命值
                    playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);

                    // 2. 由主机统一处理所有玩家的摇骰子，保证多人同步
                    if (PhotonNetwork.IsMasterClient)
                    {
                        // 遍历所有在线玩家，每个玩家都摇两次骰子
                        foreach (var targetPlayer in PlayerData.GetAllPlayers())
                        {
                            if (targetPlayer == null) continue;

                            // 每个玩家摇两次1-6的骰子
                            int dicePoint1 = Random.Range(1, 7);
                            int dicePoint2 = Random.Range(1, 7);
                            int totalPoint = dicePoint1 + dicePoint2;
                            int rewardMoney = totalPoint * 100; // 总数×100的金钱奖励

                            // 给对应玩家发放奖励，同步所有客户端
                            targetPlayer.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, targetPlayer.money + rewardMoney);
                        }
                    }

                    // 3. 显示事件提示
                    tileTitleText.text = "骰子红包";
                    tileDescText.text = "红包生效！所有玩家都摇了两次骰子，每个人都获得了自己骰子总数×100的金钱！你额外恢复了1点生命值！";

                    eventUI.SetActive(true);
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            case GridType.TianShenCardGrid:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    // 给玩家添加天神卡到背包，自动同步所有客户端
                    CardData tianShenCard = CardManager.Instance.GetCardById(23);
                    playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(tianShenCard));

                    // 显示事件提示
                    tileTitleText.text = "获得天神卡！";
                    tileDescText.text = "你获得了天神道具卡！这张卡可以存入背包，随时点击使用：使用时可选择，要么自己跳过一次地狱，要么让任意玩家跳过一次天堂！";

                    eventUI.SetActive(true);
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            // 新增：白金免坑卡格子事件
            case GridType.BaiJinMianKengGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;
                // 给玩家加白金免坑卡到背包，同步所有客户端
                CardData mianKengCard = CardManager.Instance.GetCardById(24);
                if (mianKengCard != null)
                {
                    playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(mianKengCard));
                }
                // 显示提示
                tileTitleText.text = "获得白金免坑卡！";
                tileDescText.text = "你获得了白金免坑卡！使用它可以抵挡2次止步倒退效果~";
                eventUI.SetActive(true);
                // 确认后结束回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });
                break;

            // 新增：舍己为人大红包格子
            case GridType.SheJiWeiRenGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 1. 自己先获得2000元
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 2000);

                // 2. 主机生成骰子点数（保证所有客户端同步）
                int shejiDicePoint = 1;
                if (PhotonNetwork.IsMasterClient)
                {
                    shejiDicePoint = Random.Range(1, 7); // 1-6的骰子点数
                }

                // 3. 收集其他玩家
                List<PlayerData> otherPlayers = new List<PlayerData>();
                foreach (var p in PlayerData.GetAllPlayers())
                {
                    if (p != null && p != playerData)
                    {
                        otherPlayers.Add(p);
                    }
                }

                // 4. 根据玩家数量分钱
                string giveDesc = "";
                if (otherPlayers.Count >= 2)
                {
                    // 玩家足够，分给前2名玩家
                    int giveMoney = shejiDicePoint * 100;
                    otherPlayers[0].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, otherPlayers[0].money + giveMoney);
                    otherPlayers[1].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, otherPlayers[1].money + giveMoney);
                    giveDesc = $"给 {otherPlayers[0].playerName}、{otherPlayers[1].playerName} 各 {giveMoney} 元";
                }
                else if (otherPlayers.Count == 1)
                {
                    // 玩家不足，只分给剩下的1名玩家
                    int giveMoney = shejiDicePoint * 100;
                    otherPlayers[0].photonView.RPC("RPC_UpdateMoney", RpcTarget.All, otherPlayers[0].money + giveMoney);
                    giveDesc = $"给 {otherPlayers[0].playerName} {giveMoney} 元";
                }

                // 5. 显示提示UI
                tileTitleText.text = "舍己为人大红包";
                tileDescText.text = $"你获得了2000元！{giveDesc}";
                eventUI.SetActive(true);

                // 6. 确认后结束回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    NetworkManager.Instance.NotifyTurnEnd();
                });
                break;

            // ========== 新增：两个新格子的处理 ==========
            // 飞跃事件：飞跃三格
            case GridType.FeiYueEvent:
                {
                    title = "飞跃";
                    desc = "触发飞跃事件，跃进两格！";
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    StartCoroutine(MoveStepByStep(2));
                }
                break;

            // 恭喜发财事件：选择赠予一名玩家1000元
            case GridType.GongXiFaCaiEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;
                    // 自己先获得1000元
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                    // 显示选择UI
                    tileTitleText.text = "恭喜发财";
                    tileDescText.text = "你获得了1000元，请选择要赠予的玩家，他将获得1000元：";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();
                    // 遍历所有其他玩家，创建选择按钮
                    foreach (var targetPlayer in PlayerData.GetAllPlayers())
                    {
                        if (targetPlayer == playerData) continue; // 不能给自己
                        GameObject btn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                        Text btnText = btn.GetComponentInChildren<Text>();
                        btnText.text = $"赠予 {targetPlayer.playerName} 1000元";
                        Button targetBtn = btn.GetComponent<Button>();
                        // 闭包捕获变量
                        PlayerData capturedTarget = targetPlayer;
                        targetBtn.onClick.AddListener(() =>
                        {
                            // 给选中的玩家加1000元
                            capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money + 1000);
                            // 清理UI，结束回合
                            ClearOrphanageButtons();
                            eventUI.SetActive(false);
                            isProcessingMovement = false;
                            NetworkManager.Instance.NotifyTurnEnd();
                        });
                    }
                }
                break;

            case GridType.ZhongJiangEvent:
                {
                    // 中奖事件：每个玩家摇一次骰子，获得点数*100的钱
                    StringBuilder sb = new StringBuilder();
                    sb.Append("🎉 中奖了！\n");

                    // 遍历所有玩家，每个人摇一次骰子
                    foreach (var player in PlayerData.GetAllPlayers())
                    {
                        if (player == null) continue;

                        // 摇骰子，1-6点（Unity的Random.Range左闭右开，所以写1,7）
                        int dicePoint = Random.Range(1, 7);
                        int reward = dicePoint * 100;

                        // 给玩家加钱，自动同步给所有联机玩家
                        player.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, player.money + reward);

                        // 拼接提示文字
                        sb.Append($"{player.photonView.Owner.NickName} 摇出{dicePoint}点，获得{reward}元！\n");
                    }

                    title = "中奖";
                    desc = sb.ToString().Trim();
                }
                break;

            case GridType.BlackGoldCardGrid:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    // 获得黑金卡，存入背包
                    CardData card = CardManager.Instance.GetCardById(25);
                    playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(card));

                    tileTitleText.text = "获得黑金卡";
                    tileDescText.text = "你获得了【黑金卡】，已存入背包，可随时使用！";
                    eventUI.SetActive(true);

                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        NetworkManager.Instance.NotifyTurnEnd();
                    });
                }
                break;

            case GridType.LoveMeEvent:
                {
                    HandleLoveMeEvent(out title, out desc, out showActionButton);
                }
                break;


            // 把这个case加到switch里就行，位置随便，只要在switch里
            case GridType.TianTangShareEvent:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    tileTitleText.text = "天堂福利事件";
                    tileDescText.text = "你可以选择：\n1. 自己独拿750块\n2. 总共1200，分600给所有玩家";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    // 第一个选择：自己拿750
                    GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "自己独拿750";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() => {
                        // 自己加750
                        if (playerData != null && playerData.photonView != null)
                        {
                            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 750);
                        }
                        // 显示结果
                        tileTitleText.text = "事件完成";
                        tileDescText.text = "你获得了750块！";
                        ClearOrphanageButtons();
                        confirmButton.gameObject.SetActive(true);
                        confirmButton.GetComponentInChildren<Text>().text = "确认";
                        playerData.CheckMoney();
                        RefreshPlayerInfo();
                    });

                    // 第二个选择：分600给所有人
                    GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    Text text2 = btn2.GetComponentInChildren<Text>();
                    text2.text = "分600给所有人";
                    Button button2 = btn2.GetComponent<Button>();
                    button2.onClick.AddListener(() => {
                        // 所有玩家都加600，相当于你拿600，分600给别人，总共1200
                        foreach (var p in PlayerData.GetAllPlayers())
                        {
                            if (p != null && p.photonView != null)
                            {
                                p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money + 600);
                            }
                        }
                        // 显示结果
                        tileTitleText.text = "事件完成";
                        tileDescText.text = "你和所有玩家都获得了600块！";
                        ClearOrphanageButtons();
                        confirmButton.gameObject.SetActive(true);
                        confirmButton.GetComponentInChildren<Text>().text = "确认";
                        RefreshPlayerInfo();
                    });
                }
                break;
        }

        playerData.CheckMoney();
        playerData.CheckHp();
        // 修复：只有当存在默认的事件标题时，才执行默认的UI显示
        // 如果标题为空，说明当前格子已经自定义处理了UI，无需重复执行
        if (!string.IsNullOrEmpty(title))
        {
            ShowEventUI(title, desc, showActionButton);
        }
        RefreshPlayerInfo();
    }

    // 【修复】延迟执行格子效果的方法
    IEnumerator DelayedExecuteGridEffect(int gridIndex, float delay)
    {
        yield return new WaitForSeconds(delay);

        // 再次检查移动状态
        if (!isProcessingMovement)
        {
            ExecuteGridEffect(gridIndex);
        }
    }

    // ========== 格子处理辅助方法 ==========
    void HandleStartGrid(out string title, out string desc)
    {
        playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
        title = "起点（到达）";
        desc = "刚好停在起点，获得 1 条生命！";
    }

    void HandlePropertyGrid(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        title = "";  // 默认空，防止后续ShowEventUI覆盖
        desc = "";

        // 【关键修复】遍历所有玩家，找到这个格子的真正所有者
        PlayerData owner = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p.ownedPropertyIds.Contains(currentGrid.id))
            {
                owner = p;
                break;
            }
        }

        if (owner == null)
        {
            // 无主的格子，正常购买
            title = $"{currentGrid.gridName}（无主）";
            desc = $"占领价格：{currentGrid.buyPrice}\n收益：{currentGrid.reward}\n利息：{currentGrid.interest}\n回收价：{currentGrid.sellPrice}";
            showActionButton = true;
            currentGridState = GridState.Buy;
        }
        else if (owner == playerData)
        {
            // 自己的格子，加收益
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + currentGrid.reward);
            title = $"{currentGrid.gridName}（你的地）";
            desc = $"获得收益：+{currentGrid.reward}\n可回收：{currentGrid.sellPrice}";
            showActionButton = true;
            currentGridState = GridState.Recycle;
        }
        else
        {
            // ✅ 别人的格子！弹出两个选择：交利息 或者 强占
            currentGridState = GridState.PropertyChoice;  // ✅ 使用独立的状态！

            isProcessingMovement = true;
            eventUI.SetActive(true);
            confirmButton.gameObject.SetActive(false);
            ClearOrphanageButtons();

            // 设置UI文本
            tileTitleText.text = $"{currentGrid.gridName}（{owner.playerName}的地）";
            tileDescText.text = $"路过他人地产，请选择：\n- 交过路费：-{currentGrid.interest}\n- 强占此地：-{currentGrid.seizePrice}";

            // 第一个按钮：交过路费
            GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            Button payBtn = btn1.GetComponent<Button>();
            payBtn.GetComponentInChildren<Text>().text = $"交过路费 {currentGrid.interest}";
            payBtn.onClick.AddListener(() => OnPayInterestClick(owner));

            // 第二个按钮：强占
            GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            Button seizeBtn = btn2.GetComponent<Button>();
            seizeBtn.GetComponentInChildren<Text>().text = $"强占 {currentGrid.seizePrice}";
            seizeBtn.onClick.AddListener(() => OnSeizePropertyClick(owner));

            // ✅ 关键：title 设为空，防止后续 ShowEventUI 覆盖我们的UI
            title = "";
            desc = "";
            showActionButton = false;
        }
    }

    // 交过路费的处理
    void OnPayInterestClick(PlayerData owner)
    {
        if (playerData == null || owner == null) return;
        int interest = currentGrid.interest;
        // 新增：处理破财不消灾效果
        if (owner.breakFortuneRemainingTimes > 0)
        {
            // 利息翻倍
            interest = interest * 2;
            // 所有者扣除1点生命
            owner.photonView.RPC("RPC_UpdateHp", RpcTarget.All, owner.hp - 1);
            Debug.Log($"[破财不消灾] 玩家 {owner.playerName} 触发效果，利息翻倍，剩余次数：{owner.breakFortuneRemainingTimes - 1}");
        }
        // 黑金卡免租（修复：支持2次免租）
        if (playerData.buffs.Contains(BuffType.BlackGoldFreeRent))
        {
            Debug.Log("黑金卡生效：本次免交租！");
            // 减少免租次数，而非直接移除Buff
            playerData.blackGoldFreeRentRemainingTimes--;
            if (playerData.blackGoldFreeRentRemainingTimes <= 0)
            {
                playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.BlackGoldFreeRent);
            }
            else
            {
                playerData.photonView.RPC("RPC_SetBlackGoldFreeRentTimes", RpcTarget.All, playerData.blackGoldFreeRentRemainingTimes);
            }
            eventUI.SetActive(false);
            NetworkManager.Instance.NotifyTurnEnd();
            return;
        }
        // ========== ✅ 修改：调用生命值兑换 ==========
        CheckHpExchange(interest, () => {
            // 兑换成功或金钱足够，正常交租
            int rent = currentGrid.interest;
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - rent);
            owner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, owner.money + rent);
            // 关闭UI，结束回合
            eventUI.SetActive(false);
            foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            isProcessingMovement = false;
            NetworkManager.Instance.NotifyTurnEnd();
        }, () => {
            // 兑换失败或玩家取消，淘汰玩家
            playerData.photonView.RPC("RPC_PlayerEliminate", RpcTarget.All, playerData.photonView.Owner.ActorNumber);
            eventUI.SetActive(false);
            foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
        });
    }

    // 强占地产的处理
    void OnSeizePropertyClick(PlayerData owner)
    {
        if (playerData == null || owner == null) return;
        int seizePrice = currentGrid.seizePrice;

        //// ========== ✅ 在这里添加无力支付判断 ==========
        //if (playerData.money < seizePrice)
        //{
        //    // 资金不足，直接淘汰玩家
        //    playerData.photonView.RPC("RPC_PlayerEliminate", RpcTarget.All, playerData.photonView.Owner.ActorNumber);
        //    // 关闭UI
        //    eventUI.SetActive(false);
        //    if (orphanageButtonContainer != null)
        //    {
        //        foreach (Transform child in orphanageButtonContainer)
        //        {
        //            Destroy(child.gameObject);
        //        }
        //    }
        //    return;
        //}

        //// 扣自己的强占费，加给原来的所有者
        //playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - seizePrice);
        //owner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, owner.money + seizePrice);
        //// 转移地产所有权：从原来的所有者移除，添加给自己
        //owner.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, currentGrid.id);
        //playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, currentGrid.id);
        //Debug.Log($"玩家 {playerData.playerName} 强占了 {owner.playerName} 的地产 {currentGrid.gridName}");
        //// 关闭UI，结束回合
        //eventUI.SetActive(false);
        //if (orphanageButtonContainer != null)
        //{
        //    foreach (Transform child in orphanageButtonContainer)
        //    {
        //        Destroy(child.gameObject);
        //    }
        //}
        //isProcessingMovement = false;
        //NetworkManager.Instance.NotifyTurnEnd();

        // ========== ✅ 生命值兑换金钱逻辑 ==========
        CheckHpExchange(seizePrice, () => {
            // 兑换成功或金钱足够，正常强占
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - seizePrice);
            owner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, owner.money + seizePrice);
            owner.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, currentGrid.id);
            playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, currentGrid.id);
            Debug.Log($"玩家 {playerData.playerName} 强占了 {owner.playerName} 的地产 {currentGrid.gridName}");
            // 关闭UI，结束回合
            eventUI.SetActive(false);
            if (orphanageButtonContainer != null)
            {
                foreach (Transform child in orphanageButtonContainer)
                {
                    Destroy(child.gameObject);
                }
            }
            isProcessingMovement = false;
            NetworkManager.Instance.NotifyTurnEnd();
        }, () => {
            // 兑换失败或玩家取消，淘汰玩家
            playerData.photonView.RPC("RPC_PlayerEliminate", RpcTarget.All, playerData.photonView.Owner.ActorNumber);
            eventUI.SetActive(false);
            if (orphanageButtonContainer != null)
            {
                foreach (Transform child in orphanageButtonContainer)
                {
                    Destroy(child.gameObject);
                }
            }
        });
    }

    void HandleWelfareHome(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        // 恭喜发财事件：全员获得2000元
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p == null || p.photonView == null) continue;
            p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money + 2000);
        }
        title = "福利院";
        desc = "恭喜发财事件：全员获得2000元";
        // 清空按钮容器
        if (orphanageButtonContainer != null)
        {
            foreach (Transform child in orphanageButtonContainer)
            {
                Destroy(child.gameObject);
            }
        }
    }

    void HandleOrphanage(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        title = "孤儿院";
        // 1. 全员扣1000元，加空判断防止崩溃
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p == null || p.photonView == null) continue;
            p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money - 1000);
        }

        // 检查UI是否已经做好，做好了就启用选择功能
        if (orphanageButtonContainer != null && orphanageButtonPrefab != null && eventUI != null)
        {
            currentGridState = GridState.Orphanage;
            showActionButton = true;
            desc = "全员基础捐赠 1000 元！\n到点成员触发点钱换命事件：\n额外捐赠1000元 或者 1500元换取一命";
        }
        else
        {
            // 没做好UI的时候，只显示基础提示，不会报错
            desc = "全员基础捐赠 1000 元！";
        }
    }

    void HandleCardEvent(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = true;
        isCardEvent = true;
        hasDrawnCard = false;
        currentGridState = GridState.CardEvent;
        title = "普通翻卡";
        desc = "请选择翻卡代价：\n扣除 500 元 或 扣除 1 条生命";
    }

    IEnumerator HandleCardEventCoroutine()
    {
        isCardEvent = true;
        hasDrawnCard = false;
        currentGridState = GridState.CardEvent;

        // 只需要调用抽卡请求，剩下的主机会帮你处理
        CardManager.Instance.RequestDrawCard();

        // 删掉下面所有的代码！这些都是用randomCard的，现在不需要了
        // 原来的switch判断、翻卡动画、等待确认这些，主机会自动做完
        yield break;
    }

    void HandleYunQiZhenHao(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        currentGridState = GridState.YunQiZhenHao;
        showActionButton = true;
        title = "运气真好";
        desc = "触发拾取事件：\n请选择获得奖励：";
    }

    void HandleChoiceEvent(out string title, out string desc)
    {
        currentGridState = GridState.ChoiceEvent;
        isDrawingDestiny = false;
        destinyResultReady = false;
        title = "听天由命";
        desc = "点击确认开始命运翻牌...\n翻牌将决定你进入天堂或地狱！";
    }

    void HandleHeavenGate(out string title, out string desc)
    {

        // 👇 新加的Buff检查，加在这里！
        if (playerData.buffs.Contains(BuffType.SkipHeavenOnce))
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.SkipHeavenOnce);
            title = "天神Buff生效";
            desc = "你的天神Buff生效了！自动跳过了天堂，继续留在普通地图！";
            return;
        }

        if (currentGrid.gridName.Contains("天堂出口"))
        {
            needConfirmToEndTurn = false;
            title = "天堂出口";
            desc = "完成天堂试炼！\n传送至主地图的大富翁...";
            StartCoroutine(TeleportToNormalMap(20, "天堂"));
        }
        else
        {
            title = "天堂入口";
            desc = "欢迎来到天堂！\n步数+1，每回合获得100元";
        }
    }

    void HandleHellGate(out string title, out string desc)
    {

        // 👇 新加的Buff检查，加在这里！
        if (playerData.buffs.Contains(BuffType.SkipHellOnce))
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.SkipHellOnce);
            title = "天神Buff生效";
            desc = "你的天神Buff生效了！自动跳过了地狱，继续留在普通地图！";
            return;
        }

        if (currentGrid.gridName.Contains("地狱出口"))
        {
            needConfirmToEndTurn = false;
            title = "地狱出口";
            desc = "逃离地狱成功！\n传送至主地图的HOME1...";
            StartCoroutine(TeleportToNormalMap(1, "地狱"));
        }
        else
        {
            title = "地狱入口";
            desc = "欢迎来到地狱！\n步数-1，每回合扣除100元";
        }
    }

    void HandleDebuffGrid(out string title, out string desc)
    {
        if (!playerData.buffs.Contains(BuffType.StepHalvedMinusOne))
            playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.StepHalvedMinusOne);
        title = "中招";
        desc = "下一次行走步数将变为 (基础步数÷2 - 1)！";
    }

    ///// <summary>
    ///// 【新增】延迟自动结束回合
    ///// </summary>
    //IEnumerator AutoEndTurnAfterDelay(float delay)
    //{
    //    yield return new WaitForSeconds(delay);
    //    if (!isTurnEnded)
    //    {
    //        isTurnEnded = true;
    //        Debug.Log("[AutoEndTurnAfterDelay] 自动结束回合");
    //        NetworkManager.Instance.NotifyTurnEnd();
    //    }
    //}

    IEnumerator AutoEndTurnAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        // ✅ 修复：调用统一的清理方法，而不是直接结束回合
        EndTurnCleanup();
    }

    void ApplyLifeDeathEffect()
    {
        if (playerData == null) return;
        if (playerData.buffs.Contains(BuffType.LifeDeathHeaven))
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 100);
            Debug.Log("[生死有别-天堂] 获得100元");
        }
        else if (playerData.buffs.Contains(BuffType.LifeDeathHell))
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 100);
            playerData.CheckMoney();
            Debug.Log("[生死有别-地狱] 扣除100元");
        }
    }

    void ShowEventUI(string title, string desc, bool showAction)
    {
        Debug.Log($"[ShowEventUI] 标题：{title}, 需要确认：{needConfirmToEndTurn}");
        if (eventUI == null) return;
        eventUI.SetActive(true);
        if (tileTitleText != null) tileTitleText.text = title;
        if (tileDescText != null) tileDescText.text = desc;
        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(true);
            Text btnText = confirmButton.GetComponentInChildren<Text>();
            if (btnText != null) btnText.text = "确认";
        }
        actionButton.gameObject.SetActive(false);
        ClearOrphanageButtons();
        ClearCardEventButtons();
        ClearYunQiButtons();
        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
        if (showAction)
        {
            SetupActionButton();
        }
    }

    void SetupActionButton()
    {
        switch (currentGridState)
        {
            case GridState.Buy:
                actionButton.gameObject.SetActive(true);
                actionButton.GetComponentInChildren<Text>().text = "购买";
                break;
            case GridState.Recycle:
                actionButton.gameObject.SetActive(true);
                actionButton.GetComponentInChildren<Text>().text = "回收";
                break;
            case GridState.Orphanage:
                confirmButton.gameObject.SetActive(false);
                CreateOrphanageButtons();
                break;
            case GridState.CardEvent:
                confirmButton.gameObject.SetActive(false);
                CreateCardEventButtons();
                break;
            case GridState.NiuMo:
            case GridState.HeHeDa:
            case GridState.YueJin:
            case GridState.FirstAidKit:
                confirmButton.gameObject.SetActive(true);
                confirmButton.GetComponentInChildren<Text>().text = "确认";
                break;
            case GridState.FanBa:
                confirmButton.gameObject.SetActive(false);
                actionButton.gameObject.SetActive(false);
                break;
            case GridState.YunQiZhenHao:
                confirmButton.gameObject.SetActive(false);
                CreateYunQiButtons();
                break;
            case GridState.ChoiceEvent:
                if (!isDrawingDestiny && !destinyResultReady)
                    confirmButton.GetComponentInChildren<Text>().text = "开始翻牌";
                else if (destinyResultReady)
                    confirmButton.GetComponentInChildren<Text>().text = "确认进入";
                else
                    confirmButton.gameObject.SetActive(false);
                actionButton.gameObject.SetActive(false);
                break;
        }
    }

    // ========== 按钮创建和清理方法 ==========
    // 创建孤儿院的两个选择按钮
    void CreateOrphanageButtons()
    {
        if (orphanageButtonPrefab == null || orphanageButtonContainer == null) return;

        // 先清空旧的按钮
        ClearOrphanageButtons();

        // 第一个按钮：捐1000元
        GameObject btn1Obj = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
        btn1Obj.transform.SetParent(orphanageButtonContainer, false);
        dynamicOrphanageOption1 = btn1Obj.GetComponent<Button>();
        Text btn1Text = btn1Obj.GetComponentInChildren<Text>();
        if (btn1Text != null) btn1Text.text = "捐 1000 元";
        dynamicOrphanageOption1.onClick.AddListener(OnOrphanageOption1);

        // 第二个按钮：捐1500元换1命
        GameObject btn2Obj = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
        btn2Obj.transform.SetParent(orphanageButtonContainer, false);
        dynamicOrphanageOption2 = btn2Obj.GetComponent<Button>();
        Text btn2Text = btn2Obj.GetComponentInChildren<Text>();
        if (btn2Text != null) btn2Text.text = "捐 1500 元 (+1生命)";
        dynamicOrphanageOption2.onClick.AddListener(OnOrphanageOption2);
    }


    // 清空孤儿院的按钮
    public void ClearOrphanageButtons()
    {
        if (dynamicOrphanageOption1 != null) { Destroy(dynamicOrphanageOption1.gameObject); dynamicOrphanageOption1 = null; }
        if (dynamicOrphanageOption2 != null) { Destroy(dynamicOrphanageOption2.gameObject); dynamicOrphanageOption2 = null; }
        if (orphanageButtonContainer != null)
        {
            foreach (Transform child in orphanageButtonContainer)
            {
                Destroy(child.gameObject);
            }
        }
    }

    void CreateCardEventButtons()
    {
        if (cardEventButtonPrefab == null || cardEventButtonContainer == null) return;
        GameObject btn1Obj = Instantiate(cardEventButtonPrefab, cardEventButtonContainer);
        btn1Obj.transform.SetParent(cardEventButtonContainer, false);
        cardOptionMoney = btn1Obj.GetComponent<Button>();
        Text btn1Text = btn1Obj.GetComponentInChildren<Text>();
        if (btn1Text != null) btn1Text.text = "扣除 500 元";
        if (playerData.money < 500)
        {
            btn1Text.text = "金钱不足";
            cardOptionMoney.interactable = false;
        }
        else
        {
            cardOptionMoney.onClick.AddListener(OnCardOptionMoney);
        }
        GameObject btn2Obj = Instantiate(cardEventButtonPrefab, cardEventButtonContainer);
        btn2Obj.transform.SetParent(cardEventButtonContainer, false);
        cardOptionHp = btn2Obj.GetComponent<Button>();
        Text btn2Text = btn2Obj.GetComponentInChildren<Text>();
        if (btn2Text != null) btn2Text.text = "扣除 1 条生命";
        if (playerData.hp <= 1)
        {
            btn2Text.text = "生命不足";
            cardOptionHp.interactable = false;
        }
        else
        {
            cardOptionHp.onClick.AddListener(OnCardOptionHp);
        }
    }

    void ClearCardEventButtons()
    {
        if (cardOptionMoney != null) { Destroy(cardOptionMoney.gameObject); cardOptionMoney = null; }
        if (cardOptionHp != null) { Destroy(cardOptionHp.gameObject); cardOptionHp = null; }
        if (cardEventButtonContainer != null)
        {
            foreach (Transform child in cardEventButtonContainer)
                Destroy(child.gameObject);
        }
    }

    void CreateYunQiButtons()
    {
        if (yunQiButtonPrefab == null || yunQiButtonContainer == null) return;
        GameObject btn1Obj = Instantiate(yunQiButtonPrefab, yunQiButtonContainer);
        btn1Obj.transform.SetParent(yunQiButtonContainer, false);
        yunQiOptionMoney = btn1Obj.GetComponent<Button>();
        Text btn1Text = btn1Obj.GetComponentInChildren<Text>();
        if (btn1Text != null) btn1Text.text = "获得 1500 元";
        yunQiOptionMoney.onClick.AddListener(OnYunQiOptionMoney);
        GameObject btn2Obj = Instantiate(yunQiButtonPrefab, yunQiButtonContainer);
        btn2Obj.transform.SetParent(yunQiButtonContainer, false);
        yunQiOptionHp = btn2Obj.GetComponent<Button>();
        Text btn2Text = btn2Obj.GetComponentInChildren<Text>();
        if (btn2Text != null) btn2Text.text = "获得 1 条生命";
        yunQiOptionHp.onClick.AddListener(OnYunQiOptionHp);
    }

    void ClearYunQiButtons()
    {
        if (yunQiOptionMoney != null) { Destroy(yunQiOptionMoney.gameObject); yunQiOptionMoney = null; }
        if (yunQiOptionHp != null) { Destroy(yunQiOptionHp.gameObject); yunQiOptionHp = null; }
        if (yunQiButtonContainer != null)
        {
            foreach (Transform child in yunQiButtonContainer)
                Destroy(child.gameObject);
        }
    }

    // ========== 按钮点击事件 ==========

    void OnCardOptionMoney()
    {
        if (playerData.money >= 500)
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 500);
            ProceedToDrawCard("扣除500元");
        }
        else
        {
            tileDescText.text = "金钱不足！";
        }
        RefreshPlayerInfo();
    }

    void OnCardOptionHp()
    {
        if (playerData.hp > 1)
        {
            playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
            ProceedToDrawCard("扣除1条生命");
        }
        else
        {
            tileDescText.text = "生命不足！";
        }
        RefreshPlayerInfo();
    }
    void ProceedToDrawCard(string costText)
    {
        hasDrawnCard = true;
        // ✅ 先清理所有按钮，防止重复点击
        ClearOrphanageButtons();
        ClearCardEventButtons();

        bool luckyMode = playerData.buffs.Contains(BuffType.LuckyCard);
        if (luckyMode)
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LuckyCard);
            costText += "（幸运卡生效！）";
        }
        // 关闭事件UI，准备显示翻卡动画
        if (eventUI != null) eventUI.SetActive(false);

        // ✅ 强制激活翻卡面板，不管之前是什么状态
        if (cardDrawPanel != null)
        {
            cardDrawPanel.SetActive(true);
            cardDrawPanel.transform.SetAsLastSibling(); // 强制显示在最上层
            cardNameText.text = "???";
            cardDescText.text = costText + "\n正在翻卡...";
            cardImage.color = Color.gray;
            Debug.Log("[ProceedToDrawCard] 翻卡面板已激活！");
        }
        else
        {
            Debug.LogError("[ProceedToDrawCard] cardDrawPanel 未赋值！请在Inspector中检查");
            // 兜底：直接结束回合
            isProcessingMovement = false;
            NetworkManager.Instance.NotifyTurnEnd();
            return;
        }

        // ✅ 修复：启动超时协程，保存引用以便正确停止
        if (drawCardTimeoutCoroutine != null)
            StopCoroutine(drawCardTimeoutCoroutine);
        drawCardTimeoutCoroutine = StartCoroutine(DrawCardTimeoutCoroutine());

        // 请求抽卡
        CardManager.Instance.RequestDrawCard(luckyMode);
    }

    // ✅ 新增：抽卡超时处理协程
    IEnumerator DrawCardTimeoutCoroutine()
    {
        yield return new WaitForSeconds(5f);
        // 如果5秒后还在翻卡状态，说明抽卡失败
        if (hasDrawnCard && cardDrawPanel != null && cardDrawPanel.activeSelf)
        {
            Debug.LogError("[翻卡超时] 5秒内未收到抽卡结果，自动结束");
            cardDrawPanel.SetActive(false);
            eventUI.SetActive(true);
            tileDescText.text = "抽卡超时，请重试！";
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() => {
                eventUI.SetActive(false);
                isProcessingMovement = false;
                NetworkManager.Instance.NotifyTurnEnd();
            });
        }
    }

    IEnumerator FanBaDrawCard()
    {
        // ================== 顶级翻卡Buff检查 ==================
        if (playerData.hasNoDamageFlipCard)
        {
            // 一次性生效，使用后自动清空Buff
            playerData.photonView.RPC("RPC_SetNoDamageFlipCard", RpcTarget.All, false);
            Debug.Log("[顶级翻卡] 无伤生效，本次翻卡无视所有负面效果！");
            // 关闭所有面板，直接结束回合
            cardDrawPanel?.SetActive(false);
            eventUI.SetActive(false);
            NetworkManager.Instance.NotifyTurnEnd();
            yield break; // 终止协程，跳过后面所有的翻卡负面逻辑
        }

        yield return null;

        // ✅ 关键修复1：设置翻卡状态标志
        hasDrawnCard = true;
        isProcessingMovement = true; // 防止回合提前结束

        // ✅ 关键修复2：清理按钮
        ClearCardEventButtons();
        ClearOrphanageButtons();

        // ✅ 关键修复3：检查幸运卡Buff
        bool luckyMode = playerData.buffs.Contains(BuffType.LuckyCard);
        if (luckyMode)
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LuckyCard);
            tileDescText.text += "\n（幸运卡生效！）";
        }

        // ✅ 关键修复4：关闭事件UI，准备显示翻卡动画
        if (eventUI != null) eventUI.SetActive(false);

        // ✅ 关键修复5：激活翻卡面板，设置初始状态（与普通翻卡完全一致）
        if (cardDrawPanel != null)
        {
            cardDrawPanel.SetActive(true);
            cardDrawPanel.transform.SetAsLastSibling(); // 强制显示在最上层
            cardNameText.text = "???";
            cardDescText.text = "已扣除1点生命\n正在翻卡...";
            cardImage.color = Color.gray;
            Debug.Log("[FanBaDrawCard] 翻卡面板已激活！");
        }
        else
        {
            Debug.LogError("[FanBaDrawCard] cardDrawPanel 未赋值！请在Inspector中检查");
            // 兜底：直接结束回合
            isProcessingMovement = false;
            NetworkManager.Instance.NotifyTurnEnd();
            yield break;
        }

        // ✅ 关键修复6：启动超时协程（与普通翻卡一致，使用引用保存）
        if (drawCardTimeoutCoroutine != null)
            StopCoroutine(drawCardTimeoutCoroutine);
        drawCardTimeoutCoroutine = StartCoroutine(DrawCardTimeoutCoroutine());

        // ✅ 关键修复7：请求主机抽卡
        CardManager.Instance.RequestDrawCard(luckyMode);
    }

    IEnumerator ShowCardResult(CardData card, string costText, bool executeEffect = true)
    {
        if (!photonView.IsMine) yield break;
        if (cardDrawPanel == null) yield break;
        // ========== 霍乱翻卡同款动画：完整的翻卡流程 ==========
        actionButton.gameObject.SetActive(false);
        cardDrawPanel.SetActive(true);
        // 阶段1：问号显示 - 神秘翻卡效果
        cardNameText.text = "???";
        cardDescText.text = "翻卡中...";
        cardImage.color = Color.gray;
        yield return new WaitForSeconds(cardFlipDuration * 0.5f);
        // 阶段2：揭示卡片内容
        cardNameText.text = card.cardName;
        cardDescText.text = card.description;
        // 根据卡片类型设置颜色
        Color cardColor = Color.white;
        switch (card.cardType)
        {
            case CardType.Normal: cardColor = new Color(1f, 0.8f, 0.2f); break;  // 金色 - 普通卡
            case CardType.Special: cardColor = new Color(0.2f, 0.6f, 1f); break; // 蓝色 - 特殊卡
            case CardType.Item: cardColor = new Color(0.8f, 0.2f, 1f); break;    // 紫色 - 道具卡
        }
        cardImage.color = cardColor;
        yield return new WaitForSeconds(cardFlipDuration * 0.5f);
        // 阶段3：执行卡片效果
        string effectResult = "";
        if (executeEffect)
        {
            effectResult = CardEffectHandler.ExecuteCardEffect(playerData, card);
        }
        else
        {
            effectResult = $"获得道具：{card.description}\n已存入背包，可在你的回合使用！";
            string cardJson = JsonUtility.ToJson(card);
            playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, cardJson);
        }
        // 更新描述文本，显示代价和效果
        tileDescText.text = $"付出代价：{costText}\n\n抽到【{card.cardName}】！\n{effectResult}";
        // 特殊处理：前进效果需要自动执行移动
        if (card.effectType == CardEffectType.MoveForward)
        {
            yield return new WaitForSeconds(0.5f);
            tileDescText.text += $"\n即将前进{card.value}格...";
            yield return new WaitForSeconds(0.5f);
            eventUI.SetActive(false);
            cardDrawPanel.SetActive(false);
            StartCoroutine(MoveStepByStep(card.value));
            yield break;
        }
        // ========== 霍乱翻卡同款：确认按钮显示在翻卡面板 ==========
        if (confirmButton != null)
        {
            // 把按钮移到翻卡面板下，确保可见
            confirmButton.transform.SetParent(cardDrawPanel.transform, false);
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
            // 绑定点击事件
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() => {
                // 关闭翻卡面板
                cardDrawPanel.SetActive(false);
                // 把按钮移回原来的eventUI面板
                confirmButton.transform.SetParent(eventUI.transform, false);
                // 结束回合
                isProcessingMovement = false;
                NetworkManager.Instance.NotifyTurnEnd();
            });
        }
        RefreshPlayerInfo();
    }
    IEnumerator DrawDestinyCard()
    {
        confirmButton.gameObject.SetActive(false);
        if (destinyDrawPanel != null)
        {
            destinyDrawPanel.SetActive(true);
            destinyCardImage.color = Color.gray;
            destinyCardNameText.text = "???";
            destinyCardDescText.text = "命运抉择中...";
        }
        yield return new WaitForSeconds(destinyFlipDuration * 0.5f);
        goToHeavenResult = Random.value < 0.5f;
        if (goToHeavenResult)
        {
            destinyCardImage.color = new Color(0.8f, 0.9f, 1f);
            destinyCardNameText.text = "天堂之路";
            destinyCardDescText.text = "你被选中的灵魂将升入天堂！\n步数+1，每回合获得100元";
        }
        else
        {
            destinyCardImage.color = new Color(0.6f, 0.1f, 0.1f);
            destinyCardDescText.text = "你的灵魂将堕入地狱！\n步数-1，每回合扣除100元";
        }
        yield return new WaitForSeconds(destinyFlipDuration * 0.5f);
        tileDescText.text = goToHeavenResult ?
            "命运选择了你！\n点击确认进入天堂..." :
            "命运审判了你！\n点击确认进入地狱...";
        destinyResultReady = true;
        isDrawingDestiny = false;
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认进入";
    }

    void EnterHeaven()
    {
        isInHeaven = true;
        isInHell = false;
        if (!playerData.buffs.Contains(BuffType.LifeDeathHeaven))
            playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.LifeDeathHeaven);
        SwitchToMap(MapType.Heaven, heavenNormalWaypoints);
    }

    void EnterHell()
    {
        isInHell = true;
        isInHeaven = false;
        if (!playerData.buffs.Contains(BuffType.LifeDeathHell))
            playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.LifeDeathHell);
        // 进入地狱时，默认使用正常分支的路径点（恶魔盛宴→黑洞）
        SwitchToMap(MapType.Hell, hellNormalWaypoints);
    }

    void SwitchToMap(MapType newMapType, Transform[] newWaypoints)
    {
        MapManager.Instance.SwitchMap(newMapType, currentPoint);
        waypoints = newWaypoints;
        currentPoint = 0;
        if (waypoints != null && waypoints.Length > 0)
        {
            transform.position = waypoints[0].position;
            playerData.currentGridIndex = 0;
            photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, 0);
        }
        string mapName = newMapType == MapType.Heaven ? "天堂" : "地狱";
        tileDescText.text = $"已进入{mapName}！";
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "开始探索";
        SwitchMapCamera(newMapType);
        RefreshPlayerInfo();
        isSwitchingToTop = true;
        isSwitchingToBack = false;
    }

    IEnumerator TeleportToNormalMap(int targetGridIndex, string fromMap)
    {
        yield return new WaitForSeconds(1f);
        playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LifeDeathHeaven);
        playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LifeDeathHell);
        isInHeaven = false;
        isInHell = false;
        MapManager.Instance.SwitchMap(MapType.Normal, currentPoint);
        waypoints = normalWaypoints;
        currentPoint = targetGridIndex;
        if (waypoints != null && waypoints.Length > targetGridIndex)
        {
            transform.position = waypoints[targetGridIndex].position;
            playerData.currentGridIndex = targetGridIndex;
            photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, targetGridIndex);
        }
        if (fromMap == "天堂")
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 5000);
            playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 2);
            Debug.Log("[天堂终点] 奖励：5000元 + 2生命");
        }
        SwitchMapCamera(MapType.Normal);
        ExecuteGridEffect(targetGridIndex);
        RefreshPlayerInfo();
        Debug.Log($"[传送] 从{fromMap}传送到普通地图格子{targetGridIndex}");
    }

    //void SwitchMapCamera(MapType mapType)
    //{
    //    switch (mapType)
    //    {
    //        case MapType.Heaven:
    //            RenderSettings.fogColor = new Color(0.8f, 0.9f, 1f);
    //            RenderSettings.fogDensity = 0.01f;
    //            break;
    //        case MapType.Hell:
    //            RenderSettings.fogColor = new Color(0.3f, 0.1f, 0.1f);
    //            RenderSettings.fogDensity = 0.03f;
    //            break;
    //        case MapType.Normal:
    //            RenderSettings.fogColor = Color.gray;
    //            RenderSettings.fogDensity = 0.02f;
    //            break;
    //    }
    //}


    void SwitchMapCamera(MapType mapType)
    {
        switch (mapType)
        {
            case MapType.Heaven:
                // 天堂地图，平滑过渡到蓝天+浅雾
                StartCoroutine(TransitionToMapEnvironment(
                    heavenSkybox,
                    new Color(0.8f, 0.9f, 1f),
                    0.01f,
                    1.5f
                ));
                break;
            case MapType.Hell:
                // 地狱地图，平滑过渡到红雾+深雾
                StartCoroutine(TransitionToMapEnvironment(
                    hellSkybox,
                    new Color(0.6f, 0.1f, 0.1f),
                    0.03f,
                    1.5f
                ));
                break;
            case MapType.Normal:
                // 普通地图，平滑过渡回默认的雾和天空
                StartCoroutine(TransitionToMapEnvironment(
                    normalSkybox,
                    Color.gray,
                    0.02f,
                    1.5f
                ));
                break;
        }
    }

    void OnYunQiOptionMoney()
    {
        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1500);
        tileDescText.text = "获得1500元！";
        SwitchToConfirmModeYunQi();
    }

    void OnYunQiOptionHp()
    {
        playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
        tileDescText.text = "获得1条生命！";
        SwitchToConfirmModeYunQi();
    }

    void SwitchToConfirmModeYunQi()
    {
        ClearYunQiButtons();
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";
        playerData.CheckMoney();
        playerData.CheckHp();
        RefreshPlayerInfo();
    }

    ///// <summary>
    ///// 【关键修复】确认按钮点击 - 统一处理回合结束
    ///// </summary>
    //void OnConfirmClick()
    //{
    //    Debug.Log($"[OnConfirmClick] 点击确认按钮，currentGridState={currentGridState}");

    //    if (!photonView.IsMine) return;

    //    // 处理听天由命事件
    //    if (currentGridState == GridState.ChoiceEvent && !isDrawingDestiny && !destinyResultReady)
    //    {
    //        isDrawingDestiny = true;
    //        StartCoroutine(DrawDestinyCard());
    //        return;
    //    }

    //    if (currentGridState == GridState.ChoiceEvent && destinyResultReady)
    //    {
    //        destinyDrawPanel.SetActive(false);
    //        eventUI.SetActive(false);
    //        if (goToHeavenResult)
    //            EnterHeaven();
    //        else
    //            EnterHell();
    //        return; // 地图切换后会自动处理回合
    //    }

    //    // 清理状态
    //    isCardEvent = false;
    //    hasDrawnCard = false;
    //    pendingCard = null;
    //    isDrawingDestiny = false;
    //    destinyResultReady = false;

    //    if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
    //    if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
    //    ClearOrphanageButtons();
    //    ClearCardEventButtons();
    //    ClearYunQiButtons();
    //    eventUI.SetActive(false);

    //    // 切换到俯视相机
    //    isSwitchingToTop = true;
    //    isSwitchingToBack = false;

    //    playerData.CheckMoney();
    //    playerData.CheckHp();
    //    RefreshPlayerInfo();

    //    // 【关键】只有在需要确认的情况下才结束回合
    //    if (needConfirmToEndTurn && !isTurnEnded)
    //    {
    //        isTurnEnded = true;
    //        Debug.Log("[OnConfirmClick] 结束当前回合");
    //        NetworkManager.Instance.NotifyTurnEnd();
    //    }
    //}

    /// <summary>
    /// 操作按钮点击
    /// </summary>
    void OnActionClick()
    {
        Debug.Log("[OnActionClick] 点击操作按钮");

        if (isCardEvent && !hasDrawnCard) return;
        if (currentGrid == null) return;

        switch (currentGridState)
        {
            case GridState.Buy:
                // 新增：先判断是否已经拥有该地产，防止重复购买
                if (playerData.ownedPropertyIds.Contains(currentGrid.id))
                {
                    tileDescText.text = "你已经拥有这个地产了！";
                    actionButton.gameObject.SetActive(false);
                    break;
                }

                // ✅ 修复：使用 CheckHpExchange 支持生命值兑换
                CheckHpExchange(currentGrid.buyPrice, () => {
                    // 金钱足够或兑换成功，执行购买
                    int newMoney = playerData.money - currentGrid.buyPrice;
                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, newMoney);
                    playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, currentGrid.id);
                    // 购买成功后更新状态和UI
                    tileDescText.text = $"购买成功！剩余：{newMoney}\n获得收益：+{currentGrid.reward}\n可回收：{currentGrid.sellPrice}";
                    currentGridState = GridState.Recycle;
                    actionButton.GetComponentInChildren<Text>().text = "回收";
                    actionButton.gameObject.SetActive(true);
                }, () => {
                    // 兑换失败或玩家取消
                    tileDescText.text = "金钱不足，且无法通过兑换生命值完成支付！";
                });
                break;

            case GridState.Recycle:
                int newMoneyRecycle = playerData.money + currentGrid.sellPrice;
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, newMoneyRecycle);
                playerData.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, currentGrid.id);
                tileDescText.text = $"回收成功！获得：{currentGrid.sellPrice}";
                actionButton.gameObject.SetActive(false);
                break;
        }

        playerData.CheckMoney();
        playerData.CheckHp();
        RefreshPlayerInfo();
    }

    // 选择捐1000的点击事件
    void OnOrphanageOption1()
    {
        if (playerData.money >= 1000)
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1000);
            tileDescText.text = "额外捐赠1000元完成！";
        }
        else
        {
            tileDescText.text = "金钱不足，无法额外捐赠！";
        }
        SwitchToConfirmModeOrphanage();
    }

    // 选择捐1500换命的点击事件
    void OnOrphanageOption2()
    {
        if (playerData.money >= 1500)
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1500);
            playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
            tileDescText.text = "捐赠1500元，成功兑换1条生命！";
        }
        else
        {
            tileDescText.text = "金钱不足，无法选择此项！";
        }
        SwitchToConfirmModeOrphanage();
    }


    // 点击完按钮后，切换到确认模式
    void SwitchToConfirmModeOrphanage()
    {
        ClearOrphanageButtons();
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";
        playerData.CheckMoney();
        playerData.CheckHp();
        RefreshPlayerInfo();
    }


    /// <summary>
    /// 检查并处理生命值兑换金钱的逻辑
    /// </summary>
    /// <param name="requiredAmount">需要支付的金额</param>
    /// <param name="onSuccess">兑换成功（或金钱足够）后的回调</param>
    /// <param name="onFail">兑换失败（或玩家取消）后的回调</param>
    public void CheckHpExchange(int requiredAmount, System.Action onSuccess, System.Action onFail)
    {
        if (!photonView.IsMine) return;

        // 1. 如果金钱足够，直接执行成功回调
        if (playerData.money >= requiredAmount)
        {
            onSuccess?.Invoke();
            return;
        }

        // 2. 计算需要兑换的金额
        int shortage = requiredAmount - playerData.money;
        int hpNeeded = Mathf.CeilToInt(shortage / 1500f);

        // 3. 检查生命值是否足够（必须至少剩1点）
        if (playerData.hp <= hpNeeded)
        {
            Debug.LogWarning($"生命值不足以兑换！需要{hpNeeded}点，当前只有{playerData.hp}点");
            // 生命值不足以兑换，执行失败回调
            onFail?.Invoke();
            return;
        }

        // 4. 显示兑换确认弹窗
        ShowHpExchangePanel(requiredAmount, hpNeeded, onSuccess, onFail);
    }

    /// <summary>
    /// 显示生命值兑换确认面板（优化版）
    /// </summary>
    private void ShowHpExchangePanel(int requiredAmount, int hpNeeded, System.Action onSuccess, System.Action onFail)
    {
        if (hpExchangePanel == null) return;

        int totalMoneyAfter = playerData.money + (hpNeeded * 1500);
        hpExchangeText.text =
            $"⚠️ 金钱不足！\n\n" +
            $"📋 支付详情：\n" +
            $"   • 需要支付：{requiredAmount}元\n" +
            $"   • 当前金钱：{playerData.money}元\n" +
            $"   • 资金缺口：{requiredAmount - playerData.money}元\n\n" +
            $"💡 兑换方案：\n" +
            $"   • 兑换规则：1点生命值 = 1500元\n" +
            $"   • 需要消耗：{hpNeeded}点生命值\n" +
            $"   • 兑换获得：{hpNeeded * 1500}元\n\n" +
            $"📊 兑换后状态：\n" +
            $"   • 剩余生命值：{playerData.hp - hpNeeded}点\n" +
            $"   • 剩余金钱：{totalMoneyAfter - requiredAmount}元\n\n" +
            $"是否确认兑换？";

        hpExchangeConfirmBtn.onClick.RemoveAllListeners();
        hpExchangeCancelBtn.onClick.RemoveAllListeners();

        hpExchangeConfirmBtn.onClick.AddListener(() => {
            for (int i = 0; i < hpNeeded; i++)
            {
                playerData.photonView.RPC("RPC_ExchangeHpForMoney", RpcTarget.All);
            }
            hpExchangePanel.SetActive(false);
            onSuccess?.Invoke();
        });

        hpExchangeCancelBtn.onClick.AddListener(() => {
            hpExchangePanel.SetActive(false);
            onFail?.Invoke();
        });

        hpExchangePanel.SetActive(true);
    }

    public void RefreshPlayerInfo()
    {
        if (text_Name != null && playerData != null)
            text_Name.text = $"玩家：{playerData.playerName}";

        //if (moneyScroll != null)
        //{
        //    moneyScroll.UpdateGold(playerData.money);
        //}
        //else if (text_Money != null)
        //{
        //    text_Money.text = $"金钱: {playerData.money}";
        //}

        //if (hpScroll != null)
        //{
        //    hpScroll.UpdateGold(playerData.hp);
        //}
        //else if (text_HP != null)
        //{
        //    text_HP.text = $"生命: {playerData.hp}";
        //}

        if (moneyScroll != null)
        {
            moneyScroll.UpdateGold(playerData.money, "金钱：");
        }
        else if (text_Money != null)
        {
            text_Money.text = $"金钱：{playerData.money}";
        }

        if (hpScroll != null)
        {
            hpScroll.UpdateGold(playerData.hp, "生命：");
        }
        else if (text_HP != null)
        {
            text_HP.text = $"生命：{playerData.hp}";
        }
        //if (text_HP != null && playerData != null)
        //    text_HP.text = $"生命：{playerData.hp}";
        //if (text_Money != null && playerData != null)
        //    text_Money.text = $"金钱：{playerData.money}";
        //if (text_Property != null && playerData != null)
        //    text_Property.text = $"地产：{playerData.ownedPropertyIds.Count}";

        if (text_Property != null && playerData != null)
        {
            StringBuilder propertyStr = new StringBuilder();
            propertyStr.AppendLine($"【我的地产（共{playerData.ownedPropertyIds.Count}个）】");
            if (playerData.ownedPropertyIds.Count == 0)
            {
                propertyStr.AppendLine("  暂无地产");
            }
            else
            {
                foreach (int propertyId in playerData.ownedPropertyIds)
                {
                    if (MapManager.Instance != null && MapManager.Instance.gridList != null)
                    {
                        // ✅ 所有地产都在普通地图，强制从普通地图获取数据
                        GridData grid = MapManager.Instance.GetGridData(MapType.Normal, propertyId);
                        if (grid != null)
                        {
                            propertyStr.AppendLine($"  • {grid.gridName}");
                            //propertyStr.AppendLine($"    收益：{grid.reward} | 利息：{grid.interest}");
                        }
                        else
                        {
                            propertyStr.AppendLine($"  • 未知地产（ID:{propertyId}）");
                        }
                    }
                }
            }
            text_Property.text = propertyStr.ToString();
            // 修复：确保文本完整显示
            text_Property.verticalOverflow = VerticalWrapMode.Overflow;
            text_Property.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    IEnumerator HuoLuanDrawCardSequence()
    {
        // ================== 顶级翻卡Buff检查（新加的） ==================
        if (playerData.hasNoDamageFlipCard)
        {
            // 一次性生效，使用后自动清空Buff
            playerData.photonView.RPC("RPC_SetNoDamageFlipCard", RpcTarget.All, false);
            Debug.Log("[顶级翻卡] 无伤生效，本次霍乱翻卡无视所有负面效果！");
            // 关闭面板，直接结束回合
            EndTurnCleanup();
            yield break; // 终止协程，跳过后面所有的抽负面卡逻辑
        }

        // 抽负面卡
        CardData negativeCard = CardManager.Instance.DrawNegativeCard();
        if (negativeCard != null)
        {
            // 调用翻卡动画，播放翻卡效果
            yield return StartCoroutine(ShowCardResult(negativeCard, "强制抽取负面卡片", true));
        }

        // ✅ 修复：正确绑定确认按钮点击事件
        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() => {
            EndTurnCleanup();
        });
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";

        // ✅ 修复：自动结束回合也调用统一的清理方法
        StartCoroutine(AutoEndTurnAfterDelay(3f));
    }

    // 【修复】添加停止事件处理
    void HandleStopEvent(out string title, out string desc)
    {
        playerData.photonView.RPC("RPC_SetStopTurns", RpcTarget.All, 1);
        title = "禁足卡";
        desc = "你被禁足，下一回合无法行动！";
    }

    void HandleNormalCardEvent(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        isCardEvent = true;
        hasDrawnCard = false;
        currentGridState = GridState.CardEvent;

        // 只需要调用抽卡请求，剩下的主机会帮你处理
        CardManager.Instance.RequestDrawCard();

        // 删掉下面所有用randomCard的代码！
        title = "卡牌事件";
        desc = "正在抽卡...";
    }

    // 【修复】恶魔盛宴处理，符合你的需求：经过走正常，停住走违规
    void HandleDemonFeast(out string title, out string desc)
    {
        // 因为MoveStepByStep只会在最终停下的格子执行ExecuteGridEffect
        // 所以能走到这里，说明玩家**已经停在恶魔的盛宴格子上了**
        // （如果只是经过，不会触发这个方法）

        // 停在这个格子，切换到违规分支
        waypoints = hellViolationWaypoints;
        // 同步切换地图数据，这样格子数据才能和路径点匹配
        MapManager.Instance.SwitchMap(MapType.HellViolation, currentPoint);

        // 移动到违规分支的下一个格子
        currentPoint = 1;
        if (waypoints != null && waypoints.Length > currentPoint)
        {
            transform.position = waypoints[currentPoint].position;
            playerData.currentGridIndex = currentPoint;
            photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, currentPoint);
        }

        title = "恶魔的盛宴";
        desc = "你停在了恶魔的盛宴，进入了违规道路！";
    }

    ///// <summary>
    ///// 【修复】由 Dice.cs 调用，开始根据骰子点数移动
    ///// </summary>
    //public void StartMoveByDicePoint(int point)
    //{
    //    if (!photonView.IsMine)
    //    {
    //        Debug.LogWarning($"[StartMoveByDicePoint] 不是本地玩家，忽略骰子点数: {point}");
    //        return;
    //    }

    //    Debug.Log($"[StartMoveByDicePoint] 收到骰子点数: {point}");

    //    // 检查是否当前回合
    //    if (!playerData.IsRoll)
    //    {
    //        Debug.LogWarning($"[StartMoveByDicePoint] 不是当前回合，无法移动");
    //        return;
    //    }

    //    // 调用现有的移动方法
    //    MoveByDice(point);
    //}


    // 在 PlayerMovement.cs 中添加/修改以下方法

    /// <summary>
    /// 由Dice调用的移动方法
    /// </summary>
    public void StartMoveByDicePoint(int point)
    {
        // ✅ 检查是否是额外投掷骰子，如果是则消耗并重置
        if (playerData.canRollExtraDice)
        {
            Debug.Log($"[额外投掷] 玩家 {playerData.playerName} 使用了额外投掷骰子机会");
            // 立即重置标志，防止重复使用
            playerData.photonView.RPC("RPC_SetCanRollExtraDice", RpcTarget.All, false);
        }

        if (!photonView.IsMine)
        {
            Debug.LogWarning($"[StartMoveByDicePoint] 不是本地玩家，忽略");
            return;
        }

        Debug.Log($"[StartMoveByDicePoint] 玩家 {playerData.playerName} 收到骰子点数: {point}");

        // 检查是否当前回合
        if (!playerData.IsRoll)
        {
            Debug.LogError($"[StartMoveByDicePoint] 玩家 {playerData.playerName} 不是当前回合，不能移动！");
            return;
        }

        // 检查是否已经在移动
        if (isMoving || isProcessingMovement)
        {
            Debug.LogWarning($"[StartMoveByDicePoint] 玩家 {playerData.playerName} 正在移动中，忽略");
            return;
        }

        // 检查路径点是否初始化
        if (waypoints == null || waypoints.Length == 0)
        {
            Debug.LogError($"[StartMoveByDicePoint] 玩家 {playerData.playerName} 的路径点未初始化！");

            // 尝试重新初始化
            StartCoroutine(DelayedMove(point, 0.5f));
            return;
        }

        // 开始移动
        Debug.Log($"[StartMoveByDicePoint] 玩家 {playerData.playerName} 开始移动 {point} 步");
        MoveByDice(point);
    }

    /// <summary>
    /// 延迟移动，确保路径点初始化
    /// </summary>
    IEnumerator DelayedMove(int steps, float delay)
    {
        yield return new WaitForSeconds(delay);

        // 重新尝试移动
        if (waypoints != null && waypoints.Length > 0)
        {
            MoveByDice(steps);
        }
        else
        {
            Debug.LogError($"[DelayedMove] 玩家 {playerData.playerName} 路径点仍然未初始化！");
        }
    }

    /// <summary>
    /// 【修复】初始化玩家位置
    /// </summary>
    /// <summary>
    /// 【修复】初始化玩家位置 - 确保所有玩家位置正确
    /// </summary>
    IEnumerator InitPlayerAtFirstGrid()
    {
        yield return null;
        yield return null;

        GameObject wpContainer = GameObject.Find("Waypoints");
        if (wpContainer == null)
        {
            Debug.LogError("[Init] 场景中没有Waypoints物体！");
            yield break;
        }

        Transform[] allChildren = wpContainer.GetComponentsInChildren<Transform>();
        List<Transform> validWaypoints = new List<Transform>();
        foreach (Transform t in allChildren)
        {
            if (t != wpContainer.transform)
                validWaypoints.Add(t);
        }

        waypoints = validWaypoints.ToArray();
        if (waypoints.Length == 0)
        {
            Debug.LogError("[Init] Waypoints下没有子物体！");
            yield break;
        }

        Debug.Log($"[Init] 玩家 {playerData?.playerName} 找到 {waypoints.Length} 个路径点");
        transform.SetParent(wpContainer.transform, true);

        // 获取玩家在玩家列表中的顺序
        int playerOrder = 0;
        Player[] players = PhotonNetwork.PlayerList;
        System.Array.Sort(players, (a, b) => a.ActorNumber.CompareTo(b.ActorNumber));

        for (int i = 0; i < players.Length; i++)
        {
            if (players[i].ActorNumber == photonView.Owner.ActorNumber)
            {
                playerOrder = i;
                break;
            }
        }

        // 设置起始位置（第一个路径点）
        int startGridIndex = 0;

        if (waypoints.Length > startGridIndex)
        {
            Vector3 basePosition = waypoints[startGridIndex].position;

            // 为每个玩家计算不同的起始位置，避免重叠
            float spacing = 2.0f;
            Vector3 offset = new Vector3(
                playerOrder * spacing,
                0,
                0  // 只在X轴偏移
            );

            Vector3 finalPosition = basePosition + offset;

            // 设置玩家位置
            transform.position = finalPosition;
            currentPoint = startGridIndex;

            if (playerData == null)
                playerData = GetComponent<PlayerData>();

            playerData.currentGridIndex = startGridIndex;

            // 同步位置给其他玩家
            if (photonView.IsMine)
            {
                Debug.Log($"[Init] 本地玩家 {playerData.playerName} 初始化在位置: {finalPosition}");
                photonView.RPC("RPC_SyncPosition", RpcTarget.OthersBuffered, finalPosition, startGridIndex);
            }
            else
            {
                Debug.Log($"[Init] 远程玩家 {playerData?.playerName} 设置在位置: {finalPosition}");
            }
        }

        // 非本地玩家也需要初始化，但禁用他们的UI
        if (!photonView.IsMine)
        {
            if (mainCamera != null)
            {
                mainCamera.enabled = false;
                mainCamera.gameObject.SetActive(false);
            }
            if (eventUI != null)
                eventUI.SetActive(false);

            Debug.Log($"[Init] 远程玩家 {playerData?.playerName} 初始化完成");
            yield break;
        }

        // 本地玩家初始化UI
        if (mainCamera == null)
        {
            Debug.LogError("[Init] mainCamera 未赋值！");
            mainCamera = Camera.main;
        }

        if (eventUI == null)
            Debug.LogError("[Init] eventUI 未赋值！");
        else
            eventUI.SetActive(false);

        if (confirmButton == null)
            Debug.LogError("[Init] confirmButton 未赋值！");
        if (actionButton == null)
            Debug.LogError("[Init] actionButton 未赋值！");

        if (playerData == null) playerData = GetComponent<PlayerData>();

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(OnConfirmClick);
        }

        if (actionButton != null)
        {
            actionButton.onClick.RemoveAllListeners();
            actionButton.onClick.AddListener(OnActionClick);
        }

        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);

        RefreshPlayerInfo();
        Debug.Log($"[Init] 本地玩家 {playerData?.playerName} 初始化完成");
    }

    /// <summary>
    /// 确认按钮点击
    /// </summary>
    void OnConfirmClick()
    {
        Debug.Log("[OnConfirmClick] 点击确认按钮");

        if (!photonView.IsMine) return;

        if (currentGridState == GridState.PropertyChoice)
        {
            Debug.LogWarning("[OnConfirmClick] 地产选择状态下不应点击确认按钮");
            return;
        }

        // 处理听天由命事件
        if (currentGridState == GridState.ChoiceEvent && !isDrawingDestiny && !destinyResultReady)
        {
            isDrawingDestiny = true;
            StartCoroutine(DrawDestinyCard());
            return;
        }
        if (currentGridState == GridState.ChoiceEvent && destinyResultReady)
        {
            destinyDrawPanel.SetActive(false);
            eventUI.SetActive(false);
            if (goToHeavenResult)
                EnterHeaven();
            else
                EnterHell();
            return; // 地图切换后会自动处理回合
        }
        // 清理状态
        isCardEvent = false;
        hasDrawnCard = false;
        pendingCard = null;
        isDrawingDestiny = false;
        destinyResultReady = false;

        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
        ClearOrphanageButtons();
        ClearCardEventButtons();
        ClearYunQiButtons();

        if (eventUI != null) eventUI.SetActive(false);

        // 切换到俯视相机
        isSwitchingToTop = true;
        isSwitchingToBack = false;

        playerData.CheckMoney();
        playerData.CheckHp();
        RefreshPlayerInfo();

        // 结束当前回合
        if (needConfirmToEndTurn && !isTurnEnded)
        {
            isTurnEnded = true;
            Debug.Log("[OnConfirmClick] 结束当前回合，通知NetworkManager");

            // 重置移动标志
            ResetMoveFlag();

            // 设置玩家不能掷骰子
            playerData.IsRoll = false;

            // 通知NetworkManager切换回合
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.NotifyTurnEnd();
            }
            else
            {
                Debug.LogError("[OnConfirmClick] NetworkManager.Instance 为 null！");
            }
        }
    }

    /// <summary>
    /// 清理动态生成的按钮，防止残留
    /// </summary>
    private void ClearDynamicButtons()
    {
        // 清空所有按钮容器
        foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
        foreach (Transform child in cardEventButtonContainer) Destroy(child.gameObject);
        foreach (Transform child in yunQiButtonContainer) Destroy(child.gameObject);
    }

    /// <summary>
    /// 显示玩家选择UI，让你选坑哪个兄弟
    /// </summary>
    private void ShowGoodBrotherPlayerSelect()
    {
        eventUI.SetActive(true);
        tileTitleText.text = "选择你的好兄弟";
        tileDescText.text = "选一个兄弟帮你付钱：";
        ClearDynamicButtons();

        // 遍历所有玩家，排除自己
        PlayerData[] allPlayers = PlayerData.GetAllPlayers();
        foreach (PlayerData otherPlayer in allPlayers)
        {
            if (otherPlayer == playerData) continue; // 不能坑自己

            // 动态生成玩家按钮
            GameObject playerBtn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            Text btnText = playerBtn.GetComponentInChildren<Text>();
            btnText.text = $"{otherPlayer.playerName} (他付350)";
            Button btn = playerBtn.GetComponent<Button>();

            // 点击后扣钱
            PlayerData target = otherPlayer; // 解决闭包陷阱
            btn.onClick.AddListener(() =>
            {

                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1200);

                target.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, target.money - 350);

                // 清理UI，结束事件
                ClearDynamicButtons();
                eventUI.SetActive(false);
                isProcessingMovement = false;
                NetworkManager.Instance.NotifyTurnEnd();
            });
        }
    }

    /// <summary>
    /// 传送玩家到指定位置（黑卡用）
    /// </summary>
    [PunRPC]
    public void RPC_TeleportToPosition(float x, float y, float z)
    {
        Vector3 targetPos = new Vector3(x, y, z);
        // 更新位置
        transform.position = targetPos;

        // 同步格子索引，保证下次移动正确
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (Vector3.Distance(waypoints[i].position, targetPos) < 0.1f)
            {
                currentPoint = i;
                playerData.currentGridIndex = i;
                break;
            }
        }
    }

    /// <summary>
    /// 阎王帖的玩家选择UI：列出所有在天堂的玩家
    /// </summary>
    public void ShowYanWangPlayerSelect(PlayerData self)
    {
        eventUI.SetActive(true);
        tileTitleText.text = "选择要抓的天堂玩家";
        tileDescText.text = "选一个在天堂的兄弟，把他抓回起点：";
        ClearDynamicButtons();

        // 遍历所有玩家，只列出在天堂的
        PlayerData[] allPlayers = PlayerData.GetAllPlayers();
        foreach (PlayerData target in allPlayers)
        {
            var targetMovement = target.GetComponent<PlayerMovement>();
            if (targetMovement == null) continue;
            // 只显示在天堂的玩家
            if (!targetMovement.isInHeaven) continue;

            // 动态生成玩家按钮
            GameObject playerBtn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            Text btnText = playerBtn.GetComponentInChildren<Text>();
            btnText.text = $"{target.playerName} (抓他回起点)";
            Button btn = playerBtn.GetComponent<Button>();

            // 点击后执行传送
            PlayerData t = target;
            PlayerMovement tMove = targetMovement;
            btn.onClick.AddListener(() =>
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    // 主机处理传送，同步所有客户端
                    // 1. 普通地图的起点位置
                    Vector3 startPos = normalWaypoints[0].position;
                    // 2. 把目标玩家传送到起点
                    tMove.photonView.RPC("RPC_YanWangTeleport", RpcTarget.All, startPos.x, startPos.y, startPos.z);
                }

                // 清理UI
                ClearDynamicButtons();
                eventUI.SetActive(false);
            });
        }
    }

    /// <summary>
    /// 阎王帖的传送：把玩家从天堂拉回普通起点
    /// </summary>
    [PunRPC]
    public void RPC_YanWangTeleport(float x, float y, float z)
    {
        // 1. 重置地图状态，回到普通地图
        isInHeaven = false;
        isInHell = false;
        // 2. 切换回普通地图的路径点
        waypoints = normalWaypoints;
        // 3. 重置格子索引，起点是0
        currentPoint = 0;
        playerData.currentGridIndex = 0;
        // 4. 更新位置
        transform.position = new Vector3(x, y, z);
    }

    /// <summary>
    /// 处理拆房子事件：根据骰子点数回收HOME房子
    /// </summary>
    [PunRPC]
    private void RPC_ProcessRecycleHome(int dicePoint)
    {
        // 等待1秒，模拟骰子动画的等待时间
        StartCoroutine(WaitThenRecycle(dicePoint));
    }

    /// <summary>
    /// 等待后执行回收
    /// </summary>
    IEnumerator WaitThenRecycle(int dicePoint)
    {
        // 先显示"正在摇骰子..."
        tileDescText.text = $"正在摇骰子...";
        yield return new WaitForSeconds(1f);

        // 1. 根据点数找到对应的HOME格子
        if (homeGridMap.TryGetValue(dicePoint, out int targetGridId))
        {
            // 2. 获取格子数据（适配你的GetGridData的两个参数）
            GridData targetGrid = MapManager.Instance.GetGridData(MapType.Normal, targetGridId);

            if (targetGrid != null)
            {
                // 3. 找这个格子的所有者（遍历所有玩家，看谁拥有这个格子）
                PlayerData originalOwner = null;
                foreach (PlayerData player in PlayerData.GetAllPlayers())
                {
                    if (player.ownedPropertyIds.Contains(targetGridId))
                    {
                        originalOwner = player;
                        break;
                    }
                }

                if (originalOwner != null)
                {
                    // 4. 找到了所有者，执行回收！
                    if (PhotonNetwork.IsMasterClient)
                    {
                        // 调用你已有的RPC方法，从原房主的地产列表里移除这个格子
                        originalOwner.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, targetGridId);
                    }

                    // 5. 显示结果
                    tileDescText.text = $"骰子摇到了{dicePoint}！回收了HOME{dicePoint}的房子！";
                }
                else
                {
                    // 这个HOME没人占领，没东西可回收
                    tileDescText.text = $"骰子摇到了{dicePoint}！HOME{dicePoint}本来就没人占领~";
                }
            }
            else
            {
                tileDescText.text = $"找不到HOME{dicePoint}的格子...";
            }
        }
        else
        {
            tileDescText.text = $"骰子摇到了{dicePoint}，没有对应的HOME格子...";
        }

        // 6. 显示确认按钮，点完结束回合
        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() => {
            // ✅ 修复：调用统一的回合结束清理方法
            EndTurnCleanup();
        });
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";
    }

    [PunRPC]
    public void RPC_ProcessRandomHome(int dicePoint, PhotonMessageInfo info)
    {
        // 根据骰子点数找到对应的HOME格子
        if (!homeGridMap.TryGetValue(dicePoint, out int gridId))
        {
            Debug.LogError($"[随机房产证] 无效的骰子点数：{dicePoint}");
            return;
        }

        // 自己遍历找格子，不用GetGridById
        GridData targetGrid = null;
        foreach (var grid in MapManager.Instance.gridList)
        {
            if (grid.id == gridId)
            {
                targetGrid = grid;
                break;
            }
        }

        if (targetGrid == null)
        {
            Debug.LogError($"[随机房产证] 找不到HOME格子：{gridId}");
            return;
        }

        // 查找当前格子的所有者
        PlayerData oldOwner = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.ownedPropertyIds.Contains(gridId))
            {
                oldOwner = p;
                break;
            }
        }

        if (oldOwner != null)
        {
            // 房子已经被占领：抢占+退一半钱给原所有者
            int halfPrice = targetGrid.buyPrice / 2;

            // 移除原所有者的地产
            oldOwner.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, gridId);
            // 给自己加地产
            playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, gridId);
            // 给原所有者退一半的占领金额
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - halfPrice);
            oldOwner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, oldOwner.money + halfPrice);

            tileDescText.text = $"你掷出了{dicePoint}点，获得了HOME{dicePoint}！原所有者{oldOwner.playerName}收到了{halfPrice}元退款。";
        }
        else
        {
            // 房子是空的，直接获得
            playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, gridId);
            tileDescText.text = $"你掷出了{dicePoint}点，获得了空的HOME{dicePoint}！";
        }

        // 确认后结束回合
        confirmButton.gameObject.SetActive(true);
        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() => {
            eventUI.SetActive(false);
            isProcessingMovement = false;
            NetworkManager.Instance.NotifyTurnEnd();
        });
    }

    // 设置天堂小屋的占领者
    // 修改后的方法，用int类型的ViewID作为参数，Photon可以正常序列化
    [PunRPC]
    public void RPC_SetHeavenHouseOwner(int ownerViewId, int remainingTurns)
    {
        // 通过ViewID找到对应的玩家数据，避免直接序列化PlayerData
        PhotonView view = PhotonView.Find(ownerViewId);
        if (view != null)
        {
            heavenHouseOwner = view.GetComponent<PlayerData>();
        }
        heavenHouseRemainingTurns = remainingTurns;
    }

    // 清空天堂小屋的占领状态
    [PunRPC]
    public void RPC_ClearHeavenHouseOwner()
    {
        heavenHouseOwner = null;
        heavenHouseRemainingTurns = 0;
    }


    /// <summary>
    /// 检查白金免坑效果，是否抵消当前的止步/倒退负面效果
    /// </summary>
    /// <returns>true表示已抵消，false表示未抵消</returns>
    private bool CheckBaiJinMianKeng()
    {
        if (playerData.buffs.Contains(BuffType.BaiJinMianKeng))
        {
            // 有Buff，抵消效果
            playerData.baiJinMianKengRemainingTimes--;
            Debug.Log($"[白金免坑] 抵消了一次负面效果，剩余次数：{playerData.baiJinMianKengRemainingTimes}");
            if (playerData.baiJinMianKengRemainingTimes <= 0)
            {
                // 次数用完，移除Buff
                playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.BaiJinMianKeng);
                Debug.Log($"[白金免坑] 次数用完，Buff已移除");
            }
            else
            {
                // 更新剩余次数
                playerData.photonView.RPC("RPC_SetBaiJinMianKengTimes", RpcTarget.All, playerData.baiJinMianKengRemainingTimes);
            }
            return true;
        }
        return false;
    }

    // 爱我吗事件的处理
    void HandleLoveMeEvent(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        isProcessingMovement = true;
        title = "";
        desc = "";
        eventUI.SetActive(true);
        confirmButton.gameObject.SetActive(false);
        ClearOrphanageButtons();

        tileTitleText.text = "爱我吗？事件";
        tileDescText.text = "请选择一名玩家，向他发起绑定请求，他同意后，你进入特殊地图时他会跟随你！";

        // ✅ 使用PhotonNetwork.PlayerListOthers获取除自己外的玩家列表
        Player[] otherPlayers = PhotonNetwork.PlayerListOthers;
        foreach (Player photonPlayer in otherPlayers)
        {
            // 根据Photon Player找到对应的PlayerData
            PlayerData targetPlayer = null;
            foreach (var p in PlayerData.GetAllPlayers())
            {
                if (p != null && p.photonView.Owner.ActorNumber == photonPlayer.ActorNumber)
                {
                    targetPlayer = p;
                    break;
                }
            }

            if (targetPlayer == null) continue;

            GameObject btn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            Text btnText = btn.GetComponentInChildren<Text>();
            btnText.text = $"绑定 {targetPlayer.playerName}";
            Button targetBtn = btn.GetComponent<Button>();
            PlayerData capturedTarget = targetPlayer;
            targetBtn.onClick.AddListener(() => {
                SendBindRequest(capturedTarget);
            });
        }
    }

    // 给目标玩家发送绑定请求
    void SendBindRequest(PlayerData target)
    {
        // 只给目标玩家发送请求
        target.photonView.RPC("RPC_ReceiveBindRequest", target.photonView.Owner, playerData.photonView.Owner.ActorNumber);

        ClearOrphanageButtons();
        eventUI.SetActive(false);
        isProcessingMovement = false;
        // ✅ 爱我吗事件奖励：设置可以再丢一次骰子的标志
        playerData.photonView.RPC("RPC_SetCanRollExtraDice", RpcTarget.All, true);

        // ✅ 关键修改：不调用NotifyTurnEnd()，保持IsRoll = true，让玩家可以再次投掷骰子
        Debug.Log($"[爱我吗事件] 玩家 {playerData.playerName} 完成绑定，可以额外投掷一次骰子！");

        // ✅ 刷新本地UI，提示玩家可以再次掷骰子
        if (UIManager.Instance != null && photonView.IsMine)
        {
            UIManager.Instance.currentTurnText.text = "✅ 绑定成功！可以再掷一次骰子";
            UIManager.Instance.rollDiceButton.interactable = true;
        }
    }

    // 打开背包，完全适配你原来的代码
    // 打开背包，完全适配你现在的UI名字！
    public void OpenBackpack()
    {
        // 加载背包面板
        GameObject backpackPrefab = Resources.Load<GameObject>("UI/BackpackPanel");
        if (backpackPrefab == null)
        {
            Debug.LogError("【背包错误】没找到UI/BackpackPanel预制体！");
            return;
        }
        GameObject panel = Instantiate(backpackPrefab, transform.root);
        if (panel == null)
        {
            Debug.LogError("【背包错误】创建背包面板失败！");
            return;
        }

        // 用你现在的名字！ItemCard！不是Content！
        Transform content = panel.transform.Find("ItemCard");
        if (content == null)
        {
            Debug.LogError("【背包错误】背包面板里没找到ItemCard子物体！");
            Destroy(panel);
            return;
        }

        // 清空旧的卡片
        foreach (Transform child in content)
        {
            Destroy(child.gameObject);
        }

        // 遍历你原来的playerBackpack，用索引来处理
        for (int i = 0; i < playerData.playerBackpack.Count; i++)
        {
            var card = playerData.playerBackpack[i];
            if (card == null) continue;

            // 加载单个卡片的UI
            GameObject cardItemPrefab = Resources.Load<GameObject>("UI/CardItem");
            if (cardItemPrefab == null)
            {
                Debug.LogError("【背包错误】没找到UI/CardItem预制体！");
                continue;
            }
            GameObject cardItem = Instantiate(cardItemPrefab, content);
            if (cardItem == null) continue;

            // 用你CardData里真实存在的字段！cardName和description！
            Text nameText = cardItem.transform.Find("Name")?.GetComponent<Text>();
            Text descText = cardItem.transform.Find("Desc")?.GetComponent<Text>();
            if (nameText != null) nameText.text = card.cardName;
            if (descText != null) descText.text = card.description;

            // 点击卡片，使用它，把索引传过去
            Button useBtn = cardItem.GetComponent<Button>();
            if (useBtn != null)
            {
                int capturedIndex = i;
                CardData capturedCard = card;
                useBtn.onClick.AddListener(() => {
                    UseCard(capturedCard, capturedIndex);
                    Destroy(panel); // 用完关闭背包
                });
            }
        }

        // 用你现在的关闭按钮名字！CloseBtn！不是CloseButton！
        Button closeBtn = panel.transform.Find("CloseBtn")?.GetComponent<Button>();
        if (closeBtn != null)
        {
            closeBtn.onClick.AddListener(() => {
                Destroy(panel);
            });
        }
    }
    // 使用卡片，适配你原来的索引
    void UseCard(CardData card, int cardIndex)
    {
        if (card == null || playerData == null || playerData.photonView == null) return;

        // 根据卡片ID，处理不同的效果
        switch (card.id)
        {
            case 23: // 天神卡
                HandleTianShenCardUse();
                break;
            case 24: // 黑卡
                HandleBlackCardUse();
                break;
            case 25: // 阎王帖
                HandleYanWangTieUse();
                break;
            case 26: // 白金免坑
                playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BaiJinMianKeng);
                break;
            case 27: // 黑金卡
                playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.BlackGoldFreeRent);
                break;
        }

        // 调用你原来的RPC，传索引，自动删卡片、更新UI
        playerData.photonView.RPC("RPC_RemoveCardFromBackpack", RpcTarget.All, cardIndex);
    }
    // ========== 补全你缺的三个处理函数 ==========
    // 天神卡使用逻辑
    void HandleTianShenCardUse()
    {
        eventUI.SetActive(true);
        confirmButton.gameObject.SetActive(false);
        ClearOrphanageButtons();

        // 清空旧按钮
        if (orphanageButtonContainer != null && orphanageButtonPrefab != null)
        {
            foreach (Transform child in orphanageButtonContainer)
            {
                Destroy(child.gameObject);
            }

            // 第一个选项：自己跳过一次地狱
            GameObject btn1 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            btn1.GetComponentInChildren<Text>().text = "自己跳过一次地狱";
            btn1.GetComponent<Button>().onClick.AddListener(() => {
                if (playerData != null && playerData.photonView != null)
                {
                    playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHellOnce);
                }
                eventUI.SetActive(false);
                foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            });

            // 第二个选项：让某个玩家跳过一次天堂
            GameObject btn2 = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            btn2.GetComponentInChildren<Text>().text = "让玩家跳过一次天堂";
            btn2.GetComponent<Button>().onClick.AddListener(() => {
                ClearOrphanageButtons();
                tileDescText.text = "请选择要跳过天堂的玩家：";
                foreach (var target in PlayerData.GetAllPlayers())
                {
                    if (target == null || target.photonView == null) continue;
                    GameObject playerBtn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
                    playerBtn.GetComponentInChildren<Text>().text = $"给 {target.playerName}";
                    playerBtn.GetComponent<Button>().onClick.AddListener(() => {
                        target.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.SkipHeavenOnce);
                        eventUI.SetActive(false);
                        foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
                    });
                }
            });
        }
    }

    // 黑卡使用逻辑：拉玩家到你身边
    void HandleBlackCardUse()
    {
        eventUI.SetActive(true);
        confirmButton.gameObject.SetActive(false);
        ClearOrphanageButtons();
        tileDescText.text = "请选择要拉到你身边的玩家：";

        foreach (var target in PlayerData.GetAllPlayers())
        {
            if (target == null || target == playerData || target.photonView == null) continue;
            GameObject playerBtn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            playerBtn.GetComponentInChildren<Text>().text = $"拉 {target.playerName} 过来";
            playerBtn.GetComponent<Button>().onClick.AddListener(() => {
                // 把目标玩家传送到你当前的位置
                target.photonView.RPC("RPC_TeleportTo", RpcTarget.All, playerData.transform.position);
                eventUI.SetActive(false);
                foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            });
        }
    }

    // 阎王帖使用逻辑：把天堂的玩家抓回普通起点
    void HandleYanWangTieUse()
    {
        eventUI.SetActive(true);
        confirmButton.gameObject.SetActive(false);
        ClearOrphanageButtons();
        tileDescText.text = "请选择要抓回起点的玩家：";

        foreach (var target in PlayerData.GetAllPlayers())
        {
            if (target == null || target.photonView == null) continue;
            GameObject playerBtn = Instantiate(orphanageButtonPrefab, orphanageButtonContainer);
            playerBtn.GetComponentInChildren<Text>().text = $"抓 {target.playerName} 回起点";
            playerBtn.GetComponent<Button>().onClick.AddListener(() => {
                // 直接用你PlayerMovement里真实存在的变量来切换，不用什么ChangeMap方法！
                PlayerMovement targetMovement = target.GetComponent<PlayerMovement>();
                if (targetMovement != null)
                {
                    // 把路径点换回普通地图的
                    targetMovement.waypoints = targetMovement.normalWaypoints;
                    // 重置到起点
                    targetMovement.currentPoint = 0;
                    // 标记不在特殊地图了
                    targetMovement.isInHeaven = false;
                    targetMovement.isInHell = false;
                    // 同步位置到起点
                    target.transform.position = targetMovement.waypoints[0].position;
                }
                eventUI.SetActive(false);
                foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            });
        }
    }


    IEnumerator JumpToNormalGrid16()
    {
        // 等事件UI关掉
        yield return new WaitUntil(() => !eventUI.activeSelf);

        // 切换回普通地图
        SwitchToMap(MapType.Normal, normalWaypoints);

        // 定位到普通地图的16号格子
        int targetGridId = 16;
        currentPoint = targetGridId;
        transform.position = normalWaypoints[targetGridId].position;
        playerData.currentGridIndex = targetGridId;

        // 同步位置给其他玩家
        photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, currentPoint);

        // 执行16号格子的事件
        ExecuteGridEffect(targetGridId);
    }

    // 新增：玩家到达格子后的弹跳反馈动画
    private IEnumerator PlayBounceAnimation()
    {
        Vector3 originalScale = transform.localScale;
        float duration = 0.2f;
        float timer = 0;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = timer / duration;
            // 先轻微放大再缩回来，模拟自然的弹跳效果
            float scale = 1 + 0.1f * Mathf.Sin(t * Mathf.PI);
            transform.localScale = originalScale * scale;
            yield return null;
        }

        transform.localScale = originalScale;
    }


    // 新增：天空盒+雾效的平滑过渡，整个环境一起淡入淡出
    public IEnumerator TransitionToMapEnvironment(
        Material newSkybox,
        Color newFogColor,
        float newFogDensity,
        float duration
    )
    {
        // 保存旧的环境参数
        Material oldSkybox = RenderSettings.skybox;
        Color oldFogColor = RenderSettings.fogColor;
        float oldFogDensity = RenderSettings.fogDensity;
        // 临时材质，用来混合天空盒，不会修改你原来的材质文件
        Material tempSkybox = new Material(oldSkybox);
        float timer = 0;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = timer / duration;
            // 1. 平滑混合天空盒
            tempSkybox.Lerp(oldSkybox, newSkybox, t);
            RenderSettings.skybox = tempSkybox;
            // 2. 平滑混合雾的颜色
            RenderSettings.fogColor = Color.Lerp(oldFogColor, newFogColor, t);
            // 3. 平滑混合雾的密度
            RenderSettings.fogDensity = Mathf.Lerp(oldFogDensity, newFogDensity, t);
            yield return null;
        }

        // 过渡完成，设置最终的环境参数
        RenderSettings.skybox = newSkybox;
        RenderSettings.fogColor = newFogColor;
        RenderSettings.fogDensity = newFogDensity;
        Destroy(tempSkybox);
    }



    public void ShowCardDrawResult(CardData card)
    {
        if (card == null)
        {
            Debug.LogError("[翻卡错误] 收到的卡片为null！");
            // 异常处理：关闭面板，提示错误
            if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
            eventUI.SetActive(true);
            tileDescText.text = "抽卡失败，请重试！";
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
            return;
        }
        if (!photonView.IsMine) return;

        // 关闭事件UI，清理之前的选择按钮
        if (eventUI != null) eventUI.SetActive(false);
        ClearCardEventButtons();
        ClearOrphanageButtons();

        // ✅ 修复：正确停止超时协程，使用引用停止
        if (drawCardTimeoutCoroutine != null)
        {
            StopCoroutine(drawCardTimeoutCoroutine);
            drawCardTimeoutCoroutine = null;
        }

        // 调用ShowCardResult协程，播放完整的翻卡动画（与霍乱翻卡完全一致的风格）
        StartCoroutine(ShowCardResult(card, "普通翻卡", true));

        // ✅ 修复：启动协程，等待ShowCardResult执行完后，确保确认按钮正确显示
        StartCoroutine(EnsureConfirmButtonShown());
    }

    // ✅ 修复：确保确认按钮正确显示的协程（参考霍乱翻卡的实现）
    IEnumerator EnsureConfirmButtonShown()
    {
        // 等待翻卡动画完成
        yield return new WaitForSeconds(cardFlipDuration + 0.5f);

        // 确保确认按钮显示在翻卡面板上（参考霍乱翻卡的实现）
        if (confirmButton != null && cardDrawPanel != null && cardDrawPanel.activeSelf)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() => {
                EndTurnCleanup();
            });
            confirmButton.transform.SetParent(cardDrawPanel.transform, false);
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
        }
    }
    /// <summary>
    /// ✅ 统一的回合结束清理方法
    /// 确保所有事件结束时都正确重置状态、禁用骰子、关闭UI
    /// </summary>
    private void EndTurnCleanup()
    {
        // 1. 重置移动处理标志
        isProcessingMovement = false;

        // 2. 重置回合结束标志
        isTurnEnded = true;

        // 3. ✅ 关键修复：显式禁用玩家掷骰子权限
        if (playerData != null)
        {
            playerData.IsRoll = false;
            Debug.Log($"[EndTurnCleanup] 玩家 {playerData.playerName} 的IsRoll已设置为false，禁止掷骰子");
        }

        // 4. 关闭所有UI面板
        if (eventUI != null)
            eventUI.SetActive(false);
        if (cardDrawPanel != null)
            cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null)
            destinyDrawPanel.SetActive(false);

        // 5. 清理所有动态按钮
        ClearOrphanageButtons();
        ClearCardEventButtons();
        ClearYunQiButtons();

        // 6. 重置事件相关标志
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;

        // 7. 禁用骰子按钮（UI层面）
        if (UIManager.Instance != null && UIManager.Instance.rollDiceButton != null)
        {
            UIManager.Instance.rollDiceButton.interactable = false;
        }

        // 8. 通知主机结束回合
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.NotifyTurnEnd();
        }

        Debug.Log("[EndTurnCleanup] 回合结束清理完成，骰子已禁用");
    }
} // 类结束