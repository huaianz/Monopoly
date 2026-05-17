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


        if (roundNumberText != null)
        {
            Debug.Log("[UIManager] 使用Inspector手动挂载的Text");
            RefreshRoundUI();
        }
        else
        {
            InitRoundNumberUI();
        }
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas != null)
        {
            if (backpackPanel == null)
            {
                backpackPanel = canvas.transform.Find("BackpackPanel")?.gameObject;
                if (backpackPanel != null)
                {
                    backpackPanel.SetActive(false);
                    Debug.Log("[UIManager] 自动绑定背包面板完成");
                }
            }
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

            if (backpackPanel != null && cardListParent == null)
            {
                cardListParent = backpackPanel.transform.Find("CardListParent");

            }
        }
        // 自动加载卡片项预制体
        if (cardItemPrefab == null)
        {
            cardItemPrefab = Resources.Load<GameObject>("UI/CardItem");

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
            RefreshRoundUI();
            return;
        }

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;

        Transform roundPanelTransform = canvas.transform.Find("RoundPanel");
        if (roundPanelTransform != null)
        {
            roundPanel = roundPanelTransform.gameObject;
        }
        else
        {

            GameObject panelObj = new GameObject("RoundPanel");
            panelObj.transform.SetParent(canvas.transform, false);

            // 设置Panel的RectTransform（左下角）
            RectTransform panelRect = panelObj.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 0);
            panelRect.anchorMax = new Vector2(0, 0);
            panelRect.pivot = new Vector2(0, 0);
            panelRect.anchoredPosition = new Vector2(20, 20);
            panelRect.sizeDelta = new Vector2(200, 60);


            Image bgImage = panelObj.AddComponent<Image>();
            bgImage.color = new Color(0, 0, 0, 0.5f); // 半透明黑色背景

            roundPanel = panelObj;
            Debug.Log("[UIManager] 自动创建RoundPanel完成");
        }

        roundNumberText = roundPanel.transform.Find("RoundNumberText")?.GetComponent<Text>();

        if (roundNumberText == null)
        {
            GameObject roundObj = new GameObject("RoundNumberText");
            roundObj.transform.SetParent(roundPanel.transform, false);

            RectTransform rect = roundObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 1);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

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
        //修复：添加空引用保护，防止currentTurnText或rollDiceButton未赋值时崩溃
        if (currentTurnText == null)
        {
            Debug.LogWarning("[UIManager] currentTurnText未赋值，回合UI无法更新");
            return;
        }
        if (rollDiceButton == null)
        {
            Debug.LogWarning("[UIManager] rollDiceButton未赋值，骰子按钮状态无法更新");
        }

        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer != null)
        {
            bool isMyTurn = (localPlayer.photonView.Owner.ActorNumber == actorNumber);
            // 双重验证 - 同时检查NetworkManager的状态
            bool isActuallyMyTurn = isMyTurn && NetworkManager.Instance.IsCurrentTurnPlayer(actorNumber);

            if (isActuallyMyTurn)
            {
                currentTurnText.text = $"你的回合 - 请掷骰子";
                if (rollDiceButton != null) rollDiceButton.interactable = true;
                Debug.Log("[UIManager] 骰子按钮已启用");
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
                currentTurnText.text = $"等待玩家 {turnPlayerName}...";
                if (rollDiceButton != null) rollDiceButton.interactable = false;
                Debug.Log("[UIManager] 骰子按钮已禁用");
            }
        }
        else
        {
            currentTurnText.text = "等待其他玩家...";
            if (rollDiceButton != null) rollDiceButton.interactable = false;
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
        // 检查是否当前回合玩家，非自己回合不能打开背包
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer != null && localPlayer.photonView != null
            && !NetworkManager.Instance.IsCurrentTurnPlayer(localPlayer.photonView.Owner.ActorNumber))
        {
            Debug.Log("[UIManager] 不是你的回合，无法打开背包！");
            return;
        }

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
        if (player == null || player.photonView == null)
            return;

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


    /// <summary>
    /// 递归查找指定名称的 Content 子对象
    /// </summary>
    Transform FindContentRecursive(Transform parent, string targetName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == targetName)
                return child;
        }
        return null;
    }

    void InitPlayerOverviewPanel()
    {
        Canvas canvas = FindObjectOfType<Canvas>();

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

        if (overviewToggleBtn != null)
        {
            overviewToggleBtn.onClick.AddListener(ToggleOverviewPanel);
        }

        Transform content = playerOverviewPanel.transform.Find("ScrollView/Viewport/PlayerListContent");
        if (content == null) content = playerOverviewPanel.transform.Find("PlayerListContent");
        if (content == null)
        {
            // 尝试递归查找任何名为 PlayerListContent 或 Content 的 Transform
            content = FindContentRecursive(playerOverviewPanel.transform, "PlayerListContent");
            if (content == null)
                content = FindContentRecursive(playerOverviewPanel.transform, "Content");
        }

        if (content == null)
        {
            Debug.LogError("[UIManager] 没找到PlayerListContent！请检查PlayerOverviewPanel预制体结构");
            return;
        }

        // 清理：销毁Content下的所有预置条目
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(content.GetChild(i).gameObject);
        }
        // 同时清理playerOverviewPanel中其他位置可能存在的预置PlayerInfoItem
        PlayerInfoItem[] prebuiltItems = playerOverviewPanel.GetComponentsInChildren<PlayerInfoItem>(true);
        foreach (var item in prebuiltItems)
        {
            if (item != null && item.gameObject != null && item.targetPlayer == null)
            {
                // 只销毁尚未绑定玩家数据的预置条目（避免误删运行时添加的）
                DestroyImmediate(item.gameObject);
            }
        }

        GameObject itemPrefab = Resources.Load<GameObject>("UI/PlayerInfoItem");
        if (itemPrefab == null)
        {
            Debug.LogError("玩家条目预制体未找到！");
            return;
        }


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

        if (isOverviewOpen)
        {
            // 重建面板：清理旧条目，按当前实际玩家数量重新添加
            RebuildPlayerOverviewPanel();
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

    /// <summary>
    /// 重建玩家总览面板：清理所有条目后重新添加当前所有玩家
    /// 这是防止联机时出现多余条目的核心保险机制
    /// </summary>
    void RebuildPlayerOverviewPanel()
    {
        if (playerOverviewPanel == null) return;

        // 1. 找到 Content
        Transform content = playerOverviewPanel.transform.Find("ScrollView/Viewport/PlayerListContent");
        if (content == null) content = playerOverviewPanel.transform.Find("PlayerListContent");
        if (content == null) content = FindContentRecursive(playerOverviewPanel.transform, "PlayerListContent");
        if (content == null) content = FindContentRecursive(playerOverviewPanel.transform, "Content");

        if (content == null)
        {
            Debug.LogError("[UIManager] RebuildPlayerOverviewPanel: 找不到Content！");
            return;
        }

        // 2. 清理所有现有条目
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(content.GetChild(i).gameObject);
        }

        // 3. 获取当前所有实际玩家（通过PhotonNetwork.PlayerList确保只包含联机玩家）
        var allPlayerData = PlayerData.GetAllPlayers();
        if (allPlayerData == null || allPlayerData.Length == 0)
        {
            Debug.LogWarning("[UIManager] 没有可用的玩家数据");
            return;
        }

        // 4. 使用 ActorNumber 去重，确保每个Photon玩家只显示一次
        HashSet<int> addedActorNumbers = new HashSet<int>();
        foreach (var player in allPlayerData)
        {
            if (player == null || player.photonView == null || player.photonView.Owner == null)
                continue;

            int actorNumber = player.photonView.Owner.ActorNumber;
            if (addedActorNumbers.Contains(actorNumber))
                continue; // 同一个ActorNumber已添加过，跳过重复对象

            addedActorNumbers.Add(actorNumber);
            AddPlayerInfoItem(player);
        }

        Debug.Log($"[UIManager] 玩家总览面板已重建，共 {addedActorNumbers.Count} 个玩家条目");
    }


    public void AddPlayerInfoItem(PlayerData player)
    {
        if (playerOverviewPanel == null) return;
        if (player == null) return;

        // 找到列表的Content（增强容错：尝试多条路径）
        Transform content = playerOverviewPanel.transform.Find("ScrollView/Viewport/PlayerListContent");
        if (content == null) content = playerOverviewPanel.transform.Find("PlayerListContent");
        if (content == null) content = FindContentRecursive(playerOverviewPanel.transform, "PlayerListContent");
        if (content == null) content = FindContentRecursive(playerOverviewPanel.transform, "Content");

        if (content == null)
        {
            Debug.LogError("[UIManager] AddPlayerInfoItem: 找不到Content，无法添加玩家条目！");
            return;
        }

        // 使用 ActorNumber 进行重复检查（比对象引用更可靠）
        int actorNumber = -1;
        if (player.photonView != null && player.photonView.Owner != null)
            actorNumber = player.photonView.Owner.ActorNumber;

        if (actorNumber > 0)
        {
            PlayerInfoItem[] existingItems = content.GetComponentsInChildren<PlayerInfoItem>(true);
            foreach (var existing in existingItems)
            {
                if (existing == null) continue;
                if (existing.targetPlayer == null) continue;
                if (existing.targetPlayer.photonView != null && existing.targetPlayer.photonView.Owner != null
                    && existing.targetPlayer.photonView.Owner.ActorNumber == actorNumber)
                {
                    return; // 同一个ActorNumber已存在，不再重复添加
                }
            }
        }

        // 加载条目预制体，添加到Content中
        GameObject itemPrefab = Resources.Load<GameObject>("UI/PlayerInfoItem");
        if (itemPrefab == null)
        {
            Debug.LogError("[UIManager] PlayerInfoItem 预制体未找到！");
            return;
        }
        GameObject itemObj = Instantiate(itemPrefab, content);
        PlayerInfoItem item = itemObj.GetComponent<PlayerInfoItem>();
        if (item != null)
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
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}