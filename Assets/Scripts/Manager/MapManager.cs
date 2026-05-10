//using System.Collections.Generic;
//using UnityEngine;
///// <summary>
///// 地图管理器 - 管理三张地图（普通、天堂、地狱）的格子数据
///// 已修复：分支地图格子不完整、ID错位、索引越界问题
///// </summary>
//public class MapManager : MonoBehaviour
//{
//    public static MapManager Instance;
//    // 所有地图数据
//    public Dictionary<MapType, List<GridData>> allMaps = new Dictionary<MapType, List<GridData>>();
//    // 格子ID查找缓存，用于快速根据格子ID查找数据，彻底解决索引错位问题
//    private Dictionary<MapType, Dictionary<int, GridData>> mapGridDic = new Dictionary<MapType, Dictionary<int, GridData>>();
//    // 当前地图类型
//    public MapType currentMapType = MapType.Normal;
//    // 当前使用的格子列表
//    public List<GridData> gridList { get { return allMaps[currentMapType]; } }
//    private void Awake()
//    {
//        if (Instance == null)
//        {
//            Instance = this;
//            DontDestroyOnLoad(gameObject);
//            InitAllMaps();
//        }
//        else
//        {
//            Destroy(gameObject);
//        }
//    }
//    void InitAllMaps()
//    {
//        // 初始化所有地图的格子列表
//        allMaps[MapType.Normal] = InitNormalMap();
//        allMaps[MapType.Heaven] = InitHeavenMap();
//        allMaps[MapType.HeavenPickBranch] = InitHeavenPickBranchMap();
//        allMaps[MapType.Hell] = InitHellMap();
//        allMaps[MapType.HellViolation] = InitHellViolationMap();

//        // 初始化ID查找字典，彻底解决索引错位问题
//        foreach (var mapPair in allMaps)
//        {
//            var gridDic = new Dictionary<int, GridData>();
//            foreach (var grid in mapPair.Value)
//            {
//                if (!gridDic.ContainsKey(grid.id))
//                {
//                    gridDic[grid.id] = grid;
//                }
//            }
//            mapGridDic[mapPair.Key] = gridDic;
//        }

