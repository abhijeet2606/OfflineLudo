using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;
using System.Collections;

[System.Serializable]
public class ShopBackgroundSprite
{
    public string productId;
    public Sprite backgroundSprite;
}

public class ShopManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject shopPanel;
    public Transform productsContainer;
    public ShopProductUI productPrefab;
    public GameObject adsStatusPanel;
    public Text adsStatusText;
    public float panelDisplayTime = 3f;

    private Coroutine hidePanelCoroutine;

    [Header("Background Sprites")]
    public List<ShopBackgroundSprite> backgroundSprites = new List<ShopBackgroundSprite>();

    [Header("Settings")]
    public string dummyJsonFileName = "shop_config_dummy";
    public bool useDummyData = true;

    private ShopConfig currentConfig;
    private List<ShopProductUI> spawnedProducts = new List<ShopProductUI>();
    private CoinPack pendingPurchasePack;

    public static ShopManager Instance { get; private set; }

    private void Awake()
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

    private void OnEnable()
    {
        Debug.Log("[ShopManager] OnEnable - subscribing to IAP events");
        IAPManager.OnCoinPackPurchased += HandleCoinPackPurchased;
        IAPManager.OnCoinPackPurchaseFailed += HandleCoinPackPurchaseFailed;
        IAPManager.OnIAPInitialized += OnIAPInitialized;
    }

    private void OnDisable()
    {
        Debug.Log("[ShopManager] OnDisable - unsubscribing from IAP events");
        IAPManager.OnCoinPackPurchased -= HandleCoinPackPurchased;
        IAPManager.OnCoinPackPurchaseFailed -= HandleCoinPackPurchaseFailed;
        IAPManager.OnIAPInitialized -= OnIAPInitialized;
    }

    public void OpenShop()
    {
        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
        }

        // Analytics: Track shop open
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackShopEvent("open");

        LoadShopConfig();
        SpawnProducts();
    }

    public void CloseShop()
    {
        // Analytics: Track shop close
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackShopEvent("close");

        if (shopPanel != null)
            shopPanel.SetActive(false);
    }

    private void OnIAPInitialized()
    {
        if (shopPanel != null && shopPanel.activeSelf)
        {
            SpawnProducts();
        }
    }

    private void LoadShopConfig()
    {
        if (useDummyData)
        {
            LoadDummyConfig();
        }
        else
        {
            LoadFromApi();
        }
    }

    private void LoadDummyConfig()
    {
        TextAsset jsonFile = Resources.Load<TextAsset>(dummyJsonFileName);
        if (jsonFile != null)
        {
            currentConfig = JsonUtility.FromJson<ShopConfig>(jsonFile.text);
        }
    }

    private void LoadFromApi()
    {
    }

    private void SpawnProducts()
    {
        ClearExistingProducts();

        if (currentConfig == null || currentConfig.coinPacks == null)
        {
            return;
        }

        var sortedPacks = currentConfig.coinPacks.OrderBy(p => p.sortOrder).ToArray();

        foreach (var pack in sortedPacks)
        {
            SpawnProduct(pack);
        }
    }

    private void SpawnProduct(CoinPack pack)
    {
        if (productPrefab == null || productsContainer == null)
        {
            return;
        }

        ShopProductUI productUI = Instantiate(productPrefab, productsContainer);

        productUI.Initialize(pack, OnProductBuyClicked);

        SetProductBackground(productUI, pack);

        UpdatePriceFromPlayStore(productUI, pack.productId, pack);

        spawnedProducts.Add(productUI);
    }

    private void UpdatePriceFromPlayStore(ShopProductUI productUI, string productId, CoinPack pack)
    {
#if UNITY_EDITOR
        if (pack != null && !string.IsNullOrEmpty(pack.price))
        {
            productUI.SetPrice(pack.price);
        }
#else
        if (IAPManager.Instance != null)
        {
            string localizedPrice = IAPManager.Instance.GetLocalizedPrice(productId);
            if (!string.IsNullOrEmpty(localizedPrice))
            {
                productUI.SetPrice(localizedPrice);
                return;
            }
        }
        
        if (pack != null && !string.IsNullOrEmpty(pack.price))
        {
            productUI.SetPrice(pack.price);
        }
#endif
    }

    private void SetProductBackground(ShopProductUI productUI, CoinPack pack)
    {
        if (productUI == null) return;

        if (!string.IsNullOrEmpty(pack.productId))
        {
            Sprite backgroundSprite = GetBackgroundSpriteForProduct(pack.productId);
            if (backgroundSprite != null)
            {
                productUI.SetBackgroundSprite(backgroundSprite);
            }
        }
    }

    private Sprite GetBackgroundSpriteForProduct(string productId)
    {
        if (backgroundSprites == null) return null;

        foreach (var bg in backgroundSprites)
        {
            if (bg != null && bg.productId == productId)
            {
                return bg.backgroundSprite;
            }
        }
        return null;
    }

    private void ClearExistingProducts()
    {
        foreach (var product in spawnedProducts)
        {
            if (product != null)
                Destroy(product.gameObject);
        }
        spawnedProducts.Clear();
    }

    private void OnProductBuyClicked(CoinPack pack)
    {
        InitiatePurchase(pack);
    }

    private void InitiatePurchase(CoinPack pack)
    {
        Debug.Log($"[ShopManager] InitiatePurchase called for product: {pack.productId}");
        pendingPurchasePack = pack;

        if (IAPManager.Instance != null)
        {
            Debug.Log("[ShopManager] IAPManager found - calling BuyCoinPack");
            IAPManager.Instance.BuyCoinPack(pack.productId);
        }
        else
        {
            Debug.LogWarning("[ShopManager] IAPManager is null!");
        }
    }

    private void HandleCoinPackPurchased(string productId)
    {
        Debug.Log($"[ShopManager] HandleCoinPackPurchased called for product: {productId}");
        if (pendingPurchasePack != null)
        {
            Debug.Log($"[ShopManager] pendingPurchasePack product: {pendingPurchasePack.productId}");
            if (pendingPurchasePack.productId == productId)
            {
                Debug.Log("[ShopManager] Product match - processing success");
                OnPurchaseSuccess(pendingPurchasePack);
                pendingPurchasePack = null;
            }
        }
        else
        {
            Debug.LogWarning("[ShopManager] pendingPurchasePack is null!");
        }
    }

    private void HandleCoinPackPurchaseFailed(string productId)
    {
        Debug.Log($"[ShopManager] HandleCoinPackPurchaseFailed called for product: {productId}");
        pendingPurchasePack = null;
        ShowStatus("Purchase failed!");

        // Analytics: Track shop purchase failure
        if (GameAnalyticsManager.Instance != null)
        {
            GameAnalyticsManager.Instance.TrackShopEvent("purchase_failed", productId);
            GameAnalyticsManager.Instance.TrackError("iap_failure", $"Shop purchase failed: {productId}");
        }
    }

    private void OnPurchaseSuccess(CoinPack pack)
    {
        int totalCoins = pack.coins + pack.bonus;
        Debug.Log($"[ShopManager] OnPurchaseSuccess - giving {totalCoins} coins");

        // Analytics: Track shop purchase success
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackShopEvent("purchase_success", pack.productId);

        if (ProgressDataManager.Instance != null)
        {
            Debug.Log("[ShopManager] ProgressDataManager found - adding coins");
            ProgressDataManager.Instance.AddCoins(totalCoins);
        }
        else
        {
            Debug.LogWarning("[ShopManager] ProgressDataManager is null!");
            // Fallback: directly update PlayerPrefs
            int currentCoins = PlayerPrefs.GetInt("TotalCoins", 0);
            PlayerPrefs.SetInt("TotalCoins", currentCoins + totalCoins);
            PlayerPrefs.Save();
            Debug.Log($"[ShopManager] Fallback: Updated PlayerPrefs directly - old: {currentCoins}, new: {currentCoins + totalCoins}");
        }

        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            Debug.Log("[ShopManager] UIManager found - updating currency UI");
            // If useInspectorData is true, update testCoins too
            if (uiManager.useInspectorData)
            {
                int newTotal = PlayerPrefs.GetInt("TotalCoins", 0);
                uiManager.testCoins = newTotal;
                Debug.Log($"[ShopManager] useInspectorData is true - set testCoins to {newTotal}");
            }
            uiManager.UpdateCurrencyUI();
        }
        else
        {
            Debug.LogWarning("[ShopManager] UIManager is null!");
        }

        ShowStatus($"{totalCoins} coins received");
        Debug.Log("[ShopManager] ShowStatus called");

        // Play coin sound
        if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
            GameManager.gm.coinSoundClip.Play();
    }

    private void ShowStatus(string text)
    {
        Debug.Log($"[ShopManager] ShowStatus called with text: {text}");
        if (adsStatusPanel != null)
        {
            Debug.Log("[ShopManager] adsStatusPanel found - activating");
            adsStatusPanel.SetActive(true);
        }
        else
        {
            Debug.LogWarning("[ShopManager] adsStatusPanel is null!");
        }

        if (adsStatusText != null)
        {
            Debug.Log("[ShopManager] adsStatusText found - setting text");
            adsStatusText.text = text;
        }
        else
        {
            Debug.LogWarning("[ShopManager] adsStatusText is null!");
        }

        if (hidePanelCoroutine != null)
        {
            StopCoroutine(hidePanelCoroutine);
        }

        hidePanelCoroutine = StartCoroutine(HidePanelAfterDelay());
    }

    private System.Collections.IEnumerator HidePanelAfterDelay()
    {
        yield return new WaitForSeconds(panelDisplayTime);

        if (adsStatusPanel != null)
        {
            adsStatusPanel.SetActive(false);
        }
    }
}
