using UnityEngine;
using UnityEngine.UI;

public class ShopProductUI : MonoBehaviour
{
    [Header("UI Elements")]
    public Image backgroundImage;
    public Image coinIcon;
    public Text packTitleText;
    public Text coinsText;
    public Text bonusText;
    public Text priceText;
    public Text badgeText;
    public Button buyButton;
    public GameObject badgeContainer;
    public GameObject bonusContainer;

    private CoinPack currentPack;
    private System.Action<CoinPack> onBuyClicked;

    public void Initialize(CoinPack pack, System.Action<CoinPack> buyCallback)
    {
        currentPack = pack;
        onBuyClicked = buyCallback;

        UpdateUI();
    }

    public void SetBackgroundSprite(Sprite sprite)
    {
        if (backgroundImage != null)
        {
            backgroundImage.sprite = null;
            backgroundImage.color = Color.white;
            backgroundImage.type = Image.Type.Sliced;
            
            if (sprite != null)
            {
                backgroundImage.sprite = sprite;
            }
        }
    }

    public void SetPrice(string price)
    {
        if (priceText != null)
        {
            priceText.text = price;
        }
    }

    private void UpdateUI()
    {
        if (currentPack == null) return;

        int totalCoins = currentPack.coins + currentPack.bonus;

        if (packTitleText != null)
            packTitleText.text = GetPackTitle(currentPack.productId);

        if (coinsText != null)
            coinsText.text = $"{currentPack.coins} COINS";

        if (bonusContainer != null && currentPack.bonus > 0)
        {
            bonusContainer.SetActive(true);
            if (bonusText != null)
                bonusText.text = $"+{currentPack.bonus} BONUS";
        }
        else if (bonusContainer != null)
        {
            bonusContainer.SetActive(false);
        }

        if (priceText != null)
            priceText.text = currentPack.price;

        if (badgeContainer != null)
            badgeContainer.SetActive(!string.IsNullOrEmpty(currentPack.discount) || currentPack.isPopular);

        if (badgeText != null)
        {
            if (currentPack.isPopular && string.IsNullOrEmpty(currentPack.discount))
                badgeText.text = "POPULAR";
            else
                badgeText.text = currentPack.discount;
        }

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(OnBuyButtonClicked);
        }
    }

    private string GetPackTitle(string productId)
    {
        switch (productId.ToLower())
        {
            case "coins_small": return "BASIC PACK";
            case "coins_medium": return "POPULAR PACK";
            case "coins_large": return "MEGA PACK";
            case "coins_xl": return "ULTIMATE PACK";
            case "coins_xxl": return "LEGENDARY PACK";
            default: return "COINS PACK";
        }
    }

    private void OnBuyButtonClicked()
    {
        Debug.Log($"[Shop] Buy clicked for product: {currentPack.productId}");
        onBuyClicked?.Invoke(currentPack);
    }
}
