
public enum CardType
{
    Normal,
    Special,
    Item,
    BlackGoldCard,
}


public enum CardEffectType
{

    GainMoney,
    LoseMoney,
    GainHp,
    LoseHp,

    StopTurn,
    ExtraDice,
    MoveForward,
    FreeRent,
    DoubleIncome,

    Shield,
    SpeedUp,
    LuckyCard,
    BlackCard,
    YanWangTie,
    TianShen,
    BaiJinMianKeng,
    BlackGold,

}


[System.Serializable]
public class CardData
{
    public int id;
    public int cardId => id;
    public string cardName;
    public string description;
    public CardType cardType;
    public CardEffectType effectType;
    public int value;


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