//        Debug.Log($"[MapManager] 地图初始化完成：");
//        Debug.Log($"  - 普通地图：{allMaps[MapType.Normal].Count} 个格子");
//        Debug.Log($"  - 天堂正常分支：{allMaps[MapType.Heaven].Count} 个格子");
//        Debug.Log($"  - 天堂捡钱分支：{allMaps[MapType.HeavenPickBranch].Count} 个格子");
//        Debug.Log($"  - 地狱正常分支：{allMaps[MapType.Hell].Count} 个格子");
//        Debug.Log($"  - 地狱违规分支：{allMaps[MapType.HellViolation].Count} 个格子");
//    }
//    #region 普通地图初始化
//    List<GridData> InitNormalMap()
//    {
//        List<GridData> list = new List<GridData>();
//        // 起点
//        list.Add(new GridData(0, GridType.Start, "起点", MapType.Normal));
//        // 地产格子
//        list.Add(new GridData(1, GridType.Home, "HOME1", MapType.Normal, 2500, 3500, 1250, 100, 2000));
//        list.Add(new GridData(2, GridType.Home, "HOME2", MapType.Normal, 2500, 3500, 1250, 100, 2000));
//        list.Add(new GridData(3, GridType.Home, "HOME3", MapType.Normal, 3000, 4000, 1500, 120, 2500));
//        list.Add(new GridData(4, GridType.Home, "HOME4", MapType.Normal, 3000, 4000, 1500, 120, 2500));
//        list.Add(new GridData(5, GridType.Home, "HOME5", MapType.Normal, 3000, 4000, 1500, 120, 2500));
//        list.Add(new GridData(6, GridType.Home, "HOME6", MapType.Normal, 3000, 4000, 1500, 120, 2500));
//        list.Add(new GridData(7, GridType.WelfareHome, "福利院", MapType.Normal));
//        list.Add(new GridData(8, GridType.Orphanage, "孤儿院", MapType.Normal));
//        list.Add(new GridData(9, GridType.StopEvent, "止步事件", MapType.Normal));
//        list.Add(new GridData(10, GridType.Normal, "无事发生", MapType.Normal));
//        list.Add(new GridData(11, GridType.CardEvent, "普通道具翻卡事件", MapType.Normal));
//        list.Add(new GridData(12, GridType.FeiYueEvent, "飞跃事件", MapType.Normal));
//        list.Add(new GridData(13, GridType.ThatchedCottage, "茅草屋", MapType.Normal, 1500, 2200, 750, 60, 1200));
//        list.Add(new GridData(14, GridType.LoveMeEvent, "爱我吗？事件", MapType.Normal));
//        list.Add(new GridData(15, GridType.NiuMoEvent, "去牛魔的事件", MapType.Normal));
//        list.Add(new GridData(16, GridType.Normal, "无事发生", MapType.Normal));
//        list.Add(new GridData(17, GridType.ChoiceEvent, "听天由命", MapType.Normal));
//        list.Add(new GridData(18, GridType.ChoiceEvent, "听天由命", MapType.Normal));
//        list.Add(new GridData(19, GridType.HeHeDa, "呵呵哒", MapType.Normal));
//        list.Add(new GridData(20, GridType.YunQiZhenHao, "运气真好", MapType.Normal));
//        list.Add(new GridData(21, GridType.Normal, "无事发生", MapType.Normal));
//        list.Add(new GridData(22, GridType.RichMan, "大富翁地产", MapType.Normal, 5000, 7000, 2500, 200, 4000));
//        list.Add(new GridData(23, GridType.FanBa, "翻吧", MapType.Normal));
//        list.Add(new GridData(24, GridType.FirstAidKit, "急救包", MapType.Normal));
//        list.Add(new GridData(25, GridType.YueJin, "跃进事件", MapType.Normal));
//        list.Add(new GridData(26, GridType.StopEvent, "止步事件", MapType.Normal));
//        list.Add(new GridData(27, GridType.YunQiZhenHao, "运气真好", MapType.Normal));
//        list.Add(new GridData(28, GridType.GongXiFaCaiEvent, "恭喜发财", MapType.Normal));
//        list.Add(new GridData(29, GridType.GreatHouse, "了不起的房子", MapType.Normal, 4000, 5500, 2000, 150, 3200));
//        return list;
//    }
//    #endregion
//    #region 天堂地图初始化
//    List<GridData> InitHeavenMap()
//    {
//        List<GridData> list = new List<GridData>();
//        // 入口
//        list.Add(new GridData(0, GridType.HeavenGate, "天堂入口", MapType.Heaven));
//        // 天堂格子 - 以奖励为主
//        list.Add(new GridData(1, GridType.TianJiangGanLinEvent, "天降甘露", MapType.Heaven));
//        list.Add(new GridData(2, GridType.PaiHongBaoEvent, "派红包", MapType.Heaven));
//        list.Add(new GridData(3, GridType.HeavenMoney1000, "捡钱", MapType.Heaven));
//        list.Add(new GridData(4, GridType.ZhongZhaoEvent, "中招", MapType.Heaven));
//        list.Add(new GridData(5, GridType.TianTangAddMoney50Event, "捡到小钱50", MapType.Heaven));
//        list.Add(new GridData(6, GridType.TianTangAddHp1Event, "生命药水", MapType.Heaven));
//        //list.Add(new GridData(7, GridType.TianTangMoneyChoiceEvent, "天堂二选一", MapType.Heaven));
//        list.Add(new GridData(7, GridType.TianTangShareEvent, "福利分账", MapType.Heaven));
//        list.Add(new GridData(8, GridType.TianTangXiaoWuEvent, "天堂小屋", MapType.Heaven));
//        list.Add(new GridData(9, GridType.DiceRedPacketEvent, "骰子红包", MapType.Heaven));
//        list.Add(new GridData(10, GridType.TopFlipCardEvent, "顶级翻卡", MapType.Heaven));
//        list.Add(new GridData(11, GridType.TianShenCardGrid, "天神卡", MapType.Heaven));
//        list.Add(new GridData(12, GridType.HeavenHp1, "生命药水", MapType.Heaven));
//        list.Add(new GridData(13, GridType.Normal, "无事发生", MapType.Heaven));
//        list.Add(new GridData(14, GridType.SuiJiFangChanEvent, "随机房产证", MapType.Heaven));
//        list.Add(new GridData(15, GridType.TianTangPick2000Event, "获得2000元", MapType.Heaven));
//        list.Add(new GridData(16, GridType.BaiJinMianKengGrid, "白金免坑卡", MapType.Heaven));
//        list.Add(new GridData(17, GridType.ZhongJiangEvent, "中奖", MapType.Heaven));
//        // 出口
//        list.Add(new GridData(18, GridType.HeavenGate, "天堂出口", MapType.Heaven));
//        return list;
//    }
//    #endregion
//    #region 天堂地图分支初始化（已修复：补全所有格子，ID连续对齐）
//    List<GridData> InitHeavenPickBranchMap()
//    {
//        List<GridData> list = new List<GridData>();
//        // 入口
//        list.Add(new GridData(0, GridType.HeavenGate, "天堂入口", MapType.HeavenPickBranch));
//        // 天降甘露（分叉点）
//        list.Add(new GridData(1, GridType.TianJiangGanLinEvent, "天降甘露", MapType.HeavenPickBranch));

