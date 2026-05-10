using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
/// <summary>
/// UI管理器 - 处理所有UI交互（已优化背包UI性能与动画）
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance;
    public Text currentTurnText;
    public Button rollDiceButton;
    public GameObject backpackPanel;
    public GameObject cardItemPrefab;
    public Transform cardListParent;

    [Header("回合数显示")]
    public GameObject roundPanel;
    public Text roundNumberText;  // 回合数显示文本
    // 玩家总览面板的开关相关
    public GameObject playerOverviewPanel;
    public Button overviewToggleBtn;
    private bool isOverviewOpen = false;
    // 新增：卡牌UI对象池，复用元素减少GC
    private Queue<GameObject> cardItemPool = new Queue<GameObject>();

    public GameObject BGMPanel;


    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }
    void Start()
    {
        rollDiceButton.onClick.AddListener(OnRollDiceClick);

       
        // ========== 修改：只检查roundNumberText是否已挂载 ==========
        if (roundNumberText != null)
        {
            Debug.Log("[UIManager] 使用Inspector手动挂载的Text");
            RefreshRoundUI();
        }
        else
        {
            // 自动初始化（会自动创建RoundPanel和Text）
            InitRoundNumberUI();
        }
        // 自动绑定背包相关UI元素，无需手动在Inspector赋值
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas != null)
        {
            // 自动查找并绑定背包面板
            if (backpackPanel == null)
            {
                backpackPanel = canvas.transform.Find("BackpackPanel")?.gameObject;
                if (backpackPanel != null)
                {
                    backpackPanel.SetActive(false); // 默认隐藏背包面板
                    Debug.Log("[UIManager] 自动绑定背包面板完成");
                }
            }
            // 自动查找并绑定背包按钮，绑定点击事件
            Transform backpackBtnTransform = canvas.transform.Find("BackpackButton");
            if (backpackBtnTransform != null)
            {
                Button backpackBtn = backpackBtnTransform.GetComponent<Button>();
                if (backpackBtn != null)
                {
                    backpackBtn.onClick.AddListener(ToggleBackpackPanel);
                    Debug.Log("[UIManager] 自动绑定背包按钮完成，点击可打开/关闭背包");
                }
            }
            // 自动查找卡片列表的父容器
            if (backpackPanel != null && cardListParent == null)
            {
                cardListParent = backpackPanel.transform.Find("CardListParent");
                if (cardListParent != null)
                {
                    Debug.Log("[UIManager] 自动绑定卡片列表容器完成");
                }
            }
        }
        // 自动加载卡片项预制体
        if (cardItemPrefab == null)
        {
            cardItemPrefab = Resources.Load<GameObject>("UI/CardItem");
            if (cardItemPrefab != null)
            {
                Debug.Log("[UIManager] 自动加载卡片项预制体完成");
            }
            else
            {
                Debug.LogWarning("[UIManager] 未找到UI/CardItem预制体，请确保预制体放在Resources/UI目录下");
            }
        }

        // 初始化回合数UI
        InitRoundNumberUI();

        // 初始化玩家总览面板
        InitPlayerOverviewPanel();
    }

    /// <summary>
    /// 初始化回合数UI（挂载到RoundPanel下）
    /// </summary>
    void InitRoundNumberUI()
    {

        if (roundNumberText != null)
        {
            Debug.Log("[UIManager] roundNumberText已存在，跳过创建");
            RefreshRoundUI();
            return;
        }

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        // ========== 1. 先查找或创建 RoundPanel ==========
        Transform roundPanelTransform = canvas.transform.Find("RoundPanel");
        if (roundPanelTransform != null)
        {
            roundPanel = roundPanelTransform.gameObject;
            Debug.Log("[UIManager] 找到已有的RoundPanel");
        }
        else
        {
            // 自动创建 RoundPanel
            GameObject panelObj = new GameObject("RoundPanel");
            panelObj.transform.SetParent(canvas.transform, false);

            // 设置Panel的RectTransform（左下角）
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 0);
            panelRect.anchorMax = new Vector2(0, 0);
            panelRect.pivot = new Vector2(0, 0);
            panelRect.anchoredPosition = new Vector2(20, 20);
            panelRect.sizeDelta = new Vector2(200, 60);

            // 可选：添加背景图片
            Image bgImage = panelObj.AddComponent<Image>();
            bgImage.color = new Color(0, 0, 0, 0.5f); // 半透明黑色背景

            roundPanel = panelObj;
            Debug.Log("[UIManager] 自动创建RoundPanel完成");
        }

        // ========== 2. 在 RoundPanel 下创建 RoundNumberText ==========
        roundNumberText = roundPanel.transform.Find("RoundNumberText")?.GetComponent<Text>();

        if (roundNumberText == null)
        {
            GameObject roundObj = new GameObject("RoundNumberText");
            // ✅ 关键：父节点设置为 roundPanel.transform，而不是 canvas.transform
            roundObj.transform.SetParent(roundPanel.transform, false);

            // 设置Text的RectTransform（在Panel内居中）
            RectTransform rect = roundObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            // 添加Text组件
            roundNumberText = roundObj.AddComponent<Text>();
            roundNumberText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            roundNumberText.fontSize = 24;
            roundNumberText.color = Color.white;
            roundNumberText.alignment = TextAnchor.MiddleCenter;
            roundNumberText.text = "第 1 回合";

            // 添加阴影效果
            Shadow shadow = roundObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.5f);
            shadow.effectDistance = new Vector2(2, -2);

            Debug.Log("[UIManager] 回合数Text已创建并挂载到RoundPanel下");
        }

        // 初始化显示
        RefreshRoundUI();
    }

    /// <summary>
    /// 刷新回合数UI
    /// </summary>
    public void RefreshRoundUI()
    {
        if (roundNumberText == null || NetworkManager.Instance == null)
            return;

        int currentRound = NetworkManager.Instance.totalRound + 1;  // 从1开始显示
        int maxRound = NetworkManager.Instance.WIN_MAX_ROUND;
        roundNumberText.text = $"第 {currentRound} / {maxRound} 回合";
    }

    /// <summary>
    /// 刷新回合UI
    /// </summary>
    public void RefreshTurnUI(int actorNumber)
    {
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer != null)
        {
            bool isMyTurn = (localPlayer.photonView.Owner.ActorNumber == actorNumber);
            if (isMyTurn)
            {
                currentTurnText.text = $"✅ 你的回合 - 请掷骰子";
                rollDiceButton.interactable = true;
                Debug.Log($"[RefreshTurnUI] 设置 {localPlayer.playerName} 的回合，可以掷骰子");
            }
            else
            {
                // 显示是哪个玩家的回合
                string turnPlayerName = "未知玩家";
                foreach (var player in PhotonNetwork.PlayerList)
                {
                    if (player.ActorNumber == actorNumber)
                    {
                        turnPlayerName = player.NickName;
                        break;
                    }
                }
                currentTurnText.text = $"⏳ 等待玩家 {turnPlayerName}...";
                rollDiceButton.interactable = false;
                Debug.Log($"[RefreshTurnUI] 设置 {localPlayer.playerName} 等待 {turnPlayerName} 的回合");
            }
        }
        else
        {
            currentTurnText.text = "⏳ 等待其他玩家...";
            rollDiceButton.interactable = false;
            Debug.LogWarning("[RefreshTurnUI] 无法获取本地玩家");
        }
    }
    /// <summary>
    /// 掷骰子按钮点击
    /// </summary>
    public void OnRollDiceClick()
    {
        if (Dice.Instance != null)
        {
            Dice.Instance.RollDice();
        }
    }
    /// <summary>
    /// 切换背包面板（已优化：添加淡入淡出过渡动画）
    /// </summary>
    public void ToggleBackpackPanel()
    {
        bool isActive = !backpackPanel.activeSelf;
        if (isActive)
        {
            backpackPanel.SetActive(true);
            UpdatePlayerBackpack();
            // 淡入动画
            CanvasGroup group = backpackPanel.GetComponent<CanvasGroup>();
            if (group == null) group = backpackPanel.AddComponent<CanvasGroup>();
            StartCoroutine(FadeIn(group, 0.3f));
        }
        else
        {
            // 淡出动画
            CanvasGroup group = backpackPanel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                StartCoroutine(FadeOut(group, 0.3f, () => {
                    backpackPanel.SetActive(false);
                }));
            }
            else
            {
                backpackPanel.SetActive(false);
            }
        }
    }
    /// <summary>
    /// 关闭背包面板
    /// </summary>
    public void CloseBackpack()
    {
        CanvasGroup group = backpackPanel.GetComponent<CanvasGroup>();
        if (group != null)
        {
            StartCoroutine(FadeOut(group, 0.3f, () => {
                backpackPanel.SetActive(false);
            }));
        }
        else
        {
            backpackPanel.SetActive(false);
        }
    }
    /// <summary>
    /// 更新玩家背包UI（已优化：对象池复用，减少GC）
    /// </summary>
    public void UpdatePlayerBackpack()
    {
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null) return;

        // 1. 先把所有现有元素回收到对象池，而不是销毁
        foreach (Transform child in cardListParent)
        {
            GameObject item = child.gameObject;
            item.SetActive(false);
            cardItemPool.Enqueue(item);
        }

        // 2. 生成新的卡牌UI，优先从池里取
        for (int i = 0; i < localPlayer.playerBackpack.Count; i++)
        {
            CardData card = localPlayer.playerBackpack[i];
            GameObject item;
            if (cardItemPool.Count > 0)
            {
                item = cardItemPool.Dequeue();
                item.SetActive(true);
            }
            else
            {
                item = Instantiate(cardItemPrefab, cardListParent);
            }

            // 更新UI内容
            Text nameText = item.GetComponentInChildren<Text>();
            if (nameText != null)
            {
                nameText.text = card.cardName;
                // 关闭Text的Raycast Target，减少射线检测开销
                nameText.raycastTarget = false;
            }

            Button useButton = item.GetComponentInChildren<Button>();
            if (useButton != null)
            {
                useButton.onClick.RemoveAllListeners();
                int tempIndex = i;
                useButton.onClick.AddListener(() => { localPlayer.UseCard(tempIndex); });
            }
        }
    }

    // 淡入动画协程
    private IEnumerator FadeIn(CanvasGroup group, float duration)
    {
        group.alpha = 0;
        float timer = 0;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            group.alpha = Mathf.Lerp(0, 1, timer / duration);
            yield return null;
        }
        group.alpha = 1;
    }

    // 淡出动画协程
    private IEnumerator FadeOut(CanvasGroup group, float duration, Action onComplete)
    {
        group.alpha = 1;
        float timer = 0;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            group.alpha = Mathf.Lerp(1, 0, timer / duration);
            yield return null;
        }
        group.alpha = 0;
        onComplete?.Invoke();
    }

    /// <summary>
    /// 刷新玩家信息UI（供其他模块调用）
    /// </summary>
    public void RefreshPlayerInfo(PlayerData player)
    {
        // ✅ 核心修复：先加两层空判断，为null直接返回，不会再报错
        if (player == null || player.photonView == null)
            return;

        // 如果是本地玩家，同步更新他的PlayerMovement的UI
        if (player.photonView.IsMine)
        {
            var movement = player.GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.RefreshPlayerInfo();
            }
        }
    }
    /// <summary>
    /// 更新背包UI（供PlayerData同步调用）
    /// </summary>
    public void UpdatePlayerBackpackUI(PlayerData player)
    {
        if (player.photonView.IsMine && backpackPanel.activeSelf)
        {
            UpdatePlayerBackpack();
        }
    }
    /// <summary>
    /// 显示游戏胜利的UI弹窗
    /// </summary>
    public void ShowGameOverWin(string winnerName)
    {
        // 复用你现有的事件弹窗，不用加新的UI
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer != null)
        {
            PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
            if (movement != null && movement.eventUI != null)
            {
                // 设置胜利的标题和描述
                movement.tileTitleText.text = "🎉 游戏结束！";
                movement.tileDescText.text = $"恭喜 {winnerName} 获得了胜利！";
                // 显示弹窗，隐藏多余的按钮
                movement.eventUI.SetActive(true);
                movement.confirmButton.gameObject.SetActive(true);
                movement.ClearOrphanageButtons(); // 清空旧的选择按钮
                // 把确认按钮改成返回大厅
                movement.confirmButton.onClick.RemoveAllListeners();
                movement.confirmButton.onClick.AddListener(() => {
                    // 退出房间，回到大厅
                    if (PhotonNetwork.InRoom)
                    {
                        PhotonNetwork.LeaveRoom();
                        // 加载大厅场景，你如果大厅场景名不一样，改一下这里就行
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby");
                    }
                });
                // 改按钮的文字
                movement.confirmButton.GetComponentInChildren<Text>().text = "返回大厅";
            }
        }
    }


    void InitPlayerOverviewPanel()
    {
        Canvas canvas = FindObjectOfType<Canvas>();

        // ========== 1. 先初始化独立的开关按钮（永远显示，不会隐藏） ==========
        // 先在场景里找你有没有手动放好按钮
        overviewToggleBtn = canvas.transform.Find("OverviewToggleBtn")?.GetComponent<Button>();
        if (overviewToggleBtn == null)
        {
            // 场景里没有的话，自动加载按钮预制体，生成一个小按钮
            GameObject btnPrefab = Resources.Load<GameObject>("UI/OverviewToggleBtn");
            if (btnPrefab != null)
            {
                GameObject btnObj = Instantiate(btnPrefab, canvas.transform);
                // 按钮固定在屏幕最右上角，很小一个，不挡视野
                RectTransform rect = btnObj.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
                rect.pivot = new Vector2(1, 1);
                rect.anchoredPosition = new Vector2(-10, -10);
                overviewToggleBtn = btnObj.GetComponent<Button>();
            }
        }

        // ========== 2. 初始化总览面板（这个是可以开关的） ==========
        // 先在场景里找你有没有手动放好面板
        playerOverviewPanel = canvas.transform.Find("PlayerOverviewPanel")?.gameObject;
        if (playerOverviewPanel == null)
        {
            // 场景里没有的话，自动加载预制体生成
            GameObject overviewPrefab = Resources.Load<GameObject>("UI/PlayerOverviewPanel");
            if (overviewPrefab == null)
            {
                Debug.LogError("玩家总览面板预制体未找到！");
                return;
            }
            playerOverviewPanel = Instantiate(overviewPrefab, canvas.transform);
            // 面板放在按钮的正下方，对齐右上角
            RectTransform rect = playerOverviewPanel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-10, -50);
        }

        // ========== 3. 绑定按钮的点击事件 ==========
        if (overviewToggleBtn != null)
        {
            overviewToggleBtn.onClick.AddListener(ToggleOverviewPanel);
        }

        // ========== 4. 加载所有玩家的信息条目 ==========
        Transform content = playerOverviewPanel.transform.Find("ScrollView/Viewport/PlayerListContent");
        if (content == null) content = playerOverviewPanel.transform.Find("PlayerListContent");
        if (content == null)
        {
            Debug.LogError("没找到PlayerListContent！");
            return;
        }

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Destroy(content.GetChild(i).gameObject);
        }

        GameObject itemPrefab = Resources.Load<GameObject>("UI/PlayerInfoItem");
        if (itemPrefab == null)
        {
            Debug.LogError("玩家条目预制体未找到！");
            return;
        }

        //foreach (var player in PlayerData.GetAllPlayers())
        //{
        //    GameObject itemObj = Instantiate(itemPrefab, content);
        //    PlayerInfoItem item = itemObj.GetComponent<PlayerInfoItem>();
        //    item.Init(player);
        //}

        // 修复：初始状态默认隐藏总览面板，只显示按钮，点击才会打开
        playerOverviewPanel.SetActive(false);
        isOverviewOpen = false;
        if (overviewToggleBtn != null)
        {
            Text btnText = overviewToggleBtn.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.text = "玩家信息";
            }
        }
    }

    /// <summary>
    /// 切换总览面板的开关，按钮永远不会隐藏！
    /// </summary>
    public void ToggleOverviewPanel()
    {
        isOverviewOpen = !isOverviewOpen;
        // 只切换总览面板的显示，按钮一直显示！
        playerOverviewPanel.SetActive(isOverviewOpen);

        // 新增下面这段代码（打开面板时强制刷新所有玩家数据）
        if (isOverviewOpen)
        {
            // 找到所有玩家信息Item，刷新它们的数据
            PlayerInfoItem[] items = playerOverviewPanel.GetComponentsInChildren<PlayerInfoItem>(true);
            foreach (var item in items)
            {
                if (item != null && item.targetPlayer != null)
                {
                    item.RefreshInfo();
                }
            }
        }

        // 切换按钮的文字，告诉你当前状态
        if (overviewToggleBtn != null)
        {
            Text btnText = overviewToggleBtn.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.text = isOverviewOpen ? "隐藏" : "玩家信息";
            }
        }
    }


    // 把原来的注释删掉，启用这个方法
    public void AddPlayerInfoItem(PlayerData player)
    {
        if (playerOverviewPanel == null) return;
        // 找到列表的Content
        Transform content = playerOverviewPanel.transform.Find("ScrollView/Viewport/PlayerListContent");
        if (content == null) content = playerOverviewPanel.transform.Find("PlayerListContent");
        if (content == null) return;
        // 加载条目预制体，添加进去
        GameObject itemPrefab = Resources.Load<GameObject>("UI/PlayerInfoItem");
        if (itemPrefab == null) return;
        GameObject itemObj = Instantiate(itemPrefab, content);
        PlayerInfoItem item = itemObj.GetComponent<PlayerInfoItem>();
        item.Init(player);
    }

    /// <summary>
    /// 刷新所有玩家的信息面板
    /// </summary>
    public void RefreshAllPlayerInfo()
    {
        var allPlayers = PlayerData.GetAllPlayers();
        if (allPlayers == null) return;

        foreach (var player in PlayerData.GetAllPlayers())
        {
            RefreshPlayerInfo(player);
        }
    }

    /// <summary>
    /// 刷新所有地产格子的视觉UI
    /// </summary>
    public void RefreshAllPropertyGridUI()
    {
        // 遍历所有玩家的地产，更新格子的颜色/标记
        foreach (var player in PlayerData.GetAllPlayers())
        {
            foreach (int propertyId in player.ownedPropertyIds)
            {
                // 找到对应的格子对象，更新其视觉效果
                GridData grid = MapManager.Instance.GetGridData(MapType.Normal, propertyId);
                if (grid != null)
                {
                    // ✅ 这里添加你的格子UI更新逻辑，比如：
                    // 1. 找到格子的GameObject，修改其材质颜色为玩家的颜色
                    // 2. 显示所有者名称标签
                    // 示例：
                    // GameObject gridObj = GameObject.Find($"Grid_{propertyId}");
                    // if (gridObj != null)
                    // {
                    //     Renderer renderer = gridObj.GetComponent<Renderer>();
                    //     renderer.material.color = player.playerColor; // 你需要给PlayerData加个playerColor字段
                    // }
                }
            }
        }
    }

    // 点击按钮：打开/关闭面板
    public void TogglePanel()
    {
        BGMPanel.SetActive(!BGMPanel.activeSelf);
    }

    // 点击按钮：退出游戏
    public void QuitGame()
    {
        // 编辑器模式下停止播放，打包后直接退出应用
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}