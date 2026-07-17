using UnityEngine;

[System.Serializable]
public class CoinPack
{
    public string productId;
    public int coins;
    public int bonus;
    public string price;
    public int sortOrder;
    public bool isPopular;
    public string discount;
    public string backgroundImageName;
}

[System.Serializable]
public class ShopConfig
{
    public CoinPack[] coinPacks;
}
