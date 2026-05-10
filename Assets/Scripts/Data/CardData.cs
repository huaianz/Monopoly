
// CardData.cs
/// <summary>
/// ��������ö�٣��������ֲ�ͬ���͵Ŀ���
/// </summary>
public enum CardType
{
    Normal,     // ��ͨ���ƣ�Ч��Ϊ�Ӽ���Ǯ���Ӽ�����ֵ
    Special,    // ���⿨�ƣ�Ч��Ϊֹͣ�غϡ������ƶ���ǰ����˫�����������Ч��
    Item,        // ���߿��ƣ�Ч��Ϊ���ܡ����١����˿��ȳ����Ե���Ч��
    BlackGoldCard, // �ڽ𿨣���������Ϣ+�´�����+1��
}
/// <summary>
/// ����Ч������ö�٣�����ÿһ�ֿ��ƾ������ЧЧ��
/// </summary>
public enum CardEffectType
{
    // ��ͨ����Ч��
    GainMoney,      // ���ָ�������Ľ�Ǯ
    LoseMoney,      // ʧȥָ�������Ľ�Ǯ
    GainHp,         // ���ָ������������ֵ
    LoseHp,         // ʧȥָ������������ֵ
    // ���⿨��Ч��
    StopTurn,       // ֹͣĿ����ҵ�һ�غϲ���
    ExtraDice,      // ������Ҷ�����һ������
    MoveForward,    // �������ǰ�ƶ�ָ���ĸ�����
    FreeRent,       // ���غ��������������
    DoubleIncome,   // ���غ��������뷭��
    // ���߿���Ч��
    Shield,         // ���ܣ��ֵ�һ�θ���Ч��
    SpeedUp,        // ���٣��ƶ��ٶ�����
    LuckyCard,       // ���˿����鿨ʱ�ض��������Ч��
    BlackCard, // �������ڿ�Ч�����������ҵ��Լ�λ��
    YanWangTie, // ������������Ч����ץ������һ����
    TianShen,    // ����
    BaiJinMianKeng, // �׽���ӿ���������������ֹ������Ч������
    BlackGold, // �ڽ�Ч��

}
/// <summary>
/// ��������ʵ���࣬�洢���ſ��Ƶ���������
/// </summary>
[System.Serializable]
public class CardData
{
    public int id;                      // ���Ƶ�ΨһID
    public int cardId => id;            // ���ݾɴ����cardId����
    public string cardName;             // ���Ƶ���ʾ����
    public string description;          // ���Ƶ�Ч������
    public CardType cardType;           // ���Ƶ�����
    public CardEffectType effectType;   // ���Ƶ�Ч������
    public int value;                   // Ч������ֵ�����������Ǯ���������ƶ��ĸ�������
    /// <summary>
    /// �������ݵĹ��캯��
    /// </summary>
    public CardData(int id, string name, string desc, CardType type, CardEffectType effect, int val = 0)
    {
        this.id = id;
        this.cardName = name;
        this.description = desc;
        this.cardType = type;
        this.effectType = effect;
        this.value = val;
    }
}