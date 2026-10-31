using UnityEngine;
using UnityEngine.Purchasing;
using System;
using UnityEngine.SceneManagement;

public class IAPManager : MonoBehaviour, IStoreListener
{
    public static IAPManager Instance;
    public static Action OnNoAdsGranted; // Broadcast when no-ads is granted/restored

    private static IStoreController storeController;
    private static IExtensionProvider storeExtensionProvider;

    // Product ID must match Play Console + App Store Connect
    public const string PRODUCT_NO_ADS = "no_ads_offline_ludo";
    
    // Coin pack product IDs - THESE MUST MATCH WHAT YOU CREATED IN GOOGLE PLAY CONSOLE!
    public const string PRODUCT_COINS_SMALL = "coins_small";
    public const string PRODUCT_COINS_MEDIUM = "coins_medium";
    public const string PRODUCT_COINS_LARGE = "coins_large";
    public const string PRODUCT_COINS_XL = "coins_xl";
    public const string PRODUCT_COINS_XXL = "coins_xxl";

    public static Action<string> OnCoinPackPurchased; // productId parameter
    public static Action<string> OnCoinPackPurchaseFailed; // productId parameter
    public static Action OnIAPInitialized; // Triggered when IAP is fully initialized

    [SerializeField] private GameObject noAdsButton1;
    [SerializeField] private GameObject noAdsButton2;
    [SerializeField] private GameObject rewardedAdsButton;
    [SerializeField] private string noAdsButton1Name;
    [SerializeField] private string noAdsButton2Name;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (storeController == null)
            InitializeIAP();

        ApplyNoAdsUIState();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // ----------------------------
    // INITIALIZE IAP
    // ----------------------------
    public void InitializeIAP()
    {
        var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());

        // Add non-consumable remove-ads product
        builder.AddProduct(PRODUCT_NO_ADS, ProductType.NonConsumable);
        
        // Add consumable coin pack products
        builder.AddProduct(PRODUCT_COINS_SMALL, ProductType.Consumable);
        builder.AddProduct(PRODUCT_COINS_MEDIUM, ProductType.Consumable);
        builder.AddProduct(PRODUCT_COINS_LARGE, ProductType.Consumable);
        builder.AddProduct(PRODUCT_COINS_XL, ProductType.Consumable);
        builder.AddProduct(PRODUCT_COINS_XXL, ProductType.Consumable);