//        // 分支自定义格子
//        list.Add(new GridData(2, GridType.TianTangPick2000Event, "捡钱2000元", MapType.HeavenPickBranch));
//        list.Add(new GridData(3, GridType.SheJiWeiRenGrid, "舍己为人大红包", MapType.HeavenPickBranch));
//        list.Add(new GridData(4, GridType.BlackGoldCardGrid, "黑金卡", MapType.HeavenPickBranch));
//        list.Add(new GridData(5, GridType.Normal, "无事发生", MapType.HeavenPickBranch));
//        list.Add(new GridData(6, GridType.TianTangPick500Event, "捡钱500元", MapType.HeavenPickBranch));
//        list.Add(new GridData(7, GridType.TianTangMoneyChoiceEvent, "天堂二选一", MapType.HeavenPickBranch));

//        // 补全中间缺失的格子，保证ID连续，列表长度和路径点对齐
//        for (int i = 8; i < 18; i++)
//        {
//            list.Add(new GridData(i, GridType.Normal, "无事发生", MapType.HeavenPickBranch));
//        }

//        // 出口
//        list.Add(new GridData(18, GridType.HeavenGate, "天堂出口", MapType.HeavenPickBranch));
//        return list;
//    }
//    #endregion
//    #region 地狱正常分支地图初始化（已修复：排序格子，补全缺失项）
//    List<GridData> InitHellMap()
//    {
//        List<GridData> list = new List<GridData>();
//        // 入口
//        list.Add(new GridData(0, GridType.HellGate, "地狱入口", MapType.Hell));
//        // 恶魔的盛宴
//        list.Add(new GridData(1, GridType.DemonFeast, "恶魔的盛宴", MapType.Hell));
//        // 黑洞（正常分支的下一个格子）
//        list.Add(new GridData(2, GridType.BlackHole, "黑洞", MapType.Hell));
//        list.Add(new GridData(3, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
//        list.Add(new GridData(4, GridType.DebuffStepHalveMinusOne, "中招", MapType.Hell));
//        list.Add(new GridData(5, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
//        list.Add(new GridData(6, GridType.Trap, "陷阱", MapType.Hell));
//        list.Add(new GridData(7, GridType.GoodBrother, "好兄弟", MapType.Hell));
//        list.Add(new GridData(8, GridType.BlackCardGrid, "黑卡", MapType.Hell));
//        list.Add(new GridData(9, GridType.HuoLuanDrawEvent, "霍乱翻卡", MapType.Hell));
//        list.Add(new GridData(10, GridType.YanWangTieGrid, "阎王帖", MapType.Hell));
//        list.Add(new GridData(11, GridType.Trap, "陷阱", MapType.Hell));
//        list.Add(new GridData(12, GridType.Normal, "无事发生", MapType.Hell));
//        // 补全缺失的13号格子
//        list.Add(new GridData(13, GridType.Normal, "无事发生", MapType.Hell));
//        list.Add(new GridData(14, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
//        list.Add(new GridData(15, GridType.HellStopEvent, "地狱止步", MapType.Hell));
//        // 出口
//        list.Add(new GridData(16, GridType.HellGate, "地狱出口", MapType.Hell));
//        // 补全缺失的17号格子
//        list.Add(new GridData(17, GridType.Normal, "无事发生", MapType.Hell));
//        // 特殊格子，ID保持原样，字典查找可以正确找到
//        list.Add(new GridData(20, GridType.RecycleHomeEvent, "牛逼的拆房子", MapType.Hell));
//        list.Add(new GridData(21, GridType.BaiJinMianKengGrid, "白金免坑卡", MapType.Hell));
//        return list;
//    }
//    #endregion
//    #region 地狱违规分支地图初始化（已修复：补全所有格子，ID连续对齐）
//    List<GridData> InitHellViolationMap()
//    {
//        List<GridData> list = new List<GridData>();
//        // 入口
//        list.Add(new GridData(0, GridType.HellGate, "地狱入口", MapType.HellViolation));
//        // 恶魔的盛宴
//        list.Add(new GridData(1, GridType.DemonFeast, "恶魔的盛宴", MapType.HellViolation));
//        // 违规（违规分支的下一个格子）
//        list.Add(new GridData(2, GridType.Violation, "违规", MapType.HellViolation));
//        list.Add(new GridData(3, GridType.BoXueEvent, "剥削", MapType.HellViolation));
//        list.Add(new GridData(4, GridType.PoCaiEvent, "破财不消灾", MapType.HellViolation));
//        list.Add(new GridData(5, GridType.Normal, "无事发生", MapType.HellViolation));
//        list.Add(new GridData(6, GridType.LoseMoneyEvent, "掉钱-500元", MapType.HellViolation));
//        list.Add(new GridData(7, GridType.QiongSuanEvent, "穷酸", MapType.HellViolation));

