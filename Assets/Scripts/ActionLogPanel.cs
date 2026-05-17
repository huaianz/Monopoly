using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 操作历史记录UI面板 - 支持手动UI引用 + 自动创建两种模式
/// </summary>
public class ActionLogPanel : MonoBehaviour
{
    public static ActionLogPanel Instance;

    [Header("手动UI引用")]
    [Tooltip("主面板")]
    public GameObject logPanel;
    [Tooltip("展开/收起按钮")]
    public Button toggleButton;
    [Tooltip("关闭面板按钮")]
    public Button closeButton;
    [Tooltip("清空记录按钮")]
    public Button clearButton;
    [Tooltip("未读徽标图片")]
    public Image badgeImage;
    [Tooltip("未读数量文字")]
    public Text badgeText;
    [Tooltip("ScrollView的Content物体")]
    public RectTransform contentParent;
    [Tooltip("ScrollView组件")]
    public ScrollRect scrollRect;
    [Tooltip("记录条目预制体")]
    public GameObject logEntryPrefab;

    [Header("预制体中子物体的名称")]
    public string typeTagBgName = "TypeTagBg";
    public string typeTagTextName = "TypeTagText";
    public string timeTextName = "TimeText";
    public string descTextName = "DescText";

    [Header("设置")]
    public int maxVisibleEntries = 50;
    public float entryHeight = 32f;

    // 对象池
    private Queue<GameObject> entryPool = new Queue<GameObject>();
    private List<GameObject> activeEntries = new List<GameObject>();

    // 状态
    private bool isExpanded = false;
    private int unreadCount = 0;
    private bool isAutoCreated = false;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    void Start()
    {
        // 判断是手动UI还是自动创建
        if (logPanel != null && contentParent != null && scrollRect != null)
        {
            // 手动模式：使用Inspector拖入的UI
            Debug.Log("[ActionLogPanel] 使用手动UI引用模式");
            SetupToggleButton();
        }
        else
        {
            // 自动模式：代码动态创建所有UI
            Debug.Log("[ActionLogPanel] 使用自动创建UI模式");
            isAutoCreated = true;
            CreateUIAutomatically();
        }

        // 加载预制体（如果没有手动指定，尝试从Resources加载）
        if (logEntryPrefab == null)
        {
            logEntryPrefab = Resources.Load<GameObject>("Prefabs/LogEntry");
        }

        // 订阅事件
        ActionLogManager.OnActionLogged += OnNewActionLogged;
    }

    void OnDestroy()
    {
        ActionLogManager.OnActionLogged -= OnNewActionLogged;
    }

    #region 手动UI模式设置

