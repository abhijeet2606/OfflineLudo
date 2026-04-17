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

    [SerializeField] private GameObject noAdsButton1;
    [SerializeField] private GameObject noAdsButton2;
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

        Debug.Log("[IAP] Purchasing NO ADS…");
        storeController.InitiatePurchase(PRODUCT_NO_ADS);
    }

    // ----------------------------
    // PURCHASE RESULT
    // ----------------------------
    public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
    {
        Debug.Log("[IAP] Purchase Success: " + args.purchasedProduct.definition.id);

        if (args.purchasedProduct.definition.id == PRODUCT_NO_ADS)
        {
            GrantNoAds(true);

            // Track analytics purchase success
            GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, true, null);

        }

        return PurchaseProcessingResult.Complete;
    }

    public void OnPurchaseFailed(Product product, PurchaseFailureReason failureReason)
    {
        Debug.LogError("[IAP] Purchase Failed: " + failureReason);

        // Track analytics purchase failure
        GameAnalyticsManager.Instance.TrackIapResult(PRODUCT_NO_ADS, false, failureReason.ToString());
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