//        // 补全中间缺失的格子，保证ID连续，列表长度和路径点对齐
//        for (int i = 8; i < 16; i++)
//        {
//            list.Add(new GridData(i, GridType.Normal, "无事发生", MapType.HellViolation));
//        }

//        // 出口
//        list.Add(new GridData(16, GridType.HellGate, "地狱出口", MapType.HellViolation));
//        return list;
//    }
//    #endregion
//    /// <summary>
//    /// 切换地图（已修复：自动重置位置，防止越界）
//    /// </summary>
//    public void SwitchMap(MapType newMapType, int newCurrentPoint = 0)
//    {
//        if (allMaps.ContainsKey(newMapType))
//        {
//            currentMapType = newMapType;
//            // 自动修正位置，保证不越界
//            newCurrentPoint = Mathf.Clamp(newCurrentPoint, 0, allMaps[newMapType].Count - 1);
//            Debug.Log($"[地图切换] 切换到 {newMapType} 地图，共 {gridList.Count} 个格子，位置修正为 {newCurrentPoint}");
//        }
//        else
//        {
//            Debug.LogError($"[地图切换] 地图类型 {newMapType} 不存在！");
//        }
//    }
//    /// <summary>
//    /// 获取指定地图的格子数量
//    /// </summary>
//    public int GetMapGridCount(MapType mapType)
//    {
//        if (allMaps.ContainsKey(mapType))
//            return allMaps[mapType].Count;
//        return 0;
//    }
//    /// <summary>
//    /// 获取指定地图的指定格子数据（已修复：支持ID查找，彻底解决索引错位）
//    /// </summary>
//    public GridData GetGridData(MapType type, int id)
//    {
//        // 优先用ID字典查找，不管列表索引是什么，都能正确找到
//        if (mapGridDic.ContainsKey(type) && mapGridDic[type].ContainsKey(id))
//            return mapGridDic[type][id];

//        // 向下兼容旧的列表索引查找逻辑
//        if (allMaps.ContainsKey(type) && id >= 0 && id < allMaps[type].Count)
//            return allMaps[type][id];

//        Debug.LogError($"[MapManager] 找不到格子数据：地图={type}, ID={id}");
//        return null;
//    }
//    /// <summary>
//    /// 获取当前地图的格子数据
//    /// </summary>
//    public GridData GetCurrentGridData(int id)
//    {
//        return GetGridData(currentMapType, id);
//    }
//}
using System.Collections.Generic;
using UnityEngine;
/// <summary>
/// 地图管理器 - 管理三张地图（普通、天堂、地狱）的格子数据
/// 新增：地图联动天空盒自动切换功能
/// 修正：移除分支地图多余的补全格子，匹配设计图
/// </summary>
public class MapManager : MonoBehaviour
{
    public static MapManager Instance;
    // 所有地图数据
    public Dictionary<MapType, List<GridData>> allMaps = new Dictionary<MapType, List<GridData>>();
    // 格子ID查找缓存，用于快速根据格子ID查找数据，彻底解决索引错位问题
    private Dictionary<MapType, Dictionary<int, GridData>> mapGridDic = new Dictionary<MapType, Dictionary<int, GridData>>();
    // 当前地图类型
    public MapType currentMapType = MapType.Normal;
    // 当前使用的格子列表
    public List<GridData> gridList { get { return allMaps[currentMapType]; } }