    void SetupToggleButton()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveAllListeners();
            toggleButton.onClick.AddListener(TogglePanel);
        }
        // 关闭按钮
        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() => { isExpanded = false; UpdatePanelVisibility(); });
        }
        // 清空按钮
        if (clearButton != null)
        {
            clearButton.onClick.RemoveAllListeners();
            clearButton.onClick.AddListener(ClearAllEntries);
        }
        // 默认收起
        if (logPanel != null)
        {
            logPanel.SetActive(false);
        }
        UpdateBadge();
    }

    #endregion

    #region 自动创建UI模式（备用）

    void CreateUIAutomatically()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[ActionLogPanel] 找不到Canvas，无法创建历史记录面板");
            return;
        }

        // ===== 1. 创建展开/收起按钮 =====
        GameObject toggleBtnObj = new GameObject("ActionLogToggleBtn");
        toggleBtnObj.transform.SetParent(canvas.transform, false);
        RectTransform toggleRect = toggleBtnObj.AddComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(1, 1);
        toggleRect.anchorMax = new Vector2(1, 1);
        toggleRect.pivot = new Vector2(1, 1);
        toggleRect.anchoredPosition = new Vector2(-20, -80);
        toggleRect.sizeDelta = new Vector2(100, 36);
        Image toggleBg = toggleBtnObj.AddComponent<Image>();
        toggleBg.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        toggleButton = toggleBtnObj.AddComponent<Button>();
        toggleButton.onClick.AddListener(TogglePanel);

        // 按钮文字
        GameObject toggleTextObj = new GameObject("Text");
        toggleTextObj.transform.SetParent(toggleBtnObj.transform, false);
        Text toggleText = toggleTextObj.AddComponent<Text>();
        toggleText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        toggleText.fontSize = 14;
        toggleText.color = new Color(0.9f, 0.9f, 0.9f);
        toggleText.alignment = TextAnchor.MiddleCenter;
        toggleText.text = "历史记录";
        RectTransform toggleTextRect = toggleTextObj.GetComponent<RectTransform>();
        toggleTextRect.anchorMin = Vector2.zero;
        toggleTextRect.anchorMax = Vector2.one;
        toggleTextRect.offsetMin = Vector2.zero;
        toggleTextRect.offsetMax = Vector2.zero;

        // 未读徽标
        GameObject badgeObj = new GameObject("UnreadBadge");
        badgeObj.transform.SetParent(toggleBtnObj.transform, false);
        RectTransform badgeRect = badgeObj.AddComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(1, 1);
        badgeRect.anchorMax = new Vector2(1, 1);
        badgeRect.pivot = new Vector2(1, 1);
        badgeRect.anchoredPosition = new Vector2(8, 8);
        badgeRect.sizeDelta = new Vector2(20, 20);
        badgeImage = badgeObj.AddComponent<Image>();
        badgeImage.color = new Color(1f, 0.2f, 0.2f);
        badgeImage.raycastTarget = false;
        badgeText = badgeObj.AddComponent<Text>();
        badgeText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        badgeText.fontSize = 12;
        badgeText.color = Color.white;
        badgeText.alignment = TextAnchor.MiddleCenter;
        badgeText.text = "";
        badgeObj.SetActive(false);

        // ===== 2. 创建主面板 =====
        logPanel = new GameObject("ActionLogPanel");
        logPanel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = logPanel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1, 1);
        panelRect.anchorMax = new Vector2(1, 1);
        panelRect.pivot = new Vector2(1, 1);
        panelRect.anchoredPosition = new Vector2(-20, -125);
        panelRect.sizeDelta = new Vector2(380, 500);
        Image panelBg = logPanel.AddComponent<Image>();
        panelBg.color = new Color(0.08f, 0.08f, 0.08f, 0.92f);
        panelBg.raycastTarget = true;

        // 标题栏
        GameObject titleBar = new GameObject("TitleBar");
        titleBar.transform.SetParent(logPanel.transform, false);
        RectTransform titleBarRect = titleBar.AddComponent<RectTransform>();
        titleBarRect.anchorMin = new Vector2(0, 1);
        titleBarRect.anchorMax = new Vector2(1, 1);
        titleBarRect.pivot = new Vector2(0.5f, 1);
        titleBarRect.anchoredPosition = Vector2.zero;
        titleBarRect.sizeDelta = new Vector2(0, 36);
        Image titleBarBg = titleBar.AddComponent<Image>();
        titleBarBg.color = new Color(0.15f, 0.15f, 0.15f, 0.95f);

        GameObject titleObj = new GameObject("TitleText");
        titleObj.transform.SetParent(titleBar.transform, false);
        Text titleTextComp = titleObj.AddComponent<Text>();
        titleTextComp.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        titleTextComp.fontSize = 15;
        titleTextComp.color = new Color(0.8f, 0.8f, 0.8f);
        titleTextComp.alignment = TextAnchor.MiddleLeft;
        titleTextComp.text = "  操作历史";
        RectTransform titleObjRect = titleObj.GetComponent<RectTransform>();
        titleObjRect.anchorMin = Vector2.zero;
        titleObjRect.anchorMax = Vector2.one;
        titleObjRect.offsetMin = new Vector2(10, 0);
        titleObjRect.offsetMax = new Vector2(-80, 0);

        // 关闭按钮
        GameObject closeBtnObj = new GameObject("CloseBtn");
        closeBtnObj.transform.SetParent(titleBar.transform, false);
        RectTransform closeRect = closeBtnObj.AddComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1, 0.5f);
        closeRect.anchorMax = new Vector2(1, 0.5f);
        closeRect.pivot = new Vector2(1, 0.5f);
        closeRect.anchoredPosition = new Vector2(-10, 0);
        closeRect.sizeDelta = new Vector2(28, 28);
        Text closeText = closeBtnObj.AddComponent<Text>();
        closeText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        closeText.fontSize = 18;
        closeText.color = new Color(0.7f, 0.7f, 0.7f);
        closeText.alignment = TextAnchor.MiddleCenter;
        closeText.text = "x";
        Button closeBtn = closeBtnObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => { isExpanded = false; UpdatePanelVisibility(); });

        // ===== 3. 创建ScrollView =====
        GameObject scrollObj = new GameObject("ScrollView");
        scrollObj.transform.SetParent(logPanel.transform, false);
        RectTransform scrollRectTransform = scrollObj.AddComponent<RectTransform>();
        scrollRectTransform.anchorMin = new Vector2(0, 0);
        scrollRectTransform.anchorMax = new Vector2(1, 1);
        scrollRectTransform.pivot = new Vector2(0.5f, 1);
        scrollRectTransform.anchoredPosition = new Vector2(0, -38);
        scrollRectTransform.sizeDelta = new Vector2(-10, -42);

        scrollRect = scrollObj.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Elastic;
        scrollRect.elasticity = 0.1f;
        scrollRect.scrollSensitivity = 30f;

        Image scrollBg = scrollObj.AddComponent<Image>();
        scrollBg.color = new Color(0.05f, 0.05f, 0.05f, 0.5f);
        scrollObj.AddComponent<Mask>().showMaskGraphic = false;

        // Viewport
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollObj.transform, false);
        RectTransform viewportRect = viewport.AddComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;
        viewport.AddComponent<Mask>().showMaskGraphic = true;
        Image viewportImg = viewport.AddComponent<Image>();
        viewportImg.color = new Color(0.05f, 0.05f, 0.05f, 0.3f);
        scrollRect.viewport = viewportRect;

        // Content
        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        contentParent = content.GetComponent<RectTransform>();
        if (contentParent == null) contentParent = content.AddComponent<RectTransform>();
        contentParent.anchorMin = new Vector2(0, 1);
        contentParent.anchorMax = new Vector2(1, 1);
        contentParent.pivot = new Vector2(0.5f, 1);
        contentParent.anchoredPosition = Vector2.zero;
        contentParent.sizeDelta = new Vector2(0, 0);
        scrollRect.content = contentParent;

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(6, 6, 4, 4);
        vlg.spacing = 2;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 默认收起
        logPanel.SetActive(false);

        Debug.Log("[ActionLogPanel] 自动创建UI完成");
    }

    #endregion

    #region 记录条目管理

    void OnNewActionLogged(ActionLogEntry entry)
    {
        if (entry == null)
        {
            foreach (var e in activeEntries)
            {
                RecycleEntry(e);
            }
            activeEntries.Clear();
            return;
        }

        CreateLogEntry(entry);

        if (!isExpanded)
        {
            unreadCount++;
            UpdateBadge();
        }

        if (isExpanded && scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    void CreateLogEntry(ActionLogEntry entry)
    {
        if (contentParent == null) return;

        GameObject item;
        if (entryPool.Count > 0)
        {
            item = entryPool.Dequeue();
            item.SetActive(true);
        }
        else if (logEntryPrefab != null)
        {
            item = Instantiate(logEntryPrefab, contentParent, false);
        }
        else
        {
            item = CreateEntryFromCode();
        }

        item.transform.SetParent(contentParent, false);
        item.transform.SetAsFirstSibling();

        // 更新条目内容（通过名称查找子物体）
        UpdateEntryContent(item, entry);

        activeEntries.Insert(0, item);

        if (activeEntries.Count > maxVisibleEntries)
        {
            GameObject old = activeEntries[activeEntries.Count - 1];
            activeEntries.RemoveAt(activeEntries.Count - 1);
            RecycleEntry(old);
        }
    }

    /// <summary>
    /// 通过名称查找子物体并更新内容 - 适配手动UI和代码创建
    /// </summary>
    void UpdateEntryContent(GameObject item, ActionLogEntry entry)
    {
        // 查找TypeTagBg（Image）
        Transform typeTagBg = item.transform.Find(typeTagBgName);
        if (typeTagBg != null)
        {
            Image tagBg = typeTagBg.GetComponent<Image>();
            if (tagBg != null) tagBg.color = ActionLogManager.GetActionColor(entry.actionType);
        }

        // 查找TypeTagText
        Transform typeTagText = item.transform.Find(typeTagTextName);
        if (typeTagText != null)
        {
            Text tagTxt = typeTagText.GetComponent<Text>();
            if (tagTxt != null) tagTxt.text = ActionLogManager.GetActionTypeName(entry.actionType);
        }
        // 如果没有单独的Text，尝试在Bg上找
        else if (typeTagBg != null)
        {
            Text tagTxt = typeTagBg.GetComponentInChildren<Text>();
            if (tagTxt != null) tagTxt.text = ActionLogManager.GetActionTypeName(entry.actionType);
        }

        // 查找TimeText
        Transform timeText = item.transform.Find(timeTextName);
        if (timeText != null)
        {
            Text tt = timeText.GetComponent<Text>();
            if (tt != null) tt.text = entry.timestamp;
        }

        // 查找DescText
        Transform descText = item.transform.Find(descTextName);
        if (descText != null)
        {
            Text dt = descText.GetComponent<Text>();
            if (dt != null)
            {
                string prefix = entry.playerName != "系统" ? $"<b>{entry.playerName}</b> " : "";
                dt.text = prefix + entry.description;
            }
        }
    }

    /// <summary>
    /// 代码创建条目（没有预制体时）
    /// </summary>
    GameObject CreateEntryFromCode()
    {
        GameObject item = new GameObject("LogEntry");
        RectTransform itemRect = item.AddComponent<RectTransform>();
        itemRect.sizeDelta = new Vector2(0, entryHeight);
        LayoutElement le = item.AddComponent<LayoutElement>();
        le.preferredHeight = entryHeight;

        // 类型标签
        GameObject tagObj = new GameObject(typeTagBgName);
        tagObj.transform.SetParent(item.transform, false);
        RectTransform tagRect = tagObj.AddComponent<RectTransform>();
        tagRect.anchorMin = new Vector2(0, 0.5f);
        tagRect.anchorMax = new Vector2(0, 0.5f);
        tagRect.pivot = new Vector2(0, 0.5f);
        tagRect.anchoredPosition = new Vector2(4, 0);
        tagRect.sizeDelta = new Vector2(42, 22);
        Image tagBg = tagObj.AddComponent<Image>();
        tagBg.color = Color.gray;
        tagBg.raycastTarget = false;

        // 类型文字
        GameObject tagTextObj = new GameObject(typeTagTextName);
        tagTextObj.transform.SetParent(tagObj.transform, false);
        Text tagText = tagTextObj.AddComponent<Text>();
        tagText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        tagText.fontSize = 10;
        tagText.color = Color.white;
        tagText.alignment = TextAnchor.MiddleCenter;
        tagText.raycastTarget = false;
        RectTransform tagTextRect = tagTextObj.GetComponent<RectTransform>();
        tagTextRect.anchorMin = Vector2.zero;
        tagTextRect.anchorMax = Vector2.one;
        tagTextRect.offsetMin = Vector2.zero;
        tagTextRect.offsetMax = Vector2.zero;

        // 时间
        GameObject timeObj = new GameObject(timeTextName);
        timeObj.transform.SetParent(item.transform, false);
        RectTransform timeRect = timeObj.AddComponent<RectTransform>();
        timeRect.anchorMin = new Vector2(0, 0.5f);
        timeRect.anchorMax = new Vector2(0, 0.5f);
        timeRect.pivot = new Vector2(0, 0.5f);
        timeRect.anchoredPosition = new Vector2(50, 6);
        timeRect.sizeDelta = new Vector2(56, 14);
        Text timeText = timeObj.AddComponent<Text>();
        timeText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        timeText.fontSize = 9;
        timeText.color = new Color(0.5f, 0.5f, 0.5f);
        timeText.alignment = TextAnchor.MiddleLeft;
        timeText.raycastTarget = false;

        // 描述
        GameObject descObj = new GameObject(descTextName);
        descObj.transform.SetParent(item.transform, false);
        RectTransform descRect = descObj.AddComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0, 0.5f);
        descRect.anchorMax = new Vector2(1, 0.5f);
        descRect.pivot = new Vector2(0, 0.5f);
        descRect.anchoredPosition = new Vector2(50, -8);
        descRect.sizeDelta = new Vector2(-58, 14);
        Text descText = descObj.AddComponent<Text>();
        descText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        descText.fontSize = 11;
        descText.color = new Color(0.85f, 0.85f, 0.85f);
        descText.alignment = TextAnchor.MiddleLeft;
        descText.raycastTarget = false;

        return item;
    }

    void RecycleEntry(GameObject entry)
    {
        if (entry == null) return;
        entry.SetActive(false);
        entry.transform.SetParent(null);
        entryPool.Enqueue(entry);
    }

    #endregion

    #region 面板控制

    void TogglePanel()
    {
        isExpanded = !isExpanded;
        if (isExpanded)
        {
            unreadCount = 0;
            UpdateBadge();
        }
        UpdatePanelVisibility();
    }

    void UpdatePanelVisibility()
    {
        if (logPanel != null)
        {
            logPanel.SetActive(isExpanded);
        }

        if (isExpanded && scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    void UpdateBadge()
    {
        if (badgeImage != null)
        {
            badgeImage.gameObject.SetActive(unreadCount > 0);
        }
        if (badgeText != null)
        {
            badgeText.text = unreadCount > 99 ? "99+" : unreadCount.ToString();
        }
    }

    /// <summary>
    /// 清空所有记录条目（供ClearBtn调用）
    /// </summary>
    void ClearAllEntries()
    {
        foreach (var e in activeEntries)
        {
            RecycleEntry(e);
        }
        activeEntries.Clear();
        ActionLogManager.Instance?.ClearHistory();
        unreadCount = 0;
        UpdateBadge();
    }

    #endregion
}