        UnityPurchasing.Initialize(this, builder);
        Debug.Log("[IAP] Initializing…");
    }

    // ----------------------------
    // IStoreListener
    // ----------------------------
    public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
    {
        Debug.Log("[IAP] Initialized Successfully");
        storeController = controller;
        storeExtensionProvider = extensions;

        // Trigger event so ShopManager knows to refresh
        try { OnIAPInitialized?.Invoke(); } 
        catch (Exception e) { Debug.LogWarning("[IAP] OnIAPInitialized error: " + e.Message); }

        // Auto-restore purchase
        Product noAds = storeController.products.WithID(PRODUCT_NO_ADS);

        if (noAds != null && noAds.hasReceipt)
        {
            // Persist entitlement locally so UI can hide buttons after reinstall
            GrantNoAds(true);
            Debug.Log("[IAP] No Ads restored automatically.");
        }
    }

    public void OnInitializeFailed(InitializationFailureReason error)
    {
        Debug.LogError("[IAP] Initialization Failed: " + error);
        GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, false, "init_failed_" + error);
    }

    public void OnInitializeFailed(InitializationFailureReason error, string message)
    {
        Debug.LogError("[IAP] Initialization Failed: " + error + " | " + message);
        GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, false, "init_failed_" + message);
    }

    // ----------------------------
    // BUY NO ADS
    // ----------------------------
    public void BuyNoAds()
    {
        if (storeController == null)
        {
            Debug.LogWarning("[IAP] Not initialized yet, retrying...");
            InitializeIAP();
            return;
        }

        // Track user clicked purchase button
        GameAnalyticsManager.Instance.TrackButtonClick("no_ads_button");

        // Track Meta Initiate Checkout & Add Payment Info
        float price = GetProductPrice(PRODUCT_NO_ADS);
        string currency = GetProductCurrency(PRODUCT_NO_ADS);
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackInitiateCheckout(PRODUCT_NO_ADS, price, currency);
            MetaAnalyticsManager.Instance.TrackAddPaymentInfo(true);
        }

        Debug.Log("[IAP] Purchasing NO ADS…");
        storeController.InitiatePurchase(PRODUCT_NO_ADS);
    }

    // ----------------------------
    // BUY COIN PACKS
    // ----------------------------
    public void BuyCoinPack(string productId)
    {
        if (storeController == null)
        {
            Debug.LogWarning("[IAP] Not initialized yet, retrying...");
            InitializeIAP();
            return;
        }

        // Track Meta Initiate Checkout & Add Payment Info
        float price = GetProductPrice(productId);
        string currency = GetProductCurrency(productId);
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackInitiateCheckout(productId, price, currency);
            MetaAnalyticsManager.Instance.TrackAddPaymentInfo(true);
        }

        Debug.Log($"[IAP] Purchasing coin pack: {productId}");
        storeController.InitiatePurchase(productId);
    }

    // ----------------------------
    // PURCHASE RESULT
    // ----------------------------
    public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
    {
        Debug.Log("[IAP] Purchase Success: " + args.purchasedProduct.definition.id);

        // Track Meta Pixel Purchase event with revenue, currency (INR) and transaction ID (deduplicated)
        float purchasePrice = (float)args.purchasedProduct.metadata.localizedPrice;
        string purchaseCurrency = string.IsNullOrEmpty(args.purchasedProduct.metadata.isoCurrencyCode) ? "INR" : args.purchasedProduct.metadata.isoCurrencyCode;
        string txnId = args.purchasedProduct.transactionID;
        string itemTitle = args.purchasedProduct.metadata.localizedTitle;

        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackPurchase(args.purchasedProduct.definition.id, purchasePrice, purchaseCurrency, txnId, itemTitle);
        }

        if (args.purchasedProduct.definition.id == PRODUCT_NO_ADS)
        {
            GrantNoAds(true);

            // Track analytics purchase success
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, true, null);

        }
        else if (IsCoinPackProduct(args.purchasedProduct.definition.id))
        {
            // Coin pack purchased - trigger event for ShopManager
            Debug.Log("[IAP] Coin pack purchased: " + args.purchasedProduct.definition.id);
            
            try { OnCoinPackPurchased?.Invoke(args.purchasedProduct.definition.id); } 
            catch (Exception e) { Debug.LogWarning("[IAP] OnCoinPackPurchased error: " + e.Message); }

            // Track analytics for coin pack
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackIapResult(args.purchasedProduct.definition.id, true, null);
        }

        return PurchaseProcessingResult.Complete;
    }

    public void OnPurchaseFailed(Product product, PurchaseFailureReason failureReason)
    {
        Debug.LogError("[IAP] Purchase Failed: " + failureReason);

        string productId = (product != null && product.definition != null) ? product.definition.id : "unknown";
        float failedPrice = GetProductPrice(productId);
        string failedCurrency = GetProductCurrency(productId);

        // Track Meta Pixel purchase failure / cancellation for funnel drop-off analysis
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackPurchaseFailed(productId, failureReason.ToString(), failedPrice, failedCurrency);
        }

        if (productId == PRODUCT_NO_ADS)
        {
            // Track analytics purchase failure
            if (GameAnalyticsManager.Instance != null)
            {
                GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, false, failureReason.ToString());
                GameAnalyticsManager.Instance.TrackError("iap_failure", $"No ads purchase failed: {failureReason}");
            }
        }
        else if (IsCoinPackProduct(productId))
        {
            // Coin pack failed - trigger event
            Debug.LogError("[IAP] Coin pack purchase failed: " + productId + " | " + failureReason);
            
            try { OnCoinPackPurchaseFailed?.Invoke(productId); } 
            catch (Exception e) { Debug.LogWarning("[IAP] OnCoinPackPurchaseFailed error: " + e.Message); }

            // Track analytics for coin pack failure
            if (GameAnalyticsManager.Instance != null)
            {
                GameAnalyticsManager.Instance.TrackIapResult(productId, false, failureReason.ToString());
                GameAnalyticsManager.Instance.TrackError("iap_failure", $"Coin pack {productId} failed: {failureReason}");
            }
        }
    }

    private bool IsCoinPackProduct(string productId)
    {
        return productId == PRODUCT_COINS_SMALL ||
               productId == PRODUCT_COINS_MEDIUM ||
               productId == PRODUCT_COINS_LARGE ||
               productId == PRODUCT_COINS_XL ||
               productId == PRODUCT_COINS_XXL;
    }

    // ----------------------------
    // GET PRODUCT METADATA (LOCALIZED PRICES)
    // ----------------------------
    public string GetLocalizedPrice(string productId)
    {
        if (storeController == null) return "";

        Product product = storeController.products.WithID(productId);
        if (product != null && product.metadata != null)
        {
            return product.metadata.localizedPriceString;
        }
        return "";
    }

    public Product GetProduct(string productId)
    {
        if (storeController == null) return null;
        return storeController.products.WithID(productId);
    }

    public float GetProductPrice(string productId)
    {
        if (storeController == null) return 0f;
        Product p = storeController.products.WithID(productId);
        if (p != null && p.metadata != null)
        {
            return (float)p.metadata.localizedPrice;
        }
        return 0f;
    }

    public string GetProductCurrency(string productId)
    {
        if (storeController == null) return "INR";
        Product p = storeController.products.WithID(productId);
        if (p != null && p.metadata != null && !string.IsNullOrEmpty(p.metadata.isoCurrencyCode))
        {
            return p.metadata.isoCurrencyCode;
        }
        return "INR";
    }

    public bool IsIAPInitialized()
    {
        return storeController != null;
    }

    // ----------------------------
    // RESTORE PURCHASES (iOS)
    // ----------------------------
    public void RestorePurchases()
    {
#if UNITY_IOS
        var apple = storeExtensionProvider.GetExtension<IAppleExtensions>();
        apple.RestoreTransactions((bool result, string message) =>
        {
            Debug.Log("[IAP] Restore result: " + result + " | " + message);

            if (result)
                GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, true, null);

            else
                GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, false, string.IsNullOrEmpty(message) ? "restore_failed" : ("restore_failed_" + message));
        });
