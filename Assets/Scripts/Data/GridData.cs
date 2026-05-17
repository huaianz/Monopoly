
public class GridData
{
    public int id;
    public GridType type;
    public string gridName;
    public MapType mapType;

    public int buyPrice;
    public int seizePrice;
    public int reward;
    public int interest;
    public int sellPrice;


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