
// GridData.cs
/// <summary>
/// ��ͼ��������ö�٣��������и��ӵĹ�������
/// </summary>
/// <summary>
/// ���ͼ����ö�٣������������ͼ������
/// </summary>
/// <summary>
/// ��ͼ���������࣬�洢�������ӵ�������������
/// </summary>
public class GridData
{
    public int id;                 // ���ӵ�ΨһID
    public GridType type;          // ���ӵĹ�������
    public string gridName;        // ���ӵ���ʾ����
    public MapType mapType;        // ���������ĵ�ͼ���ͣ���ͨ/����/����/����Υ�棩
    // �ز����͸��ӵ�������ò���
    public int buyPrice;       // �ز��Ĺ���۸����ռ��õز�ʱ��Ҫ֧���ļ۸�
    public int seizePrice;    // �ز���ǿռ�۸����ǿռ���˵ز�ʱ��Ҫ֧���ļ۸�
    public int reward;        // �ز������棬���·���Լ��ĵز�ʱ���Ի�õ�����
    public int interest;      // �ز�����Ϣ��ÿ�غϽ���ʱ��ҿ��ԴӸõز���õ���Ϣ
    public int sellPrice;     // �ز��Ļ��ռ۸���һ��ոõز�ʱ���Ի�õļ۸�
    /// <summary>
    /// ��ͨ��ͼ���ӵĹ��캯��
    /// </summary>
    public GridData(int id, GridType type, string name,
            int buyPrice = 0,
            int seizePrice = 0,
            int reward = 0,
            int interest = 0,
            int sellPrice = 0)
    {
        this.id = id;
        this.type = type;
        this.gridName = name;
        this.buyPrice = buyPrice;
        this.seizePrice = seizePrice;
        this.reward = reward;
        this.interest = interest;
        this.sellPrice = sellPrice;
    }
    /// <summary>
    /// �����ͼ������/���������ӵĹ��캯������Ҫָ�������ĵ�ͼ����
    /// </summary>
    public GridData(int id, GridType type, string name, MapType mapType,
           int buyPrice = 0,
           int seizePrice = 0,
           int reward = 0,
           int interest = 0,
           int sellPrice = 0)
    {
        this.id = id;
        this.type = type;
        this.gridName = name;
        this.mapType = mapType;
        this.buyPrice = buyPrice;
        this.seizePrice = seizePrice;
        this.reward = reward;
        this.interest = interest;
        this.sellPrice = sellPrice;
    }
}