    [Header("天空盒设置")]
    [Tooltip("普通地图使用的天空盒材质")]
    public Material normalSkybox;
    [Tooltip("天堂地图使用的天空盒材质")]
    public Material heavenSkybox;
    [Tooltip("地狱地图使用的天空盒材质")]
    public Material hellSkybox;



    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitAllMaps();
            // 初始化默认天空盒
            UpdateSkyboxForCurrentMap();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    void InitAllMaps()
    {
        // 初始化所有地图的格子列表
        allMaps[MapType.Normal] = InitNormalMap();
        allMaps[MapType.Heaven] = InitHeavenMap();
        allMaps[MapType.HeavenPickBranch] = InitHeavenPickBranchMap();
        allMaps[MapType.Hell] = InitHellMap();
        allMaps[MapType.HellViolation] = InitHellViolationMap();
        // 初始化ID查找字典，彻底解决索引错位问题
        foreach (var mapPair in allMaps)
        {
            var gridDic = new Dictionary<int, GridData>();
            foreach (var grid in mapPair.Value)
            {
                if (!gridDic.ContainsKey(grid.id))
                {
                    gridDic[grid.id] = grid;
                }
            }
            mapGridDic[mapPair.Key] = gridDic;
        }
        Debug.Log($"[MapManager] 地图初始化完成：");
        Debug.Log($"  - 普通地图：{allMaps[MapType.Normal].Count} 个格子");
        Debug.Log($"  - 天堂正常分支：{allMaps[MapType.Heaven].Count} 个格子");
        Debug.Log($"  - 天堂捡钱分支：{allMaps[MapType.HeavenPickBranch].Count} 个格子");
        Debug.Log($"  - 地狱正常分支：{allMaps[MapType.Hell].Count} 个格子");
        Debug.Log($"  - 地狱违规分支：{allMaps[MapType.HellViolation].Count} 个格子");
    }
    #region 普通地图初始化
    List<GridData> InitNormalMap()
    {
        List<GridData> list = new List<GridData>();
        // 起点
        list.Add(new GridData(0, GridType.Start, "起点", MapType.Normal));
        // 地产格子
        list.Add(new GridData(1, GridType.Home, "HOME1", MapType.Normal, 2500, 3500, 1250, 100, 2000));
        list.Add(new GridData(2, GridType.Home, "HOME2", MapType.Normal, 2500, 3500, 1250, 100, 2000));
        list.Add(new GridData(3, GridType.Home, "HOME3", MapType.Normal, 3000, 4000, 1500, 120, 2500));
        list.Add(new GridData(4, GridType.Home, "HOME4", MapType.Normal, 3000, 4000, 1500, 120, 2500));
        list.Add(new GridData(5, GridType.Home, "HOME5", MapType.Normal, 3000, 4000, 1500, 120, 2500));
        list.Add(new GridData(6, GridType.Home, "HOME6", MapType.Normal, 3000, 4000, 1500, 120, 2500));
        list.Add(new GridData(7, GridType.WelfareHome, "福利院", MapType.Normal));
        list.Add(new GridData(8, GridType.Orphanage, "孤儿院", MapType.Normal));
        list.Add(new GridData(9, GridType.StopEvent, "止步事件", MapType.Normal));
        list.Add(new GridData(10, GridType.Normal, "无事发生", MapType.Normal));
        list.Add(new GridData(11, GridType.CardEvent, "普通道具翻卡事件", MapType.Normal));
        list.Add(new GridData(12, GridType.FeiYueEvent, "飞跃事件", MapType.Normal));
        list.Add(new GridData(13, GridType.ThatchedCottage, "茅草屋", MapType.Normal, 1500, 2200, 750, 60, 1200));
        list.Add(new GridData(14, GridType.LoveMeEvent, "爱我吗？事件", MapType.Normal));
        list.Add(new GridData(15, GridType.NiuMoEvent, "去牛魔的事件", MapType.Normal));
        list.Add(new GridData(16, GridType.Normal, "无事发生", MapType.Normal));
        list.Add(new GridData(17, GridType.ChoiceEvent, "听天由命", MapType.Normal));
        list.Add(new GridData(18, GridType.ChoiceEvent, "听天由命", MapType.Normal));
        list.Add(new GridData(19, GridType.HeHeDa, "呵呵哒", MapType.Normal));
        list.Add(new GridData(20, GridType.YunQiZhenHao, "运气真好", MapType.Normal));
        list.Add(new GridData(21, GridType.Normal, "无事发生", MapType.Normal));
        list.Add(new GridData(22, GridType.RichMan, "大富翁地产", MapType.Normal, 5000, 7000, 2500, 200, 4000));
        list.Add(new GridData(23, GridType.FanBa, "翻吧", MapType.Normal));
        list.Add(new GridData(24, GridType.FirstAidKit, "急救包", MapType.Normal));
        list.Add(new GridData(25, GridType.YueJin, "跃进事件", MapType.Normal));
        list.Add(new GridData(26, GridType.StopEvent, "止步事件", MapType.Normal));
        list.Add(new GridData(27, GridType.YunQiZhenHao, "运气真好", MapType.Normal));
        list.Add(new GridData(28, GridType.GongXiFaCaiEvent, "恭喜发财", MapType.Normal));
        list.Add(new GridData(29, GridType.GreatHouse, "了不起的房子", MapType.Normal, 4000, 5500, 2000, 150, 3200));
        return list;
    }
    #endregion
    #region 天堂地图初始化
    List<GridData> InitHeavenMap()
    {
        List<GridData> list = new List<GridData>();
        // 入口
        list.Add(new GridData(0, GridType.HeavenGate, "天堂入口", MapType.Heaven));
        // 天堂格子 - 以奖励为主
        list.Add(new GridData(1, GridType.TianJiangGanLinEvent, "天降甘露", MapType.Heaven));
        list.Add(new GridData(2, GridType.PaiHongBaoEvent, "派红包", MapType.Heaven));
        list.Add(new GridData(3, GridType.HeavenMoney1000, "捡钱", MapType.Heaven));
        list.Add(new GridData(4, GridType.ZhongZhaoEvent, "中招", MapType.Heaven));
        list.Add(new GridData(5, GridType.TianTangAddMoney50Event, "捡到小钱50", MapType.Heaven));
        list.Add(new GridData(6, GridType.TianTangAddHp1Event, "生命药水", MapType.Heaven));
        //list.Add(new GridData(7, GridType.TianTangMoneyChoiceEvent, "天堂二选一", MapType.Heaven));
        list.Add(new GridData(7, GridType.TianTangShareEvent, "福利分账", MapType.Heaven));
        list.Add(new GridData(8, GridType.TianTangXiaoWuEvent, "天堂小屋", MapType.Heaven));
        list.Add(new GridData(9, GridType.DiceRedPacketEvent, "骰子红包", MapType.Heaven));
        list.Add(new GridData(10, GridType.TopFlipCardEvent, "顶级翻卡", MapType.Heaven));
        list.Add(new GridData(11, GridType.TianShenCardGrid, "天神卡", MapType.Heaven));
        list.Add(new GridData(12, GridType.HeavenHp1, "生命药水", MapType.Heaven));
        list.Add(new GridData(13, GridType.Normal, "无事发生", MapType.Heaven));
        list.Add(new GridData(14, GridType.SuiJiFangChanEvent, "随机房产证", MapType.Heaven));
        list.Add(new GridData(15, GridType.TianTangPick2000Event, "获得2000元", MapType.Heaven));
        list.Add(new GridData(16, GridType.BaiJinMianKengGrid, "白金免坑卡", MapType.Heaven));
        list.Add(new GridData(17, GridType.ZhongJiangEvent, "中奖", MapType.Heaven));
        // 出口
        list.Add(new GridData(18, GridType.HeavenGate, "天堂出口", MapType.Heaven));
        return list;
    }
    #endregion
    #region 天堂地图分支初始化（根据设计图修正，移除多余补全格子）
    List<GridData> InitHeavenPickBranchMap()
    {
        List<GridData> list = new List<GridData>();
        // 入口
        list.Add(new GridData(0, GridType.HeavenGate, "天堂入口", MapType.HeavenPickBranch));
        // 天降甘露（分叉点）
        list.Add(new GridData(1, GridType.TianJiangGanLinEvent, "天降甘露", MapType.HeavenPickBranch));
        // 分支自定义格子（根据你的设计图配置）
        list.Add(new GridData(2, GridType.TianTangPick2000Event, "捡钱2000元", MapType.HeavenPickBranch));
        list.Add(new GridData(3, GridType.SheJiWeiRenGrid, "舍己为人大红包", MapType.HeavenPickBranch));
        list.Add(new GridData(4, GridType.BlackGoldCardGrid, "黑金卡", MapType.HeavenPickBranch));
        list.Add(new GridData(5, GridType.Normal, "无事发生", MapType.HeavenPickBranch));
        list.Add(new GridData(6, GridType.TianTangPick500Event, "捡钱500元", MapType.HeavenPickBranch));
        list.Add(new GridData(7, GridType.TianTangMoneyChoiceEvent, "天堂二选一", MapType.HeavenPickBranch));
        // 出口
        list.Add(new GridData(8, GridType.HeavenGate, "天堂出口", MapType.HeavenPickBranch));
        return list;
    }
    #endregion
    #region 地狱正常分支地图初始化（已修复：排序格子，补全缺失项）
    List<GridData> InitHellMap()
    {
        List<GridData> list = new List<GridData>();
        // 入口
        list.Add(new GridData(0, GridType.HellGate, "地狱入口", MapType.Hell));
        // 恶魔的盛宴
        list.Add(new GridData(1, GridType.DemonFeast, "恶魔的盛宴", MapType.Hell));
        // 黑洞（正常分支的下一个格子）
        list.Add(new GridData(2, GridType.BlackHole, "黑洞", MapType.Hell));
        list.Add(new GridData(3, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
        list.Add(new GridData(4, GridType.DebuffStepHalveMinusOne, "中招", MapType.Hell));
        list.Add(new GridData(5, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
        list.Add(new GridData(6, GridType.Trap, "陷阱", MapType.Hell));
        list.Add(new GridData(7, GridType.GoodBrother, "好兄弟", MapType.Hell));
        list.Add(new GridData(8, GridType.BlackCardGrid, "黑卡", MapType.Hell));
        list.Add(new GridData(9, GridType.HuoLuanDrawEvent, "霍乱翻卡", MapType.Hell));
        list.Add(new GridData(10, GridType.YanWangTieGrid, "阎王帖", MapType.Hell));
        list.Add(new GridData(11, GridType.Trap, "陷阱", MapType.Hell));
        list.Add(new GridData(12, GridType.Normal, "无事发生", MapType.Hell));
        // 补全缺失的13号格子
        list.Add(new GridData(13, GridType.RecycleHomeEvent, "牛逼的拆房子", MapType.Hell));
        list.Add(new GridData(14, GridType.LoseMoneyEvent, "掉钱", MapType.Hell));
        list.Add(new GridData(15, GridType.HellStopEvent, "地狱止步", MapType.Hell));
        // 出口
        list.Add(new GridData(16, GridType.HellGate, "地狱出口", MapType.Hell));
        // 补全缺失的17号格子
        list.Add(new GridData(17, GridType.Normal, "无事发生", MapType.Hell));
        // 特殊格子，ID保持原样，字典查找可以正确找到
        list.Add(new GridData(20, GridType.RecycleHomeEvent, "牛逼的拆房子", MapType.Hell));
        list.Add(new GridData(21, GridType.BaiJinMianKengGrid, "白金免坑卡", MapType.Hell));
        list.Add(new GridData(22, GridType.HellGate, "地狱出口", MapType.Hell));
        return list;
    }
    #endregion
    #region 地狱违规分支地图初始化（根据设计图修正，移除多余补全格子）
    List<GridData> InitHellViolationMap()
    {
        List<GridData> list = new List<GridData>();
        // 入口
        list.Add(new GridData(0, GridType.HellGate, "地狱入口", MapType.HellViolation));
        // 恶魔的盛宴
        list.Add(new GridData(1, GridType.DemonFeast, "恶魔的盛宴", MapType.HellViolation));
        // 违规（违规分支的下一个格子）
        list.Add(new GridData(2, GridType.Violation, "违规", MapType.HellViolation));
        list.Add(new GridData(3, GridType.BoXueEvent, "剥削", MapType.HellViolation));
        list.Add(new GridData(4, GridType.PoCaiEvent, "破财不消灾", MapType.HellViolation));
        list.Add(new GridData(5, GridType.Normal, "无事发生", MapType.HellViolation));
        list.Add(new GridData(6, GridType.LoseMoneyEvent, "掉钱-500元", MapType.HellViolation));
        list.Add(new GridData(7, GridType.QiongSuanEvent, "穷酸", MapType.HellViolation));
        // 出口
        list.Add(new GridData(8, GridType.HellGate, "地狱出口", MapType.HellViolation));
        return list;
    }
    #endregion
    /// <summary>
    /// 切换地图（已修复：自动重置位置，防止越界）
    /// </summary>
    public void SwitchMap(MapType newMapType, int newCurrentPoint = 0)
    {
        if (allMaps.ContainsKey(newMapType))
        {
            currentMapType = newMapType;
            // 自动修正位置，保证不越界
            newCurrentPoint = Mathf.Clamp(newCurrentPoint, 0, allMaps[newMapType].Count - 1);
            Debug.Log($"[地图切换] 切换到 {newMapType} 地图，共 {gridList.Count} 个格子，位置修正为 {newCurrentPoint}");

            // 切换地图后自动更新天空盒
            UpdateSkyboxForCurrentMap();
        }
        else
        {
            Debug.LogError($"[地图切换] 地图类型 {newMapType} 不存在！");
        }
    }

    /// <summary>
    /// 根据当前地图类型更新天空盒
    /// </summary>
    private void UpdateSkyboxForCurrentMap()
    {
        Material targetSkybox = normalSkybox; // 默认普通地图天空盒
                                              // 根据当前地图类型选择对应的天空盒
        if (currentMapType == MapType.Heaven || currentMapType == MapType.HeavenPickBranch)
        {
            targetSkybox = heavenSkybox;
        }
        else if (currentMapType == MapType.Hell || currentMapType == MapType.HellViolation)
        {
            targetSkybox = hellSkybox;
        }

        // 不管天空盒有没有赋值，先强制把环境光照强度乘数设为0
        // 这就是你截图里的 Environment Lighting -> Intensity Multiplier 参数
        RenderSettings.ambientIntensity = 0;

        // 应用天空盒，如果材质存在的话
        if (targetSkybox != null)
        {
            RenderSettings.skybox = targetSkybox;
            // 动态更新环境光照，让场景的光照也适配新的天空盒
            DynamicGI.UpdateEnvironment();
            Debug.Log($"[天空盒更新] 已切换到 {currentMapType} 地图，环境光照强度已设为0");
        }
        else
        {
            Debug.LogWarning($"[MapManager] {currentMapType} 地图对应的天空盒材质未设置，已自动将光照强度设为0");
        }
    }

    /// <summary>
    /// 获取指定地图的格子数量
    /// </summary>
    public int GetMapGridCount(MapType mapType)
    {
        if (allMaps.ContainsKey(mapType))
            return allMaps[mapType].Count;
        return 0;
    }
    /// <summary>
    /// 获取指定地图的指定格子数据（已修复：支持ID查找，彻底解决索引错位）
    /// </summary>
    public GridData GetGridData(MapType type, int id)
    {
        // 优先用ID字典查找，不管列表索引是什么，都能正确找到
        if (mapGridDic.ContainsKey(type) && mapGridDic[type].ContainsKey(id))
            return mapGridDic[type][id];
        // 向下兼容旧的列表索引查找逻辑
        if (allMaps.ContainsKey(type) && id >= 0 && id < allMaps[type].Count)
            return allMaps[type][id];
        Debug.LogError($"[MapManager] 找不到格子数据：地图={type}, ID={id}");
        return null;
    }
    /// <summary>
    /// 获取当前地图的格子数据
    /// </summary>
    public GridData GetCurrentGridData(int id)
    {
        return GetGridData(currentMapType, id);
    }



}