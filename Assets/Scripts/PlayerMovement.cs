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
    // 修复：静态引用本地 PlayerMovement 实例，替代 FindObjectsOfType（跨场景找不到）
    public static PlayerMovement LocalInstance { get; private set; }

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
    public Vector3 diceCameraOffset = new Vector3(0, 25, 0);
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
    public Transform[] hellNormalWaypoints;
    public Transform[] hellViolationWaypoints;
    [Header("天堂分支路径点")]
    public Transform[] heavenNormalWaypoints;
    public Transform[] heavenPickBranchWaypoints;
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


    private NumberScroll moneyScroll;
    private NumberScroll hpScroll;

    [Header("生命值兑换设置")]
    public GameObject hpExchangePanel;
    public Text hpExchangeText;
    public Button hpExchangeConfirmBtn;
    public Button hpExchangeCancelBtn;
    [Header("玩家数据")]
    public PlayerData playerData;

    public Material normalSkybox;
    public Material heavenSkybox;
    public Material hellSkybox;
    // 私有变量
    private int currentPoint = 0;
    private bool isMoving = false;
    private bool canRollDice = true;
    private bool isSwitchingToBack = false;
    private bool isSwitchingToTop = false;


    private bool isSwitchingToDice = false;

    private GridData currentGrid = null;
    private enum GridState { Normal, Buy, Recycle, Orphanage, CardEvent, NiuMo, YunQiZhenHao, HeHeDa, YueJin, FirstAidKit, FanBa, ChoiceEvent, PropertyChoice }
    private GridState currentGridState = GridState.Normal;
    private Button dynamicOrphanageOption1 = null;
    private Button dynamicOrphanageOption2 = null;

    #region 按钮对象池
    private Queue<GameObject> orphanageButtonPool = new Queue<GameObject>();
    private Queue<GameObject> cardEventButtonPool = new Queue<GameObject>();
    private Queue<GameObject> yunQiButtonPool = new Queue<GameObject>();
    #endregion
    private CardData pendingCard = null;
    public bool hasDrawnCard = false;
    private bool isCardEvent = false;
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

    public static PlayerData heavenHouseOwner = null;
    public static int heavenHouseRemainingTurns = 0;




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
    public Dice recycleDice;

    private bool isProcessingMovement = false;


    private bool needConfirmToEndTurn = true;

    private bool isTurnEnded = false;


    private Coroutine drawCardTimeoutCoroutine;

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(currentPoint);
            // 修复：不再同步 isMoving 和 isProcessingMovement，这两个状态完全由本地逻辑控制
            // 同步它们会导致序列化竞争：延迟到达的旧数据会覆盖本地已重置的正确值
            // 导致玩家点击骰子/移动没反应（isMoving=true 或 isProcessingMovement=true 拦截）
            stream.SendNext((int)currentMapType);
        }
        else
        {
            currentPoint = (int)stream.ReceiveNext();
            currentMapType = (MapType)stream.ReceiveNext();
            // isMoving 和 isProcessingMovement 完全由本地控制，不从 stream 读取
        }
    }

    void Start()
    {

        if (playerData == null)
        {
            playerData = GetComponent<PlayerData>();

        }
        // 只有本地玩家创建UI和摄像机
        if (photonView.IsMine)
        {
            // 修复：注册本地实例，供跨场景RPC使用（替代FindObjectsOfType）
            LocalInstance = this;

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

        StartCoroutine(ForceInitWaypoints());


    }

    void Awake()
    {

        if (orphanageButtonPrefab == null)
        {
            orphanageButtonPrefab = Resources.Load<GameObject>("UI/OrphanageButton");
        }

        if (orphanageButtonContainer == null && eventUI != null)
        {
            orphanageButtonContainer = eventUI.transform.Find("OrphanageButtonContainer");
        }
    }

    void OnDestroy()
    {
        // 修复：注销本地实例，防止对象销毁后残留引用导致NullReference
        if (photonView != null && photonView.IsMine && LocalInstance == this)
        {
            LocalInstance = null;
        }
    }

    #region 按钮对象池通用方法

    /// <summary>
    /// 从对象池获取一个按钮（优先复用，池空了才Instantiate）
    /// </summary>
    GameObject GetPooledButton(GameObject prefab, Transform parent, Queue<GameObject> pool)
    {
        GameObject btn;
        if (pool.Count > 0)
        {
            btn = pool.Dequeue();
            btn.SetActive(true);
            btn.transform.SetParent(parent, false);
        }
        else
        {
            btn = Instantiate(prefab, parent);
            btn.transform.SetParent(parent, false);
        }
        // 重置：清理旧的事件监听器
        Button button = btn.GetComponent<Button>();
        if (button != null) button.onClick.RemoveAllListeners();
        return btn;
    }

    /// <summary>
    /// 回收容器中的所有按钮到对象池
    /// </summary>
    void ReturnButtonsToPool(Transform container, Queue<GameObject> pool)
    {
        if (container == null) return;
        List<Transform> children = new List<Transform>();
        foreach (Transform child in container) children.Add(child);
        foreach (Transform child in children)
        {
            child.gameObject.SetActive(false);
            Button btn = child.GetComponent<Button>();
            if (btn != null) btn.onClick.RemoveAllListeners();
            pool.Enqueue(child.gameObject);
        }
    }

    #endregion

    IEnumerator ForceInitWaypoints()
    {
        yield return new WaitForSeconds(2f);

        if (waypoints == null || waypoints.Length == 0)
        {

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

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }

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

            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到EventPanel！");
            }
        }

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

            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到CardDrawPanel！");
            }
        }

        if (destinyDrawPanel == null)
        {
            destinyDrawPanel = canvas.transform.Find("destinyDrawPanel")?.gameObject;
            if (destinyDrawPanel != null)
            {
                destinyCardImage = destinyDrawPanel.transform.Find("destinyCardImage")?.GetComponent<Image>();
                destinyCardNameText = destinyDrawPanel.transform.Find("destinyCardNameText")?.GetComponent<Text>();
                destinyCardDescText = destinyDrawPanel.transform.Find("destinyCardDescText")?.GetComponent<Text>();
                destinyDrawPanel.SetActive(false);

            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到destinyDrawPanel！");
            }
        }

        if (text_Name == null)
        {
            Transform infoPanel = canvas.transform.Find("PlayerInfoPanel");
            if (infoPanel != null)
            {
                text_Name = infoPanel.transform.Find("Name")?.GetComponent<Text>();
                text_HP = infoPanel.transform.Find("HP")?.GetComponent<Text>();
                text_Money = infoPanel.transform.Find("Money")?.GetComponent<Text>();
                text_Property = infoPanel.transform.Find("Property")?.GetComponent<Text>();

            }
            else
            {
                Debug.LogError("[CreatePlayerUI] 场景中未找到PlayerInfoPanel！");
            }
        }

        if (orphanageButtonPrefab == null)
            orphanageButtonPrefab = Resources.Load<GameObject>("UI/OrphanageButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");
        if (cardEventButtonPrefab == null)
            cardEventButtonPrefab = Resources.Load<GameObject>("UI/CardEventButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");
        if (yunQiButtonPrefab == null)
            yunQiButtonPrefab = Resources.Load<GameObject>("UI/YunQiButton") ?? Resources.Load<GameObject>("UI/ButtonPrefab");



        CreateAndActivateLocalCamera();

        LoadMapWaypoints();


        if (hpExchangePanel == null)
        {
            hpExchangePanel = canvas.transform.Find("HpExchangePanel")?.gameObject;
            if (hpExchangePanel != null)
            {
                hpExchangeText = hpExchangePanel.transform.Find("ExchangeText")?.GetComponent<Text>();
                hpExchangeConfirmBtn = hpExchangePanel.transform.Find("ConfirmBtn")?.GetComponent<Button>();
                hpExchangeCancelBtn = hpExchangePanel.transform.Find("CancelBtn")?.GetComponent<Button>();
                hpExchangePanel.SetActive(false);

            }
        }
    }

    void CreateAndActivateLocalCamera()
    {
        int actorNum = photonView.Owner.ActorNumber;
        if (mainCamera != null)
        {

            return;
        }

        GameObject camPrefab = Resources.Load<GameObject>("UI/MainCamera");
        GameObject camObj;
        if (camPrefab != null)
        {
            camObj = Instantiate(camPrefab, transform);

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

        }
        camObj.name = $"MainCamera_Player{actorNum}";
        mainCamera = camObj.GetComponent<Camera>();
        camObj.SetActive(true);
        mainCamera.enabled = true;
        mainCamera.transform.position = transform.position + topCameraOffset;
        mainCamera.transform.rotation = Quaternion.Euler(topCameraRotation);
        DisableSceneMainCamera();

    }

    void DisableSceneMainCamera()
    {
        Camera[] allCameras = FindObjectsOfType<Camera>();
        foreach (Camera cam in allCameras)
        {
            if (!cam.transform.IsChildOf(transform))
            {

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

            }
        }
        // 备份普通地图路径点
        if (normalWaypoints == null || normalWaypoints.Length == 0)
        {
            if (waypoints != null && waypoints.Length > 0)
            {
                normalWaypoints = waypoints;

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


        if (isSwitchingToDice)
            SmoothSwitchToDiceCamera();

        // 按 Tab 键主动结束回合（自由回合制）
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            // 只有在自己回合、且没有在移动/处理事件时才能结束回合
            if (canRollDice && !isMoving && !isProcessingMovement && playerData != null && playerData.IsRoll)
            {
                Debug.Log($"[Update] 玩家 {playerData.playerName} 按 Tab 结束回合");
                ForceEndTurn();
            }
            else
            {
                Debug.Log($"[Update] 无法结束回合: canRollDice={canRollDice}, isMoving={isMoving}, isProcessingMovement={isProcessingMovement}, IsRoll={(playerData != null ? playerData.IsRoll.ToString() : "null")}");
            }
        }
    }

    public void ResetMoveFlag()
    {
        canRollDice = true;
        isMoving = false;
        isProcessingMovement = false;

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


            if (photonView.IsMine)
            {
                // 地狱止步期间强制结束回合，玩家无法行动
                ForceEndTurn();
            }
            return;
        }

        if (!photonView.IsMine)
        {

            return;
        }

        StopAllCoroutines();

        // 修复：回合切换时重置骰子状态，防止上一回合的残留状态阻塞当前回合
        if (Dice.Instance != null)
        {
            Dice.Instance.ResetDiceState();
        }

        // 重置所有移动相关标志
        canRollDice = true;
        isMoving = false;
        isProcessingMovement = false;
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;
        needConfirmToEndTurn = true;
        isTurnEnded = false;

        // 重置玩家数据中的回合标志
        if (playerData != null)
        {

            playerData.photonView.RPC("RPC_SetIsRoll", RpcTarget.All, true);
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
        //修复：记录回合开始
        ActionLogManager.Log(playerData.playerName, ActionType.TurnStart,
            "的回合开始了", 0, playerData.photonView.Owner.ActorNumber);
    }


    /// <summary>
    /// 卡牌前进效果的RPC执行
    /// </summary>
    [PunRPC]
    public void RPC_ExecuteMoveForward(int steps)
    {
        if (photonView.IsMine)
        {
            //检查移动状态
            if (isMoving || isProcessingMovement)
            {

                return;
            }

            // 只有本地玩家执行移动协程，保证所有客户端同步
            StartCoroutine(MoveStepByStep(steps));
        }
    }


    void HandleBlackHole(out string title, out string desc)
    {
        // 初始化输出参数
        title = "黑洞事件";
        desc = "触发黑洞事件！你扣除1000元，其他所有玩家扣除500元！";
        ActionLogManager.Log(playerData.playerName, ActionType.LoseMoney,
            "触发黑洞事件，扣除1000元，其他玩家各扣500元", 1000, playerData.photonView.Owner.ActorNumber);

        if (playerData == null)
        {
            return;
        }

        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers == null)
        {
            return;
        }

        // 触发黑洞事件：所有基础地图中成员-500元，指定成员除外，他扣除1000元
        foreach (var p in allPlayers)
        {
            if (p == null) continue;
            if (p.photonView == null)
            {
                continue;
            }
            if (!p.gameObject.activeSelf)
            {
                continue;
            }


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
        ActionLogManager.Log(playerData.playerName, ActionType.LoseMoney,
            "触发违规事件，扣除2000元！", 2000, playerData.photonView.Owner.ActorNumber);
        title = "违规事件";
        desc = "触发违规事件！扣除2000元！";
    }

    /// <summary>
    /// 同步位置RPC
    /// </summary>
    [PunRPC]
    public void RPC_SyncPosition(Vector3 pos, int gridIndex, PhotonMessageInfo info)
    {
        //确保所有客户端都更新位置
        if (photonView.Owner.ActorNumber == info.Sender.ActorNumber)
        {
            transform.position = pos;
            currentPoint = gridIndex;

            if (playerData == null)
                playerData = GetComponent<PlayerData>();

            playerData.currentGridIndex = gridIndex;
        }
    }


    /// <summary>
    /// 主机通知：骰子结果出来了，开始移动（修复非主机玩家不能移动的问题）
    /// </summary>
    [PunRPC]
    public void RPC_NotifyDiceResult(int dicePoint)
    {
        // 只有目标玩家自己的客户端执行
        if (!photonView.IsMine) return;

        // 切换回玩家相机
        SwitchBackToPlayerCamera();

        // 开始移动
        StartMoveByDicePoint(dicePoint);
    }

    /// <summary>
    /// 向后移动指定步数
    /// </summary>
    IEnumerator MoveBackward(int steps)
    {
        if (isMoving || isProcessingMovement)
        {
            yield break;
        }

        isMoving = true;
        isProcessingMovement = true;


        for (int i = 0; i < steps; i++)
        {
            currentPoint = (currentPoint - 1 + waypoints.Length) % waypoints.Length;
            Vector3 targetPos = waypoints[currentPoint].position;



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
                        cameraMoveSpeed * Time.deltaTime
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

        isProcessingMovement = false; //标记移动处理完成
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
    /// 执行格子效果，统一处理回合结束逻辑
    /// </summary>
    void ExecuteGridEffect(int gridIndex)
    {

        if (!photonView.IsMine) return;


        if (isProcessingMovement)
        {
            StartCoroutine(DelayedExecuteGridEffect(gridIndex, 1.0f));
            return;
        }

        // 应用生死有别效果，如果是地狱的话，更需要判断玩家的钱是不是变成负数了
        ApplyLifeDeathEffect();

        if (MapManager.Instance == null)
        {
            return;
        }

        if (MapManager.Instance.gridList == null || gridIndex >= MapManager.Instance.gridList.Count)
        {
            return;
        }

        currentGrid = MapManager.Instance.gridList[gridIndex];

        currentGridState = GridState.Normal;
        isCardEvent = false;
        hasDrawnCard = false;
        needConfirmToEndTurn = true;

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
                EventHandler.CallUpdatePlayerUIEvent();
                break;
            case GridType.Prison:
                needConfirmToEndTurn = false;
                playerData.photonView.RPC("RPC_SetIsRoll", RpcTarget.All, false);
                title = "监狱";
                desc = "坐牢，本回合结束！";
                ShowEventUI(title, desc, false);
                // 延迟后强制结束回合（监狱自动结束，不能继续行动）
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
                currentGridState = GridState.FirstAidKit;
                break;
            case GridType.NiuMoEvent:
                if (CheckBaiJinMianKeng())
                {
                    title = "白金免坑！";
                    desc = "你的白金免坑卡抵消了后退效果！";
                    break;
                }

                needConfirmToEndTurn = false;
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp - 1);
                ActionLogManager.Log(playerData.playerName, ActionType.LoseHp,
                    "去牛魔的！失去1点生命并后退6格", 1, playerData.photonView.Owner.ActorNumber);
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

                needConfirmToEndTurn = false;
                currentGridState = GridState.HeHeDa;
                title = "呵呵哒";
                desc = "触发后退事件，后退3格！";
                ActionLogManager.Log(playerData.playerName, ActionType.TriggerEvent,
                    "触发呵呵哒，后退3格！", 0, playerData.photonView.Owner.ActorNumber);
                ShowEventUI(title, desc, false);
                StartCoroutine(MoveBackward(3));
                return;
            case GridType.YunQiZhenHao:
                HandleYunQiZhenHao(out title, out desc, out showActionButton);
                break;
            case GridType.YueJin:

                needConfirmToEndTurn = false;
                currentGridState = GridState.YueJin;
                title = "跃进";
                desc = "触发跃进事件，飞跃三格！";
                ActionLogManager.Log(playerData.playerName, ActionType.TriggerEvent,
                    "触发跃进，飞跃了三格！", 3, playerData.photonView.Owner.ActorNumber);
                ShowEventUI(title, desc, false);
                StartCoroutine(MoveStepByStep(3));
                return;
            case GridType.FirstAidKit:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                ActionLogManager.Log(playerData.playerName, ActionType.GainHp,
                    "触发急救包，恢复了1点生命", 1, playerData.photonView.Owner.ActorNumber);
                currentGridState = GridState.FirstAidKit;
                title = "急救包";
                desc = "触发急救包事件，回复1点生命！";
                break;
            case GridType.FanBa:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, Mathf.Max(1, playerData.hp - 1));
                ActionLogManager.Log(playerData.playerName, ActionType.LoseHp,
                    "翻吧！付出1点生命准备抽卡", 1, playerData.photonView.Owner.ActorNumber);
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
                ActionLogManager.Log(playerData.playerName, ActionType.LoseHp,
                    "踩到陷阱，失去了1点生命值", 1, playerData.photonView.Owner.ActorNumber);
                break;
            case GridType.HeavenMoney1000:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                title = "捡钱";
                desc = "你捡到了 1000 元！";
                //修复：记录获得金钱
                ActionLogManager.Log(playerData.playerName, ActionType.GainMoney,
                    "在天堂捡到了1000元！", 1000, playerData.photonView.Owner.ActorNumber);
                break;
            case GridType.HeavenMoney50:
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 50);
                title = "小零钱";
                desc = "你在地上发现 50 元。";
                ActionLogManager.Log(playerData.playerName, ActionType.GainMoney,
                    "捡到了50元零钱", 50, playerData.photonView.Owner.ActorNumber);
                break;
            case GridType.HeavenHp1:
                playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                title = "生命药水";
                desc = "你喝下生命药水，恢复 1 点生命！";
                ActionLogManager.Log(playerData.playerName, ActionType.GainHp,
                    "恢复了1点生命值", 1, playerData.photonView.Owner.ActorNumber);
                break;
            case GridType.StopEvent:
                HandleStopEvent(out title, out desc);
                break;

            case GridType.CardEvent:
            case GridType.NormalCardEvent:
                isCardEvent = true;
                hasDrawnCard = false;

                tileTitleText.text = "普通道具翻卡事件";
                tileDescText.text = "立马获得一次普通翻卡，代价是选择扣除500元或一条生命";

                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false);
                actionButton.gameObject.SetActive(false);

                ClearOrphanageButtons();

                if (orphanageButtonContainer != null && orphanageButtonPrefab != null)
                {
                    Debug.Log("[CardEvent] 正在生成翻卡选项按钮...");

                    // 扣500元
                    GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                    Text btn1Text = btn1.GetComponentInChildren<Text>();
                    if (btn1Text != null)
                    {
                        btn1Text.text = "扣除500元";
                        btn1Text.color = Color.white;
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
                    btn1.SetActive(true);

                    // 扣1条命
                    GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
                    btn2.SetActive(true);

                    Debug.Log("[CardEvent] 翻卡选项按钮生成完成！");
                }
                else
                {
                    Debug.LogError("[CardEvent] 孤儿院按钮系统未赋值！请检查PlayerMovement组件的orphanageButtonPrefab和orphanageButtonContainer");

                    confirmButton.gameObject.SetActive(true);
                    confirmButton.GetComponentInChildren<Text>().text = "默认扣除500元";
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 500);
                        ProceedToDrawCard("已扣除500元");
                    });
                }

                // 设为空，阻止switch结束后调用ShowEventUI
                title = "";
                desc = "";
                showActionButton = false;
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

            case GridType.GoodBrother:
                currentGridState = GridState.ChoiceEvent;
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 显示事件UI
                tileTitleText.text = "好兄弟";
                tileDescText.text = "好兄弟帮你付钱！请选择：";
                eventUI.SetActive(true);
                ClearDynamicButtons();


                GameObject btnSelf = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                Text textSelf = btnSelf.GetComponentInChildren<Text>();
                textSelf.text = "自己扛 (-750)";
                Button buttonSelf = btnSelf.GetComponent<Button>();
                buttonSelf.onClick.AddListener(() =>
                {

                    playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 750);
                    ClearDynamicButtons();
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    EndTurnCleanup(); // 回合制：结束回合
                });

                //坑兄弟，自己扣1200，兄弟扣350
                GameObject btnBrother = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                Text textBrother = btnBrother.GetComponentInChildren<Text>();
                textBrother.text = "坑兄弟 (-1200，他付350)";
                Button buttonBrother = btnBrother.GetComponent<Button>();
                buttonBrother.onClick.AddListener(() =>
                {
                    // 弹出玩家选择列表
                    ShowGoodBrotherPlayerSelect();
                });
                break;

            //黑卡格子的事件
            case GridType.BlackCardGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;

                // 给玩家加一张黑卡到背包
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
                    EndTurnCleanup(); // 回合制：结束回合
                });
                break;
            // 阎王帖格子事件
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
                    EndTurnCleanup(); // 回合制：结束回合
                });
                break;
            // ========== 牛逼的拆房子事件 ==========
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

            // 剥削事件格子
            case GridType.BoXueEvent:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;
                // 触发者自身扣除2000元
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 2000);
                ActionLogManager.Log(playerData.playerName, ActionType.LoseMoney,
                    "触发剥削事件，扣除2000元", 2000, playerData.photonView.Owner.ActorNumber);

                // 显示事件UI，弹出玩家选择
                tileTitleText.text = "剥削事件";
                tileDescText.text = "你扣除了2000元，请选择要剥削的玩家，该玩家将扣除1000元给银行：";
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(false);
                ClearOrphanageButtons();

                // 遍历所有有效其他玩家，创建选择按钮（排除自己、已淘汰、null）
                int myActor = playerData.photonView.Owner.ActorNumber;
                foreach (var targetPlayer in PlayerData.GetAllPlayers())
                {
                    if (targetPlayer == null) continue;
                    if (!targetPlayer.gameObject.activeSelf) continue; // 过滤已淘汰玩家
                    if (targetPlayer.photonView == null || targetPlayer.photonView.Owner == null) continue;
                    if (targetPlayer.photonView.Owner.ActorNumber == myActor) continue; // 不能剥削自己

                    GameObject btn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                    Text btnText = btn.GetComponentInChildren<Text>();
                    btnText.text = $"剥削 {targetPlayer.playerName} (-1000)";
                    Button targetBtn = btn.GetComponent<Button>();

                    // 闭包捕获变量
                    PlayerData capturedTarget = targetPlayer;
                    targetBtn.onClick.AddListener(() =>
                    {
                        // 防护：目标玩家可能已被淘汰或离线
                        if (capturedTarget == null || capturedTarget.photonView == null) return;

                        // 扣除目标玩家1000元给银行
                        capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money - 1000);

                        // 记录被剥削者的历史日志
                        ActionLogManager.Log(capturedTarget.playerName, ActionType.LoseMoney,
                            $"被 {playerData.playerName} 剥削，扣除1000元", 1000, capturedTarget.photonView.Owner.ActorNumber);

                        // 清理UI，结束回合
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        EndTurnCleanup(); // 回合制：结束回合
                    });
                }
                break;

            // 破财不消灾事件格子
            case GridType.PoCaiEvent:
                // 设置剩余触发次数为2
                playerData.photonView.RPC("RPC_SetBreakFortuneTimes", RpcTarget.All, 2);
                ActionLogManager.Log(playerData.playerName, ActionType.LoseMoney,
                    "破财不消灾！接下来2次收取过路费时，利息翻倍并扣除1点生命");
                title = "破财不消灾";
                desc = "触发破财不消灾事件！接下来2次其他玩家走到你的房产时，他们支付的过路费利息将翻倍，但你每次会扣除1点生命！";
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

                    GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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

                        // 穷酸事件后传送到普通地图21号格子
                        StartCoroutine(JumpToNormalGrid21());
                    });

                    GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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

                        // 穷酸事件后传送到普通地图21号格子
                        StartCoroutine(JumpToNormalGrid21());
                    });
                }
                break;
            // 地狱止步事件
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
                confirmButton.gameObject.SetActive(true); //修复：确保确认按钮可见

                // 确认后强制结束回合（止步期间不能继续行动）
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    ForceEndTurn();
                });
                break;

            // 天降甘霖：全体成员+2血
            case GridType.TianJiangGanLinEvent:
                {

                    // 全体加2血
                    foreach (var p in PlayerData.GetAllPlayers())
                    {
                        if (p == null) continue;
                        p.photonView.RPC("RPC_UpdateHp", RpcTarget.All, p.hp + 2);
                    }

                    //停在这个格子，切换到捡钱分支
                    waypoints = heavenPickBranchWaypoints;
                    isInHeaven = true; //修复：进入天堂分支时设置标志
                    // 同步切换地图数据，这样格子数据才能和路径点匹配
                    MapManager.Instance.SwitchMap(MapType.HeavenPickBranch, currentPoint);

                    // 移动到捡钱分支的下一个格子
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

                    tileTitleText.text = "天堂二选一";
                    tileDescText.text = "你触发了天堂增益事件，请选择奖励：选择后将回到普通地图的呵呵哒格子！";
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(false);
                    ClearOrphanageButtons();

                    GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "领取 +1000元";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        // 传送回普通地图呵呵哒格子（ID 19）
                        StartCoroutine(TeleportToNormalMap(19, "天堂"));
                    });

                    GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                    Text text2 = btn2.GetComponentInChildren<Text>();
                    text2.text = "领取 +500元、+1生命";
                    Button button2 = btn2.GetComponent<Button>();
                    button2.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 500);
                        playerData.photonView.RPC("RPC_UpdateHp", RpcTarget.All, playerData.hp + 1);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        // 传送回普通地图呵呵哒格子（ID 19）
                        StartCoroutine(TeleportToNormalMap(19, "天堂"));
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

                        GameObject btn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
                            EndTurnCleanup(); // 回合制：结束回合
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
                    GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                    Text text1 = btn1.GetComponentInChildren<Text>();
                    text1.text = "直接领取 750元";
                    Button button1 = btn1.GetComponent<Button>();
                    button1.onClick.AddListener(() =>
                    {
                        playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 750);
                        ClearOrphanageButtons();
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        EndTurnCleanup(); // 回合制：结束回合
                    });

                    // 选项2：获得1200元，然后选一个玩家发600
                    GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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

                            GameObject btn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
                                EndTurnCleanup(); // 回合制：结束回合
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
                            //添加 photonView 的 null 检查
                            if (heavenHouseOwner.photonView != null)
                            {
                                heavenHouseOwner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, heavenHouseOwner.money + 1000);
                            }
                            if (playerData.photonView != null)
                            {
                                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 1000);
                            }
                            tileTitleText.text = "天堂小屋";
                            tileDescText.text = $"这个小屋被{heavenHouseOwner?.playerName}占领了，你支付了1000元过路费！";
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

                    // 使用统一的 ShowEventUI 来确保 confirmButton 的监听器正确设置
                    title = "天堂小屋";
                    desc = tileDescText.text;
                    showActionButton = false;
                    ShowEventUI(title, desc, showActionButton);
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
                    ActionLogManager.Log(playerData.playerName, ActionType.GainHp,
                        "顶级翻卡恢复了1点生命，获得无伤翻卡Buff", 1, playerData.photonView.Owner.ActorNumber);

                    // 确认按钮的逻辑
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(true); //修复：确保确认按钮可见
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        EndTurnCleanup(); // 回合制：结束回合
                    });
                }
                break;

            case GridType.DiceRedPacketEvent:
                {
                    // 请求主机统一处理骰子红包（摇骰子、发钱、+1血、同步结果）
                    // 修复：原来只在主机走到格子时才执行，非主机触发时所有人拿不到钱
                    if (NetworkManager.Instance != null && NetworkManager.Instance.photonView != null)
                    {
                        NetworkManager.Instance.photonView.RPC("RPC_RequestDiceRedPacket",
                            RpcTarget.MasterClient,
                            playerData.photonView.Owner.ActorNumber);
                    }
                }
                break;

            case GridType.TianShenCardGrid:
                {
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;

                    //给玩家添加天神卡到背包
                    CardData tianShenCard = CardManager.Instance.GetCardById(23);
                    playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(tianShenCard));

                    tileTitleText.text = "获得天神卡！";
                    tileDescText.text = "你获得了天神道具卡！这张卡可以存入背包，随时点击使用：使用时可选择，要么自己跳过一次地狱，要么让任意玩家跳过一次天堂！";

                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(true); //修复：确保确认按钮可见
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        EndTurnCleanup();
                    });
                }
                break;

            // 白金免坑卡格子事件
            case GridType.BaiJinMianKengGrid:
                needConfirmToEndTurn = true;
                isProcessingMovement = true;
                //给玩家加白金免坑卡到背包，同步所有客户端
                CardData mianKengCard = CardManager.Instance.GetCardById(24);
                if (mianKengCard != null)
                {
                    playerData.photonView.RPC("RPC_AddCardToBackpack", RpcTarget.All, JsonUtility.ToJson(mianKengCard));
                }
                // 显示提示
                tileTitleText.text = "获得白金免坑卡！";
                tileDescText.text = "你获得了白金免坑卡！使用它可以抵挡2次止步倒退效果~";
                ActionLogManager.Log(playerData.playerName, ActionType.GetCard,
                    "获得了【白金免坑卡】", 0, playerData.photonView.Owner.ActorNumber);
                eventUI.SetActive(true);
                confirmButton.gameObject.SetActive(true); //修复：确保确认按钮可见
                // 确认后结束回合
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI.SetActive(false);
                    isProcessingMovement = false;
                    EndTurnCleanup(); // 回合制：结束回合
                });
                break;

            // 舍己为人大红包格子
            case GridType.SheJiWeiRenGrid:
                {
                    // 请求主机统一处理舍己为人大红包（摇骰子、发钱、同步结果）
                    if (NetworkManager.Instance != null && NetworkManager.Instance.photonView != null)
                    {
                        NetworkManager.Instance.photonView.RPC("RPC_RequestSheJiWeiRen",
                            RpcTarget.MasterClient,
                            playerData.photonView.Owner.ActorNumber);
                    }
                }
                break;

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

                    // 收集所有有效其他玩家（排除自己、已淘汰、null）
                    int myActorNumber = playerData.photonView.Owner.ActorNumber;
                    List<PlayerData> validTargets = new List<PlayerData>();
                    foreach (var p in PlayerData.GetAllPlayers())
                    {
                        if (p == null) continue;
                        if (!p.gameObject.activeSelf) continue; // 已淘汰玩家不参与
                        if (p.photonView == null || p.photonView.Owner == null) continue;
                        if (p.photonView.Owner.ActorNumber == myActorNumber) continue; // 排除自己
                        validTargets.Add(p);
                    }

                    // 根据实际有效玩家数量生成按钮
                    if (validTargets.Count == 0)
                    {
                        // 没有其他有效玩家，直接结束
                        tileDescText.text = "你获得了1000元！当前没有其他玩家可以赠予。";
                        confirmButton.gameObject.SetActive(true);
                        confirmButton.onClick.RemoveAllListeners();
                        confirmButton.onClick.AddListener(() =>
                        {
                            eventUI.SetActive(false);
                            isProcessingMovement = false;
                            EndTurnCleanup();
                        });
                    }
                    else
                    {
                        foreach (var targetPlayer in validTargets)
                        {
                            GameObject btn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
                            Text btnText = btn.GetComponentInChildren<Text>();
                            btnText.text = $"赠予 {targetPlayer.playerName} 1000元";
                            Button targetBtn = btn.GetComponent<Button>();

                            PlayerData capturedTarget = targetPlayer;
                            targetBtn.onClick.AddListener(() =>
                            {
                                // 防护：目标玩家可能已被淘汰
                                if (capturedTarget != null && capturedTarget.photonView != null)
                                {
                                    capturedTarget.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, capturedTarget.money + 1000);
                                }
                                // 清理UI，结束回合
                                ClearOrphanageButtons();
                                eventUI.SetActive(false);
                                isProcessingMovement = false;
                                EndTurnCleanup();
                            });
                        }
                    }
                    // 自己管理UI，阻止switch结束后调用ShowEventUI覆盖按钮
                    title = "";
                    desc = "";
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

                    sb.Append("\n🎯 点击确认将回到普通地图的大富翁格子！");

                    // 自己管理UI和传送，跳过默认的 ShowEventUI
                    tileTitleText.text = "🎉 中奖";
                    tileDescText.text = sb.ToString();
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(true);
                    confirmButton.GetComponentInChildren<Text>().text = "确认";
                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() =>
                    {
                        eventUI.SetActive(false);
                        // 传送回普通地图大富翁格子（ID 22）
                        StartCoroutine(TeleportToNormalMap(22, "天堂"));
                    });
                    // 清空 title，阻止 switch 结束后调用默认的 ShowEventUI
                    title = "";
                    desc = "";
                    needConfirmToEndTurn = true;
                    isProcessingMovement = true;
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
                    ActionLogManager.Log(playerData.playerName, ActionType.GetCard,
                        "获得了【黑金卡】", 0, playerData.photonView.Owner.ActorNumber);
                    eventUI.SetActive(true);
                    confirmButton.gameObject.SetActive(true); //修复：确保确认按钮可见

                    confirmButton.onClick.RemoveAllListeners();
                    confirmButton.onClick.AddListener(() => {
                        eventUI.SetActive(false);
                        isProcessingMovement = false;
                        EndTurnCleanup(); // 回合制：结束回合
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
                    GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
                    GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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

        if (!string.IsNullOrEmpty(title))
        {
            ShowEventUI(title, desc, showActionButton);
        }
        RefreshPlayerInfo();
    }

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
        currentGridState = GridState.FirstAidKit;
    }

    void HandlePropertyGrid(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        title = "";
        desc = "";

        // 修复：使用静态字典辅助查找owner，解决跨场景（天堂/地狱）时FindObjectsOfType找不到的问题
        PlayerData owner = null;
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p != null && p.ownedPropertyIds.Contains(currentGrid.id))
            {
                owner = p;
                break;
            }
        }
        // 如果本地场景找不到owner（可能在天堂/地狱），通过静态字典查找
        if (owner == null)
        {
            foreach (Player photonPlayer in PhotonNetwork.PlayerList)
            {
                PlayerData pd = PlayerData.GetPlayerByActorNumber(photonPlayer.ActorNumber);
                if (pd != null && pd.ownedPropertyIds.Contains(currentGrid.id))
                {
                    owner = pd;
                    break;
                }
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
            currentGridState = GridState.PropertyChoice;

            isProcessingMovement = true;
            eventUI.SetActive(true);
            confirmButton.gameObject.SetActive(false);
            ClearOrphanageButtons();

            // 修复：关闭可能遮挡按钮的面板（cardDrawPanel/destinyDrawPanel是canvas的直接子对象，
            // 不是eventUI的子对象。如果之前的事件激活了它们且未被关闭，会遮挡eventUI及其按钮）
            if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
            if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);

            // 设置UI文本
            tileTitleText.text = $"{currentGrid.gridName}（{owner.playerName}的地）";
            tileDescText.text = $"路过他人地产，请选择：\n- 交过路费：-{currentGrid.interest}\n- 强占此地：-{currentGrid.seizePrice}";

            // 第一个按钮：交过路费
            GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            Button payBtn = btn1.GetComponent<Button>();
            payBtn.interactable = true; // 确保按钮可交互
            payBtn.GetComponentInChildren<Text>().text = $"交过路费 {currentGrid.interest}";
            payBtn.onClick.RemoveAllListeners();
            payBtn.onClick.AddListener(() => OnPayInterestClick(owner));

            // 第二个按钮：强占
            GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            Button seizeBtn = btn2.GetComponent<Button>();
            seizeBtn.interactable = true; // 确保按钮可交互
            seizeBtn.GetComponentInChildren<Text>().text = $"强占 {currentGrid.seizePrice}";
            seizeBtn.onClick.RemoveAllListeners();
            seizeBtn.onClick.AddListener(() => OnSeizePropertyClick(owner));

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

        // 破财不消灾效果：收取过路费时利息翻倍，所有者扣除1点生命
        if (owner != null && owner.photonView != null && owner.breakFortuneRemainingTimes > 0)
        {
            owner.breakFortuneRemainingTimes--;
            // 利息翻倍
            interest = interest * 2;
            // 所有者（触发者）扣除1点生命
            owner.photonView.RPC("RPC_UpdateHp", RpcTarget.All, owner.hp - 1);
            // 记录扣血日志
            ActionLogManager.Log(owner.playerName, ActionType.LoseHp,
                $"破财不消灾生效！收取过路费时扣除1点生命", 1, owner.photonView.Owner.ActorNumber);
        }
        // 黑金卡免租
        if (playerData.buffs.Contains(BuffType.BlackGoldFreeRent))
        {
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
            EndTurnCleanup(); // 回合制：结束回合
            return;
        }

        CheckHpExchange(interest, () => {
            // 兑换成功或金钱足够，正常交租
            int rent = currentGrid.interest;
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - rent);
            owner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, owner.money + rent);
            ActionLogManager.Log(playerData.playerName, ActionType.PayRent,
                $"经过{currentGrid.gridName}，向{owner.playerName}缴纳租金{rent}元", rent, playerData.photonView.Owner.ActorNumber);
            // 关闭UI，结束回合
            eventUI.SetActive(false);
            foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            isProcessingMovement = false;
            EndTurnCleanup(); // 回合制：结束回合
        }, () => {
            // 兑换失败或玩家取消，淘汰玩家
            ActionLogManager.Log(playerData.playerName, ActionType.Eliminated,
                $"无法缴纳{currentGrid.gridName}的租金，被淘汰出局！", 0, playerData.photonView.Owner.ActorNumber);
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


        CheckHpExchange(seizePrice, () => {
            // 兑换成功或金钱足够，正常强占
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - seizePrice);
            owner.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, owner.money + seizePrice);
            owner.photonView.RPC("RPC_RemoveProperty", RpcTarget.All, currentGrid.id);
            playerData.photonView.RPC("RPC_AddProperty", RpcTarget.All, currentGrid.id);
            ActionLogManager.Log(playerData.playerName, ActionType.StealProperty,
                $"强占了{owner.playerName}的地产{currentGrid.gridName}，花费{seizePrice}元", seizePrice, playerData.photonView.Owner.ActorNumber);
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
            EndTurnCleanup(); // 回合制：结束回合
        }, () => {
            // 兑换失败或玩家取消，淘汰玩家
            ActionLogManager.Log(playerData.playerName, ActionType.Eliminated,
                $"无法缴纳{currentGrid.gridName}的租金，被淘汰出局！", 0, playerData.photonView.Owner.ActorNumber);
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

        if (photonView.IsMine && playerData != null && playerData.IsRoll)
        {
            if (NetworkManager.Instance != null) EndTurnCleanup(); // 回合制：结束回合
        }
    }

    void HandleOrphanage(out string title, out string desc, out bool showActionButton)
    {
        showActionButton = false;
        title = "孤儿院";
        foreach (var p in PlayerData.GetAllPlayers())
        {
            if (p == null || p.photonView == null) continue;
            p.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, p.money - 1000);
        }

        if (orphanageButtonContainer != null && orphanageButtonPrefab != null && eventUI != null)
        {
            currentGridState = GridState.Orphanage;
            showActionButton = true;
            desc = "全员基础捐赠 1000 元！\n到点成员触发点钱换命事件：\n额外捐赠1000元 或者 1500元换取一命";
        }
        else
        {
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

        if (playerData.buffs.Contains(BuffType.SkipHeavenOnce))
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.SkipHeavenOnce);
            title = "天神Buff生效";
            desc = "你的天神Buff生效了！自动跳过了天堂，继续留在普通地图！";
            return;
        }

        if (currentGrid.gridName.Contains("天堂出口"))
        {
            needConfirmToEndTurn = true; //修复：改为true，让玩家点击确认后才传送
            title = "天堂出口";
            desc = "完成天堂试炼！\n点击确认传送至主地图的大富翁...";
            //修复：不再直接启动传送协程，改为在OnConfirmClick中处理传送
        }
        else
        {
            title = "天堂入口";
            desc = "欢迎来到天堂！\n步数+1，每回合获得100元";
            //修复：记录进入天堂
            ActionLogManager.Log(playerData.playerName, ActionType.EnterHeaven,
                "进入了天堂地图！", 0, playerData.photonView.Owner.ActorNumber);
        }
    }

    void HandleHellGate(out string title, out string desc)
    {

        if (playerData.buffs.Contains(BuffType.SkipHellOnce))
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.SkipHellOnce);
            title = "天神Buff生效";
            desc = "你的天神Buff生效了！自动跳过了地狱，继续留在普通地图！";
            return;
        }

        if (currentGrid.gridName.Contains("地狱出口"))
        {
            needConfirmToEndTurn = true; //修复：改为true，让玩家点击确认后才传送
            title = "地狱出口";
            desc = "逃离地狱成功！\n点击确认传送至主地图的HOME1...";
            //修复：不再直接启动传送协程，改为在OnConfirmClick中处理传送
        }
        else
        {
            title = "地狱入口";
            desc = "欢迎来到地狱！\n步数-1，每回合扣除100元";
            //修复：记录进入地狱
            ActionLogManager.Log(playerData.playerName, ActionType.EnterHell,
                "进入了地狱地图！", 0, playerData.photonView.Owner.ActorNumber);
        }
    }

    void HandleDebuffGrid(out string title, out string desc)
    {
        if (!playerData.buffs.Contains(BuffType.StepHalvedMinusOne))
            playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.StepHalvedMinusOne);
        title = "中招";
        desc = "下一次行走步数将变为 (基础步数÷2 - 1)！";
    }


    IEnumerator AutoEndTurnAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        ForceEndTurn(); // 监狱等强制结束回合的情况
    }

    void ApplyLifeDeathEffect()
    {
        if (playerData == null) return;
        if (playerData.buffs.Contains(BuffType.LifeDeathHeaven))
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 100);
        }
        else if (playerData.buffs.Contains(BuffType.LifeDeathHell))
        {
            playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money - 100);
            playerData.CheckMoney();
        }
    }

    void ShowEventUI(string title, string desc, bool showAction)
    {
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

        //天堂/地狱地图中的格子，确认按钮点击后结束回合
        //使用MapType判断替代isInHeaven标志，移除!showAction限制
        bool isInHeavenMap = MapManager.Instance != null &&
            (MapManager.Instance.currentMapType == MapType.Heaven ||
             MapManager.Instance.currentMapType == MapType.HeavenPickBranch);
        bool isInHellMap = MapManager.Instance != null &&
            (MapManager.Instance.currentMapType == MapType.Hell ||
             MapManager.Instance.currentMapType == MapType.HellViolation);
        if (confirmButton != null && !showAction)
        {
            // 修复：ChoiceEvent（听天由命）的翻卡逻辑在 OnConfirmClick 中处理
            if (currentGridState != GridState.ChoiceEvent)
            {
                // 非ChoiceEvent：覆盖监听器为结束回合
                confirmButton.gameObject.SetActive(true);
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() => {
                    eventUI?.SetActive(false);
                    EndTurnCleanup();
                });
            }
            else
            {
                // 修复：ChoiceEvent必须恢复OnConfirmClick监听器
                // 否则之前事件残留的EndTurnCleanup监听器会导致点击直接结束回合，无法翻牌
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(OnConfirmClick);
            }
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

    // 创建孤儿院的两个选择按钮
    void CreateOrphanageButtons()
    {
        if (orphanageButtonPrefab == null || orphanageButtonContainer == null) return;

        // 先清空旧的按钮
        ClearOrphanageButtons();

        // 第一个按钮：捐1000元
        GameObject btn1Obj = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
        btn1Obj.transform.SetParent(orphanageButtonContainer, false);
        dynamicOrphanageOption1 = btn1Obj.GetComponent<Button>();
        Text btn1Text = btn1Obj.GetComponentInChildren<Text>();
        if (btn1Text != null) btn1Text.text = "捐 1000 元";
        dynamicOrphanageOption1.onClick.AddListener(OnOrphanageOption1);

        // 第二个按钮：捐1500元换1命
        GameObject btn2Obj = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
        btn2Obj.transform.SetParent(orphanageButtonContainer, false);
        dynamicOrphanageOption2 = btn2Obj.GetComponent<Button>();
        Text btn2Text = btn2Obj.GetComponentInChildren<Text>();
        if (btn2Text != null) btn2Text.text = "捐 1500 元 (+1生命)";
        dynamicOrphanageOption2.onClick.AddListener(OnOrphanageOption2);
    }


    // 清空孤儿院的按钮
    public void ClearOrphanageButtons()
    {
        // 对象池回收模式：不销毁，只是隐藏并存入池
        if (dynamicOrphanageOption1 != null) { dynamicOrphanageOption1 = null; }
        if (dynamicOrphanageOption2 != null) { dynamicOrphanageOption2 = null; }
        ReturnButtonsToPool(orphanageButtonContainer, orphanageButtonPool);
    }

    void CreateCardEventButtons()
    {
        if (cardEventButtonPrefab == null || cardEventButtonContainer == null) return;
        GameObject btn1Obj = GetPooledButton(cardEventButtonPrefab, cardEventButtonContainer, cardEventButtonPool);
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
        GameObject btn2Obj = GetPooledButton(cardEventButtonPrefab, cardEventButtonContainer, cardEventButtonPool);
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
        if (cardOptionMoney != null) { cardOptionMoney = null; }
        if (cardOptionHp != null) { cardOptionHp = null; }
        ReturnButtonsToPool(cardEventButtonContainer, cardEventButtonPool);
    }

    void CreateYunQiButtons()
    {
        if (yunQiButtonPrefab == null || yunQiButtonContainer == null) return;
        GameObject btn1Obj = GetPooledButton(yunQiButtonPrefab, yunQiButtonContainer, yunQiButtonPool);
        btn1Obj.transform.SetParent(yunQiButtonContainer, false);
        yunQiOptionMoney = btn1Obj.GetComponent<Button>();
        Text btn1Text = btn1Obj.GetComponentInChildren<Text>();
        if (btn1Text != null) btn1Text.text = "获得 1500 元";
        yunQiOptionMoney.onClick.AddListener(OnYunQiOptionMoney);
        GameObject btn2Obj = GetPooledButton(yunQiButtonPrefab, yunQiButtonContainer, yunQiButtonPool);
        btn2Obj.transform.SetParent(yunQiButtonContainer, false);
        yunQiOptionHp = btn2Obj.GetComponent<Button>();
        Text btn2Text = btn2Obj.GetComponentInChildren<Text>();
        if (btn2Text != null) btn2Text.text = "获得 1 条生命";
        yunQiOptionHp.onClick.AddListener(OnYunQiOptionHp);
    }

    void ClearYunQiButtons()
    {
        if (yunQiOptionMoney != null) { yunQiOptionMoney = null; }
        if (yunQiOptionHp != null) { yunQiOptionHp = null; }
        ReturnButtonsToPool(yunQiButtonContainer, yunQiButtonPool);
    }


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
            // ✅ 重置卡牌旋转状态，确保每次翻牌都从正面开始
            if (cardImage != null)
            {
                cardImage.transform.localRotation = Quaternion.identity;
            }
            cardDrawPanel.SetActive(true);
            cardDrawPanel.transform.SetAsLastSibling(); // 强制显示在最上层
            cardNameText.text = "???";
            cardDescText.text = costText + "\n正在翻卡...";
            cardImage.color = Color.gray;
        }
        else
        {
            // 兜底：直接结束回合
            isProcessingMovement = false;
            EndTurnCleanup(); // 回合制：结束回合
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
            cardDrawPanel.SetActive(false);
            eventUI.SetActive(true);
            tileDescText.text = "抽卡超时，请重试！";
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() => {
                eventUI.SetActive(false);
                isProcessingMovement = false;
                EndTurnCleanup(); // 回合制：结束回合
            });
        }
    }

    IEnumerator FanBaDrawCard()
    {
        // 看是否有免伤翻卡buff
        if (playerData.hasNoDamageFlipCard)
        {
            // 一次性生效，使用后自动清空Buff
            playerData.photonView.RPC("RPC_SetNoDamageFlipCard", RpcTarget.All, false);
            // 关闭所有面板，直接结束回合
            cardDrawPanel?.SetActive(false);
            eventUI.SetActive(false);
            EndTurnCleanup();
            yield break;
        }

        yield return null;

        hasDrawnCard = true;
        isProcessingMovement = true;

        ClearCardEventButtons();
        ClearOrphanageButtons();

        bool luckyMode = playerData.buffs.Contains(BuffType.LuckyCard);
        if (luckyMode)
        {
            playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LuckyCard);
            tileDescText.text += "\n（幸运卡生效！）";
        }

        if (eventUI != null) eventUI.SetActive(false);

        //完整的null检查，重置cardImage旋转
        if (cardDrawPanel != null && cardImage != null && cardNameText != null && cardDescText != null)
        {
            cardDrawPanel.SetActive(true);
            cardDrawPanel.transform.SetAsLastSibling();
            cardImage.transform.localRotation = Quaternion.identity; // 【新增】重置旋转
            cardNameText.text = "???";
            cardDescText.text = "已扣除1点生命\n正在翻卡...";
            cardImage.color = Color.gray;
        }
        else
        {
            // 兜底：直接结束回合
            isProcessingMovement = false;
            EndTurnCleanup();
            yield break;
        }

        if (drawCardTimeoutCoroutine != null)
            StopCoroutine(drawCardTimeoutCoroutine);
        drawCardTimeoutCoroutine = StartCoroutine(DrawCardTimeoutCoroutine());

        CardManager.Instance.RequestDrawCard(luckyMode);
    }

    IEnumerator ShowCardResult(CardData card, string costText, bool executeEffect = true)
    {
        if (!photonView.IsMine) yield break;
        if (cardDrawPanel == null || cardImage == null)
        {
            EndTurnCleanup();
            yield break;
        }

        if (drawCardTimeoutCoroutine != null)
        {
            StopCoroutine(drawCardTimeoutCoroutine);
            drawCardTimeoutCoroutine = null;
        }

        // 清理其他UI
        actionButton.gameObject.SetActive(false);
        ClearCardEventButtons();
        ClearOrphanageButtons();

        cardDrawPanel.SetActive(true);
        cardDrawPanel.transform.SetAsLastSibling();

        // ========== 第一步：先出现内容（卡片正面展示） ==========
        // 直接显示卡片的完整信息，让玩家先看到是什么卡
        cardNameText.text = card.cardName;
        cardDescText.text = $"{costText}\n\n{card.description}";
        cardImage.transform.localRotation = Quaternion.identity; // 正面朝上

        // 根据卡片类型设置对应颜色
        Color cardColor = Color.white;
        switch (card.cardType)
        {
            case CardType.Normal: cardColor = new Color(1f, 0.85f, 0.3f); break;  // 金色 - 普通卡
            case CardType.Special: cardColor = new Color(0.3f, 0.7f, 1f); break;   // 蓝色 - 特殊卡
            case CardType.Item: cardColor = new Color(0.85f, 0.35f, 1f); break;    // 紫色 - 道具卡
        }
        cardImage.color = cardColor;

        // 创建"翻卡"按钮，让玩家确认后再进行翻卡动画
        if (cardEventButtonPrefab != null && cardEventButtonContainer != null)
        {
            GameObject flipBtnObj = GetPooledButton(cardEventButtonPrefab, cardEventButtonContainer, cardEventButtonPool);
            Text btnText = flipBtnObj.GetComponentInChildren<Text>();
            if (btnText != null) btnText.text = "翻卡";
            Button flipBtn = flipBtnObj.GetComponent<Button>();
            if (flipBtn != null)
            {
                flipBtn.onClick.RemoveAllListeners();
                // 点击后启动翻卡动画协程（传入闭包变量）
                CardData capturedCard = card;
                string capturedCost = costText;
                bool capturedExecute = executeEffect;
                flipBtn.onClick.AddListener(() =>
                {
                    StartCoroutine(CardFlipCoroutine(capturedCard, capturedCost, capturedExecute));
                });
            }
        }
    }

    /// <summary>
    /// 翻卡动画协程：处理卡片翻转动画 + 执行卡片效果 + 显示确认按钮
    /// </summary>
    IEnumerator CardFlipCoroutine(CardData card, string costText, bool executeEffect)
    {
        if (!photonView.IsMine) yield break;
        if (cardDrawPanel == null || cardImage == null) yield break;

        // 清除翻卡按钮
        ClearCardEventButtons();

        // 重置为背面状态（翻卡动画从背面开始）
        cardNameText.text = "???";
        cardDescText.text = costText + "\n翻卡中...";
        cardImage.color = Color.gray;
        cardImage.transform.localRotation = Quaternion.identity; // 背面朝上

        yield return new WaitForSeconds(0.2f);

        // ========== 翻卡动画（Y轴从0度旋转到180度） ==========
        float flipTime = cardFlipDuration;
        float elapsed = 0f;
        bool revealed = false;

        while (elapsed < flipTime)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / flipTime;

            float rotationY = Mathf.Lerp(0f, 180f, t);
            cardImage.transform.localRotation = Quaternion.Euler(0f, rotationY, 0f);

            // 旋转到50%时揭示卡片内容
            if (!revealed && t >= 0.5f)
            {
                revealed = true;
                cardNameText.text = card.cardName;
                cardDescText.text = card.description;

                // 恢复卡片类型对应的颜色
                Color cardColor = Color.white;
                switch (card.cardType)
                {
                    case CardType.Normal: cardColor = new Color(1f, 0.85f, 0.3f); break;
                    case CardType.Special: cardColor = new Color(0.3f, 0.7f, 1f); break;
                    case CardType.Item: cardColor = new Color(0.85f, 0.35f, 1f); break;
                }
                cardImage.color = cardColor;
            }

            yield return null;
        }

        // 确保最终状态正确
        cardImage.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        yield return new WaitForSeconds(0.5f);

        // ========== 执行卡片效果 ==========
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

        // 更新描述文本，显示抽卡结果和效果
        cardDescText.text = $"{costText}\n\n抽到【{card.cardName}】！\n{effectResult}";

        // 打开 eventUI 显示确认按钮
        if (eventUI != null)
        {
            eventUI.SetActive(true);
            eventUI.transform.SetAsLastSibling();
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(EndTurnCleanup);
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
        }

        RefreshPlayerInfo();
    }

    /// <summary>
    /// 显示骰子红包结果UI
    /// 触发者显示确认按钮控制回合结束，其他玩家显示3秒后自动关闭
    /// </summary>
    public void ShowDiceRedPacketResult(string desc, bool isTrigger)
    {
        if (tileTitleText != null) tileTitleText.text = "骰子红包";
        if (tileDescText != null) tileDescText.text = desc;
        if (eventUI != null)
        {
            eventUI.SetActive(true);
            eventUI.transform.SetAsLastSibling();
        }

        if (isTrigger)
        {
            // 触发者：显示确认按钮，点击后结束回合
            isProcessingMovement = true;
            if (confirmButton != null)
            {
                confirmButton.gameObject.SetActive(true);
                confirmButton.GetComponentInChildren<Text>().text = "确认";
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() =>
                {
                    if (eventUI != null) eventUI.SetActive(false);
                    isProcessingMovement = false;
                    EndTurnCleanup();
                });
            }
        }
        else
        {
            // 非触发者：不显示确认按钮，3秒后自动关闭
            if (confirmButton != null) confirmButton.gameObject.SetActive(false);
            StartCoroutine(AutoCloseDiceRedPacketUI());
        }
    }

    /// <summary>
    /// 非触发者的骰子红包UI自动关闭协程
    /// </summary>
    IEnumerator AutoCloseDiceRedPacketUI()
    {
        yield return new WaitForSeconds(3f);
        if (eventUI != null && eventUI.activeSelf && tileTitleText != null && tileTitleText.text == "骰子红包")
        {
            eventUI.SetActive(false);
        }
    }

    /// <summary>
    /// 显示舍己为人大红包结果UI
    /// 触发者显示确认按钮控制回合结束，其他玩家显示3秒提示
    /// </summary>
    public void ShowSheJiWeiRenResult(string desc, bool isTrigger, int dicePoint, int giveMoney)
    {
        if (tileTitleText != null) tileTitleText.text = "舍己为人大红包";
        if (tileDescText != null) tileDescText.text = desc;
        if (eventUI != null)
        {
            eventUI.SetActive(true);
            eventUI.transform.SetAsLastSibling();
        }

        if (isTrigger)
        {
            // 触发者：显示确认按钮，点击后结束回合
            isProcessingMovement = true;
            if (confirmButton != null)
            {
                confirmButton.gameObject.SetActive(true);
                confirmButton.GetComponentInChildren<Text>().text = "确认";
                confirmButton.onClick.RemoveAllListeners();
                confirmButton.onClick.AddListener(() =>
                {
                    if (eventUI != null) eventUI.SetActive(false);
                    isProcessingMovement = false;
                    EndTurnCleanup();
                });
            }
        }
        else
        {
            // 非触发者：不显示确认按钮，3秒后自动关闭
            if (confirmButton != null) confirmButton.gameObject.SetActive(false);
            StartCoroutine(AutoCloseSheJiWeiRenUI());
        }
    }

    /// <summary>
    /// 非触发者的舍己为人UI自动关闭协程
    /// </summary>
    IEnumerator AutoCloseSheJiWeiRenUI()
    {
        yield return new WaitForSeconds(3f);
        if (eventUI != null && eventUI.activeSelf && tileTitleText != null && tileTitleText.text == "舍己为人大红包")
        {
            eventUI.SetActive(false);
        }
    }

    IEnumerator DrawDestinyCard()
    {
        confirmButton.gameObject.SetActive(false);
        if (destinyDrawPanel != null)
        {
            destinyDrawPanel.SetActive(true);
            if (destinyCardImage != null) destinyCardImage.color = Color.gray;
            if (destinyCardNameText != null) destinyCardNameText.text = "???";
            if (destinyCardDescText != null) destinyCardDescText.text = "命运抉择中...";
        }
        yield return new WaitForSeconds(destinyFlipDuration * 0.5f);
        goToHeavenResult = Random.value < 0.5f;
        if (goToHeavenResult)
        {
            if (destinyCardImage != null) destinyCardImage.color = new Color(0.8f, 0.9f, 1f);
            if (destinyCardNameText != null) destinyCardNameText.text = "天堂之路";
            if (destinyCardDescText != null) destinyCardDescText.text = "你被选中的灵魂将升入天堂！\n步数+1，每回合获得100元";
        }
        else
        {
            if (destinyCardImage != null) destinyCardImage.color = new Color(0.6f, 0.1f, 0.1f);
            if (destinyCardNameText != null) destinyCardNameText.text = "地狱之门";
            if (destinyCardDescText != null) destinyCardDescText.text = "你的灵魂将堕入地狱！\n步数-1，每回合扣除100元";
        }
        yield return new WaitForSeconds(destinyFlipDuration * 0.5f);

        // 修复：确保 destinyDrawPanel 在翻卡完成后被隐藏，eventUI 和确认按钮可见可点击
        if (destinyDrawPanel != null)
            destinyDrawPanel.SetActive(false);
        if (eventUI != null)
        {
            eventUI.SetActive(true);
            eventUI.transform.SetAsLastSibling();
        }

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
        photonView.RPC("RPC_FollowToMap", RpcTarget.All, (int)MapType.Heaven);
    }

    void EnterHell()
    {
        isInHell = true;
        isInHeaven = false;
        if (!playerData.buffs.Contains(BuffType.LifeDeathHell))
            playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.LifeDeathHell);
        SwitchToMap(MapType.Hell, hellNormalWaypoints);
        photonView.RPC("RPC_FollowToMap", RpcTarget.All, (int)MapType.Hell);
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

        // 修复：重新激活 eventUI，确保 confirmButton 和 tileDescText 可见
        // OnConfirmClick 中先关闭了 eventUI，需要在 SwitchToMap 中重新激活
        if (eventUI != null)
        {
            eventUI.SetActive(true);
            eventUI.transform.SetAsLastSibling();
        }
        if (tileTitleText != null) tileTitleText.text = $"已进入{mapName}！";
        if (tileDescText != null) tileDescText.text = $"欢迎来到{mapName}，点击开始探索！";

        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "开始探索";
        // 绑定开始探索的点击事件
        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() => {
            // 1. 隐藏确定按钮
            confirmButton.gameObject.SetActive(false);
            // 2. 隐藏所有事件面板
            eventUI.SetActive(false);
            // 不再启用骰子，直接结束回合
            EndTurnCleanup();
            // 3. 切换回俯视相机
            isSwitchingToTop = true;
            isSwitchingToBack = false;
        });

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

        }
        SwitchMapCamera(MapType.Normal);
        ExecuteGridEffect(targetGridIndex);
        RefreshPlayerInfo();

    }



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



    /// <summary>
    /// 操作按钮点击
    /// </summary>
    void OnActionClick()
    {

        if (isCardEvent && !hasDrawnCard) return;
        if (currentGrid == null) return;

        switch (currentGridState)
        {
            case GridState.Buy:

                if (playerData.ownedPropertyIds.Contains(currentGrid.id))
                {
                    tileDescText.text = "你已经拥有这个地产了！";
                    actionButton.gameObject.SetActive(false);
                    break;
                }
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


                    isTurnEnded = true;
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


                isTurnEnded = true;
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

                        GridData grid = MapManager.Instance.GetGridData(MapType.Normal, propertyId);
                        if (grid != null)
                        {
                            propertyStr.AppendLine($"  • {grid.gridName}");

                        }
                        else
                        {
                            propertyStr.AppendLine($"  • 未知地产（ID:{propertyId}）");
                        }
                    }
                }
            }
            text_Property.text = propertyStr.ToString();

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
            yield break;
        }

        // 抽负面卡
        CardData negativeCard = CardManager.Instance.DrawNegativeCard();
        if (negativeCard != null)
        {
            // 调用翻卡动画，播放翻卡效果
            yield return StartCoroutine(ShowCardResult(negativeCard, "强制抽取负面卡片", true));
        }


        confirmButton.onClick.RemoveAllListeners();
        confirmButton.onClick.AddListener(() => {
            EndTurnCleanup();
        });
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";


        StartCoroutine(AutoEndTurnAfterDelay(3f));
    }


    void HandleStopEvent(out string title, out string desc)
    {
        playerData.photonView.RPC("RPC_SetStopTurns", RpcTarget.All, 1);
        title = "禁足卡";
        desc = "你被禁足，下一回合无法行动！";
        ActionLogManager.Log(playerData.playerName, ActionType.StopTurn,
            "被禁足了，下一回合无法行动！", 0, playerData.photonView.Owner.ActorNumber);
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
        ActionLogManager.Log(playerData.playerName, ActionType.EnterHell,
            "停在了恶魔的盛宴，进入了违规道路！", 0, playerData.photonView.Owner.ActorNumber);
    }



    /// <summary>
    /// 由Dice调用的移动方法
    /// </summary>
    public void StartMoveByDicePoint(int point)
    {

        if (!photonView.IsMine)
        {
            return;
        }

        // 检查是否当前回合
        if (!playerData.IsRoll)
        {

            return;
        }

        // 检查是否已经在移动
        if (isMoving || isProcessingMovement)
        {
            return;
        }

        //清理额外丢骰子效果
        if (playerData.canRollExtraDice)
        {
            playerData.photonView.RPC("RPC_SetCanRollExtraDice", RpcTarget.All, false);
        }



        // 检查路径点是否初始化
        if (waypoints == null || waypoints.Length == 0)
        {

            StartCoroutine(DelayedMove(point, 0.5f));
            return;
        }

        // 开始移动
        MoveByDice(point);
    }

    /// <summary>
    /// 延迟移动，确保路径点初始化
    /// </summary>
    IEnumerator DelayedMove(int steps, float delay)
    {
        yield return new WaitForSeconds(delay);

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
    ///根据骰子点数移动
    /// </summary>
    public void MoveByDice(int stepCount)
    {
        canRollDice = false;
        StartCoroutine(MoveStepByStep(stepCount));
    }

    /// <summary>
    /// 移动协程
    /// </summary>
    public IEnumerator MoveStepByStep(int steps)
    {
        isMoving = true;
        isProcessingMovement = true;

        for (int i = 0; i < steps; i++)
        {
            // 计算下一个点
            currentPoint = (currentPoint + 1) % waypoints.Length;

            if (currentPoint >= waypoints.Length)
            {
                currentPoint = 0;
            }

            Vector3 targetPos = waypoints[currentPoint].position;

            float elapsedTime = 0f;
            Vector3 startPos = transform.position;
            float moveTime = 0.5f;
            while (elapsedTime < moveTime)
            {
                if (transform == null) yield break;
                elapsedTime += Time.deltaTime;
                float t = elapsedTime / moveTime;

                float easedT = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPos, targetPos, easedT);


                if (mainCamera != null)
                {
                    Vector3 targetCamPos = transform.position + topCameraOffset;
                    mainCamera.transform.position = Vector3.Lerp(
                        mainCamera.transform.position,
                        targetCamPos,
                        cameraMoveSpeed * Time.deltaTime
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


            photonView.RPC("RPC_SyncPosition", RpcTarget.Others, targetPos, currentPoint);

            //经过起点的判断
            if (currentPoint == 0 && i != steps - 1)
            {
                playerData.photonView.RPC("RPC_UpdateMoney", RpcTarget.All, playerData.money + 1000);
            }

            yield return new WaitForSeconds(0.1f);
        }

        isMoving = false;
        isProcessingMovement = false;



        // 移动完成后执行格子事件
        ExecuteGridEffect(currentPoint);
        //修复：记录移动到达格子
        if (currentGrid != null)
        {
            ActionLogManager.Log(playerData.playerName, ActionType.Move,
                $"到达了 {currentGrid.gridName}", currentPoint, playerData.photonView.Owner.ActorNumber);
        }

        // 切换到背后视角
        isSwitchingToBack = true;
        isSwitchingToTop = false;


        if (photonView.IsMine)
        {
            // 回合制：等待格子事件UI显示，由玩家点击确认后结束回合
            yield return new WaitForSeconds(0.5f);
        }
    }

    /// <summary>
    /// 初始化玩家位置
    /// </summary>
    /// <summary>
    /// 初始化玩家位置 - 确保所有玩家位置正确
    /// </summary>
    IEnumerator InitPlayerAtFirstGrid()
    {
        yield return null;
        yield return null;

        GameObject wpContainer = GameObject.Find("Waypoints");
        if (wpContainer == null)
        {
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
            yield break;
        }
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
                photonView.RPC("RPC_SyncPosition", RpcTarget.Others, finalPosition, startGridIndex);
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

            yield break;
        }

        // 本地玩家初始化UI
        if (mainCamera == null)
        {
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
    }

    /// <summary>
    /// 确认按钮点击（终极修复：所有场景都不会再切回回合）
    /// </summary>
    void OnConfirmClick()
    {
        if (!photonView.IsMine) return;



        if (!playerData.IsRoll)
        {
            eventUI?.SetActive(false);
            cardDrawPanel?.SetActive(false);
            destinyDrawPanel?.SetActive(false);
            ClearOrphanageButtons();
            ClearCardEventButtons();
            ClearYunQiButtons();
            return;
        }

        if (currentGridState == GridState.PropertyChoice)
        {
            return;
        }
        //修复：处理天堂出口 - 点击确认后执行传送
        if (currentGrid != null && currentGrid.type == GridType.HeavenGate &&
            currentGrid.gridName.Contains("天堂出口"))
        {
            eventUI.SetActive(false);
            //修复：记录离开天堂
            ActionLogManager.Log(playerData.playerName, ActionType.ExitHeaven,
                "完成了天堂试炼，返回普通地图！", 0, playerData.photonView.Owner.ActorNumber);
            StartCoroutine(TeleportToNormalMap(20, "天堂"));
            return;
        }
        //修复：处理地狱出口 - 点击确认后执行传送
        if (currentGrid != null && currentGrid.type == GridType.HellGate &&
            currentGrid.gridName.Contains("地狱出口"))
        {
            eventUI.SetActive(false);
            //修复：记录离开地狱
            ActionLogManager.Log(playerData.playerName, ActionType.ExitHell,
                "逃离了地狱，返回普通地图！", 0, playerData.photonView.Owner.ActorNumber);
            StartCoroutine(TeleportToNormalMap(1, "地狱"));
            return;
        }
        // 处理听天由命事件 - 第一次点击：开始翻牌
        if (currentGridState == GridState.ChoiceEvent && !isDrawingDestiny && !destinyResultReady)
        {
            isDrawingDestiny = true;
            StartCoroutine(DrawDestinyCard());
            return;
        }
        // 处理听天由命事件 - 翻牌完成，点击确认进入天堂/地狱
        if (currentGridState == GridState.ChoiceEvent && destinyResultReady)
        {
            // 修复：添加 null 检查，防止 destinyDrawPanel 未赋值时抛出 NullReferenceException
            destinyDrawPanel?.SetActive(false);
            if (goToHeavenResult)
                EnterHeaven();
            else
                EnterHell();
            // 修复：重置状态，允许玩家在天堂/地狱地图中继续行动
            isProcessingMovement = false;
            isDrawingDestiny = false;
            destinyResultReady = false;
            // 进入天堂/地狱后给玩家一次掷骰机会，不结束回合
            return;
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



        //修复：记录回合结束
        ActionLogManager.Log(playerData.playerName, ActionType.TurnEnd,
            "结束了回合", 0, playerData.photonView.Owner.ActorNumber);
        EndTurnCleanup();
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
        if (!photonView.IsMine) return;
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
            GameObject playerBtn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
                EndTurnCleanup(); // 回合制：结束回合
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
        if (!photonView.IsMine) return;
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
            //修复：使用同步的buffs列表判断（LifeDeathHeaven buff通过RPC同步给所有客户端）
            bool targetInHeaven = target != null && target.buffs != null &&
                target.buffs.Contains(BuffType.LifeDeathHeaven);
            if (!targetInHeaven) continue;

            // 动态生成玩家按钮
            GameObject playerBtn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
            EndTurnCleanup();
        });
        confirmButton.gameObject.SetActive(true);
        confirmButton.GetComponentInChildren<Text>().text = "确认";
    }

    [PunRPC]
    public void RPC_ProcessRandomHome(int dicePoint, PhotonMessageInfo info)
    {
        if (!photonView.IsMine) return;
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
            EndTurnCleanup(); // 回合制：结束回合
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
            if (playerData.baiJinMianKengRemainingTimes <= 0)
            {
                // 次数用完，移除Buff
                playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.BaiJinMianKeng);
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
    // 修复：不再依赖 PlayerData.GetAllPlayers() 查找其他玩家（该玩家在天堂/地狱场景时找不到）
    // 改为直接使用 PhotonNetwork.PlayerListOthers 创建按钮，通过 ActorNumber 发送 RPC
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

        // 使用PhotonNetwork.PlayerListOthers获取除自己外的玩家列表
        Player[] otherPlayers = PhotonNetwork.PlayerListOthers;
        Debug.Log($"[爱我吗事件] 其他玩家数量: {otherPlayers.Length}");
        foreach (Player photonPlayer in otherPlayers)
        {
            // 修复：优先用 PlayerData.playerName，找不到时用 PhotonPlayer.NickName 兜底
            // 目标玩家在天堂/地狱场景时，FindObjectsOfType 在当前场景找不到其 PlayerData
            string displayName = photonPlayer.NickName;
            foreach (var p in PlayerData.GetAllPlayers())
            {
                if (p != null && p.photonView.Owner.ActorNumber == photonPlayer.ActorNumber)
                {
                    displayName = p.playerName; // 找到了就用 PlayerData 中的名字
                    break;
                }
            }

            int targetActorNumber = photonPlayer.ActorNumber;
            GameObject btn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            Text btnText = btn.GetComponentInChildren<Text>();
            btnText.text = $"绑定 {displayName}";
            Button targetBtn = btn.GetComponent<Button>();
            targetBtn.onClick.AddListener(() => {
                SendBindRequest(targetActorNumber);
            });
            Debug.Log($"[爱我吗事件] 创建绑定按钮: {displayName} (ActorNumber: {targetActorNumber})");
        }
    }

    // 给目标玩家发送绑定请求
    // 修复：直接调用 RPC_SetLinkedPlayer 建立双向绑定，绕过有问题的 RPC_ReceiveBindRequest
    // 原 RPC_ReceiveBindRequest 的问题：
    // 1. photonView.IsMine 检查导致只在发起方执行（目标方被过滤）
    // 2. 传入 requesterActorNumber 是发起方自己，导致 linkedPlayerActorNumber = 自己，自己绑定自己
    // RPC_SetLinkedPlayer 逻辑：设置 this.linked = target，并找到 target 设置 target.linked = this
    // 通过 RpcTarget.All 广播后，所有客户端都能正确建立双向绑定
    void SendBindRequest(int targetActorNumber)
    {
        Debug.Log($"[SendBindRequest] 发起绑定: 发起方={playerData.playerName}(Actor={playerData.photonView.Owner.ActorNumber}) → 目标方=Actor={targetActorNumber}");
        playerData.photonView.RPC("RPC_SetLinkedPlayer", RpcTarget.All, targetActorNumber);

        // 显示绑定成功提示
        ShowBindSuccess(targetActorNumber);

        ClearOrphanageButtons();
        eventUI.SetActive(false);
        isProcessingMovement = false;
        EndTurnCleanup();
    }

    // 显示绑定成功提示
    void ShowBindSuccess(int targetActorNumber)
    {
        // 查找目标玩家名字
        string targetName = $"玩家{targetActorNumber}";
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.ActorNumber == targetActorNumber)
            {
                targetName = p.NickName;
                break;
            }
        }
        Debug.Log($"[ShowBindSuccess] 绑定成功: {playerData.playerName} ←→ {targetName}");
        ActionLogManager.Log(playerData.playerName, ActionType.TriggerEvent,
            $"与{targetName}建立了绑定！进入天堂/地狱时对方将跟随", 0, playerData.photonView.Owner.ActorNumber);
    }

    // 打开背包，完全适配你原来的代码
    // 打开背包，完全适配你现在的UI名字！
    public void OpenBackpack()
    {
        // 加载背包面板
        GameObject backpackPrefab = Resources.Load<GameObject>("UI/BackpackPanel");
        if (backpackPrefab == null)
        {
            return;
        }
        GameObject panel = Instantiate(backpackPrefab, transform.root);
        if (panel == null)
        {
            return;
        }

        // 用你现在的名字！ItemCard！不是Content！
        Transform content = panel.transform.Find("ItemCard");
        if (content == null)
        {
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
            GameObject btn1 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
            GameObject btn2 = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            btn2.GetComponentInChildren<Text>().text = "让玩家跳过一次天堂";
            btn2.GetComponent<Button>().onClick.AddListener(() => {
                ClearOrphanageButtons();
                tileDescText.text = "请选择要跳过天堂的玩家：";
                foreach (var target in PlayerData.GetAllPlayers())
                {
                    if (target == null || target.photonView == null || target == playerData) continue;
                    GameObject playerBtn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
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
            GameObject playerBtn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            playerBtn.GetComponentInChildren<Text>().text = $"拉 {target.playerName} 过来";
            playerBtn.GetComponent<Button>().onClick.AddListener(() => {
                // 把目标玩家传送到你当前的位置
                Vector3 tpPos = playerData.transform.position;
                target.photonView.RPC("RPC_TeleportToPosition", RpcTarget.All, tpPos.x, tpPos.y, tpPos.z);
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
            if (target == null || target.photonView == null || target == playerData) continue;
            GameObject playerBtn = GetPooledButton(orphanageButtonPrefab, orphanageButtonContainer, orphanageButtonPool);
            playerBtn.GetComponentInChildren<Text>().text = $"抓 {target.playerName} 回起点";
            playerBtn.GetComponent<Button>().onClick.AddListener(() => {
                // 直接用你PlayerMovement里真实存在的变量来切换，不用什么ChangeMap方法！
                // 使用已有的RPC方法同步传送，确保所有客户端一致
                if (normalWaypoints != null && normalWaypoints.Length > 0)
                {
                    Vector3 startPos = normalWaypoints[0].position;
                    target.photonView.RPC("RPC_YanWangTeleport", RpcTarget.All, startPos.x, startPos.y, startPos.z);
                }
                eventUI.SetActive(false);
                foreach (Transform child in orphanageButtonContainer) Destroy(child.gameObject);
            });
        }
    }


    IEnumerator JumpToNormalGrid21()
    {
        // 等事件UI关掉
        yield return new WaitUntil(() => !eventUI.activeSelf);

        // 切换回普通地图
        SwitchToMap(MapType.Normal, normalWaypoints);

        // 定位到普通地图的21号格子（穷酸事件指定）
        int targetGridId = 21;
        currentPoint = targetGridId;
        if (normalWaypoints != null && normalWaypoints.Length > targetGridId)
        {
            transform.position = normalWaypoints[targetGridId].position;
        }
        playerData.currentGridIndex = targetGridId;

        // 同步位置给其他玩家
        photonView.RPC("RPC_SyncPosition", RpcTarget.Others, transform.position, currentPoint);

        // 执行21号格子的事件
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


    public IEnumerator TransitionToMapEnvironment(
        Material newSkybox,
        Color newFogColor,
        float newFogDensity,
        float duration
    )
    {
        Material oldSkybox = RenderSettings.skybox;
        Color oldFogColor = RenderSettings.fogColor;
        float oldFogDensity = RenderSettings.fogDensity;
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
            if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
            eventUI.SetActive(true);
            tileDescText.text = "抽卡失败，请重试！";
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(EndTurnCleanup);
            return;
        }

        if (!photonView.IsMine) return;

        // 关闭事件UI，清理按钮
        if (eventUI != null) eventUI.SetActive(false);
        ClearCardEventButtons();
        ClearOrphanageButtons();

        StartCoroutine(ShowCardResult(card, "普通翻卡", true));
    }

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
            confirmButton.gameObject.SetActive(true);
            confirmButton.GetComponentInChildren<Text>().text = "确认";
        }
    }
    /// <summary>
    /// 统一的回合结束清理方法
    /// </summary>
    /// <summary>
    /// 事件处理完毕后的清理 - 恢复掷骰能力，让玩家可以继续行动（自由回合制）
    /// </summary>
    void EndTurnCleanup()
    {
        // 停止所有相关协程
        if (drawCardTimeoutCoroutine != null)
        {
            StopCoroutine(drawCardTimeoutCoroutine);
            drawCardTimeoutCoroutine = null;
        }

        if (cardImage != null)
        {
            cardImage.transform.localRotation = Quaternion.identity;
        }
        if (destinyCardImage != null)
        {
            destinyCardImage.transform.localRotation = Quaternion.identity;
        }

        // 关闭所有面板
        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
        if (eventUI != null) eventUI.SetActive(false);

        // 清理所有按钮
        ClearCardEventButtons();
        ClearOrphanageButtons();

        // 重置状态
        canRollDice = true;
        isProcessingMovement = false;
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;

        // 回合制：结束回合，切换到下一个玩家
        ResumeDiceRoll();
    }

    /// <summary>
    /// 恢复掷骰能力 - 事件处理完后调用，让玩家可以继续掷骰子
    /// </summary>
    void ResumeDiceRoll()
    {
        if (!photonView.IsMine) return;

        // 重置状态
        isProcessingMovement = false;
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;

        // 回合制模式：不再恢复掷骰能力，直接结束回合，切换到下一个玩家
        ForceEndTurn();
    }

    /// <summary>
    /// 强制结束回合 - 用于玩家主动结束、监狱、止步等需要切换回合的情况
    /// </summary>
    void ForceEndTurn()
    {
        // 停止所有相关协程
        if (drawCardTimeoutCoroutine != null)
        {
            StopCoroutine(drawCardTimeoutCoroutine);
            drawCardTimeoutCoroutine = null;
        }

        if (cardImage != null)
        {
            cardImage.transform.localRotation = Quaternion.identity;
        }
        if (destinyCardImage != null)
        {
            destinyCardImage.transform.localRotation = Quaternion.identity;
        }

        // 关闭所有面板
        if (cardDrawPanel != null) cardDrawPanel.SetActive(false);
        if (destinyDrawPanel != null) destinyDrawPanel.SetActive(false);
        if (eventUI != null) eventUI.SetActive(false);

        // 清理所有按钮
        ClearCardEventButtons();
        ClearOrphanageButtons();

        // 重置状态
        isProcessingMovement = false;
        isCardEvent = false;
        hasDrawnCard = false;
        isDrawingDestiny = false;
        destinyResultReady = false;
        canRollDice = false;

        // 禁用掷骰按钮
        if (UIManager.Instance != null && UIManager.Instance.rollDiceButton != null)
        {
            UIManager.Instance.rollDiceButton.interactable = false;
        }

        // 结束回合，切换到下一个玩家
        if (NetworkManager.Instance != null) NetworkManager.Instance.NotifyTurnEnd();


    }

    /// <summary>
    /// 【绑定跟随】被调用时，让绑定的玩家跟随进入相同特殊地图（天堂/地狱）
    /// </summary>
    /// <summary>
    /// 【绑定跟随】被调用时，让绑定的玩家跟随进入相同特殊地图（天堂/地狱）
    /// </summary>
    /// <summary>
    /// 【绑定跟随】发起方进入天堂/地狱时，让绑定了他的本地玩家跟随进入
    /// </summary>
    [PunRPC]
    public void RPC_FollowToMap(int mapTypeInt)
    {
        int senderActorNumber = photonView.Owner.ActorNumber;

        // 修复：使用静态 LocalInstance 替代 FindObjectsOfType（跨场景找不到本地玩家）
        // 每个客户端检查自己的本地玩家是否绑定了 sender
        PlayerMovement pm = LocalInstance;
        if (pm == null) return;
        if (pm.playerData == null || pm.playerData.linkedPlayerActorNumber < 0) return;
        if (pm.playerData.linkedPlayerActorNumber != senderActorNumber) return;
        if ((MapType)mapTypeInt == pm.currentMapType) return;

        if ((MapType)mapTypeInt == MapType.Heaven)
        {
            pm.isInHeaven = true;
            pm.isInHell = false;
            if (!pm.playerData.buffs.Contains(BuffType.LifeDeathHeaven))
                pm.playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.LifeDeathHeaven);
            pm.FollowMapSwitchOnly(MapType.Heaven, pm.heavenNormalWaypoints);
        }
        else if ((MapType)mapTypeInt == MapType.Hell)
        {
            pm.isInHell = true;
            pm.isInHeaven = false;
            if (!pm.playerData.buffs.Contains(BuffType.LifeDeathHell))
                pm.playerData.photonView.RPC("RPC_AddBuff", RpcTarget.All, (int)BuffType.LifeDeathHell);
            pm.FollowMapSwitchOnly(MapType.Hell, pm.hellNormalWaypoints);
        }
    }

    /// <summary>
    /// 发起方返回普通地图时，让绑定了他的本地玩家跟随返回
    /// </summary>
    [PunRPC]
    public void RPC_FollowToNormalMap(int targetGridIndex)
    {
        int senderActorNumber = photonView.Owner.ActorNumber;

        // 修复：使用静态 LocalInstance 替代 FindObjectsOfType（跨场景找不到本地玩家）
        PlayerMovement pm = LocalInstance;
        if (pm == null) return;
        if (pm.playerData == null || pm.playerData.linkedPlayerActorNumber < 0) return;
        if (pm.playerData.linkedPlayerActorNumber != senderActorNumber) return;
        if (pm.currentMapType == MapType.Normal) return;

        pm.playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LifeDeathHeaven);
        pm.playerData.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.LifeDeathHell);
        pm.isInHeaven = false;
        pm.isInHell = false;
        MapManager.Instance.SwitchMap(MapType.Normal, pm.currentPoint);
        pm.waypoints = pm.normalWaypoints;
        pm.currentPoint = targetGridIndex;
        if (pm.waypoints != null && pm.waypoints.Length > targetGridIndex)
        {
            pm.transform.position = pm.waypoints[targetGridIndex].position;
            pm.playerData.currentGridIndex = targetGridIndex;
            pm.photonView.RPC("RPC_SyncPosition", RpcTarget.Others, pm.transform.position, targetGridIndex);
        }
        pm.SwitchMapCamera(MapType.Normal);
        pm.RefreshPlayerInfo();
    }

    /// <summary>
    /// 只切换地图和位置，不弹确认按钮，不启用骰子
    /// </summary>
    void FollowMapSwitchOnly(MapType newMapType, Transform[] newWaypoints)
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
        SwitchMapCamera(newMapType);
        RefreshPlayerInfo();
        isSwitchingToTop = true;
        isSwitchingToBack = false;
        // 注意：不显示确认按钮，不启用骰子
    }
} // 类结束