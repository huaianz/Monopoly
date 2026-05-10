// Enum.cs
/// <summary>
/// 格子功能类型枚举，定义每一种格子的功能
/// </summary>
public enum GridType
{
    Start,          // 起点格子
    Home,           // 普通地产格子
    Prison,         // 监狱格子
    RichMan,        // 大富翁地产格子
    Normal,         // 普通无功能格子
    WelfareHome,    // 福利院格子
    Orphanage,      // 孤儿院格子
    CardEvent,       // 翻卡事件格子
    NiuMoEvent,     // 去牛魔的事件格子
    HeHeDa,         // 呵呵哒事件格子
    YunQiZhenHao,   // 运气真好事件格子
    YueJin,         // 跃进事件格子
    FirstAidKit,    // 急救包格子
    FanBa,           // 翻吧事件格子
    GreatHouse,     // 大房子地产格子
    ThatchedCottage, // 茅草屋地产格子
    ChoiceEvent,    // 听天由命事件格子
    HeavenGate,     // 天堂门格子
    HellGate,        // 地狱门格子
    DebuffStepHalveMinusOne,   // 中招debuff格子
    LoseMoneyEvent,            // 掉钱事件格子
    HuoLuanDrawEvent,          // 霍乱翻卡事件格子
    Trap,                       // 陷阱格子
    HeavenMoney1000,    // 天堂捡钱格子
    HeavenMoney50,      // 天堂小零钱格子
    HeavenHp1,           // 天堂生命药水格子
    StopEvent,      // 新增：止步事件格子
    NormalCardEvent,    // 新增：普通道具翻卡事件格子
    LoveMeEvent, // 新增：爱我吗？事件
    DemonFeast,    // 新增：恶魔的盛宴格子
    Violation,     // 新增：违规格子
    BlackHole,     // 新增：黑洞格子
    GoodBrother, // 新增：好兄弟事件格子
    BlackCardGrid, // 新增：黑卡格子（停在这里获得黑卡）
    YanWangTieGrid, // 新增：阎王帖格子（停在这里获得卡）
    RecycleHomeEvent, // 新增：拆房子事件格子
    BoXueEvent,       // 新增：剥削事件格子
    PoCaiEvent,       // 新增：破财不消灾事件格子
    QiongSuanEvent,    // 穷酸事件格子
    HellStopEvent,    // 地狱止步格子
    TianJiangGanLinEvent,    // 天降甘霖
    TianTangChoiceEvent,     // 天堂二选一
    TianTangPick500Event,    // 捡钱+500
    TianTangPick2000Event,   // 捡钱+2000
    PaiHongBaoEvent,    // 派红包
    TianTangPick1000Event,    // 捡钱+1000
    ZhongZhaoEvent,           // 中招（步数翻倍）
    TianTangAddHp1Event,      // +1血
    TianTangAddMoney50Event,  // +50元
    SuiJiFangChanEvent,    // 随机房产证
    TianTangMoneyChoiceEvent,    // 金钱二选一
    TianTangXiaoWuEvent,    // 天堂小屋
    TopFlipCardEvent,    // 顶级翻卡
    DiceRedPacketEvent,    // 骰子红包
    TianShenCardGrid,    // 天神卡格子
    BaiJinMianKengGrid,  // 白金免坑卡格子（停在这里获得卡）
    SheJiWeiRenGrid,  // 舍己为人大红包格子
    GongXiFaCaiEvent, // 新增：恭喜发财事件格子
    FeiYueEvent,      // 新增：飞跃事件格子（跃进两格）
    ZhongJiangEvent, // 中奖事件格子：每人摇一次骰子，获得点数*100元
    BlackGoldCardGrid, // 黑金卡格子：停在这里获得黑金卡
    TianTangShareEvent, // 天堂福利分账事件格子：750独拿/600分账  // 加这一行
}
/// <summary>
/// Buff类型枚举，定义所有的Buff和Debuff效果
/// </summary>
public enum BuffType
{
    None,           // 无Buff
    MoneyUp,        // 金钱提升
    MoneyDown,      // 金钱扣除
    HpUp,           // 生命提升
    HpDown,         // 生命扣除
    LifeDeathArea,  // 生死区域状态
    // ===== 卡牌相关Buff =====
    Shield,         // 护盾，抵挡一次负面效果
    SpeedUp,        // 加速，移动速度提升
    LuckyCard,      // 幸运卡，抽卡必定正面效果
    ExtraDice,      // 额外掷骰子
    FreeRent,       // 免租金
    DoubleIncome,    // 双倍收入
    // 生死有别状态
    LifeDeathHeaven,    // 天堂Buff，步数+1，每回合+100元
    LifeDeathHell,       // 地狱Buff，步数-1，每回合-100元
    StepHalvedMinusOne,         // 中招Debuff，下次移动步数减半-1
    Stop2Turns,     // 新增：停止2回合的Debuff
    SkipHellOnce,        // 天神Buff：自己跳过一次地狱
    SkipHeavenOnce,      // 天神Buff：某玩家跳过一次天堂
    BaiJinMianKeng,      // 白金免坑Buff：可抵挡2次止步倒退效果
    BlackGoldFreeRent, // 黑金卡的免交租Buff
    BlackGoldAddStep, // 黑金卡的加步数Buff

}
/// <summary>
/// 地图类型枚举，定义三种不同的地图
/// </summary>
public enum MapType
{
    Normal,     // 普通地图
    Heaven,     // 天堂地图
    Hell,        // 地狱地图
    HellViolation,  // 地狱违规分支
    HeavenPickBranch  // 天堂捡钱分支
}