#else
        Debug.Log("[IAP] Restore only required on iOS.");
#endif
    }

    // ----------------------------
    // GRANT NO ADS
    // ----------------------------

    //only for testing 
    public void ResetNoAds()
    {
        PlayerPrefs.SetInt("NO_ADS", 0);
        PlayerPrefs.Save();
    }
    private void GrantNoAds(bool save)
    {
        if (save)
        {
            PlayerPrefs.SetInt("NO_ADS", 1);
            PlayerPrefs.Save();
        }

        Debug.Log("[IAP] NO ADS Granted!");

        // Immediately hide ads
        if (GoogleAdsManager.Instance != null)
            GoogleAdsManager.Instance.HideBannerFromUI();

        HideNoAdsButtons();

        // Notify listeners (e.g., UI) to update visibility
        try { OnNoAdsGranted?.Invoke(); } catch (Exception e) { Debug.LogWarning("[IAP] OnNoAdsGranted error: " + e.Message); }
    }

    private void ApplyNoAdsUIState()
    {
        if (PlayerPrefs.GetInt("NO_ADS", 0) == 1)
            HideNoAdsButtons();
    }

    private void HideNoAdsButtons()
    {
        if (noAdsButton1 == null && !string.IsNullOrEmpty(noAdsButton1Name))
            noAdsButton1 = GameObject.Find(noAdsButton1Name);
        if (noAdsButton2 == null && !string.IsNullOrEmpty(noAdsButton2Name))
            noAdsButton2 = GameObject.Find(noAdsButton2Name);

        if (noAdsButton1 != null) noAdsButton1.SetActive(false);
        if (noAdsButton2 != null) noAdsButton2.SetActive(false);
        if (rewardedAdsButton != null) rewardedAdsButton.SetActive(false);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyNoAdsUIState();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}

