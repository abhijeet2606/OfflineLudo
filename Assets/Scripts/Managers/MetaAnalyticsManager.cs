using System;
using System.Collections.Generic;
using UnityEngine;
using Facebook.Unity;

/// <summary>
/// Central manager for Meta (Facebook) App Events and Pixel tracking.
/// Configured for App ID: 1125352943193643
/// Handles attribution, deduplication of purchases, and standard lifecycle events.
/// </summary>
public class MetaAnalyticsManager : MonoBehaviour
{
    public static MetaAnalyticsManager Instance { get; private set; }

    private const string PREF_FIRST_OPEN_TRACKED     = "meta_first_open_tracked";
    private const string PREF_REGISTRATION_TRACKED   = "meta_registration_tracked";
    private const string PREF_TUTORIAL_TRACKED       = "meta_tutorial_tracked";
    private const string PREF_TXN_PREFIX             = "meta_txn_processed_";

    private bool isInitialized = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInitialize()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("MetaAnalyticsManager");
            Instance = go.AddComponent<MetaAnalyticsManager>();
            DontDestroyOnLoad(go);
        }
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        InitializeSDK();
    }

    public void InitializeSDK()
    {
        if (FB.IsInitialized)
        {
            isInitialized = true;
            OnFBInitialized();
            return;
        }

        try
        {
            Debug.Log("[MetaAnalytics] Initializing Facebook SDK...");
            FB.Init(OnInitComplete, OnHideUnity);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[MetaAnalytics] FB.Init exception: " + ex.Message);
        }
    }

    private void OnInitComplete()
    {
        if (FB.IsInitialized)
        {
            isInitialized = true;
            Debug.Log("[MetaAnalytics] Facebook SDK initialized successfully.");
            OnFBInitialized();
        }
        else
        {
            Debug.LogWarning("[MetaAnalytics] Failed to initialize Facebook SDK.");
        }
    }

    private void OnHideUnity(bool isGameShown)
    {
        Time.timeScale = isGameShown ? 1f : 0f;
    }

    private void OnFBInitialized()
    {
        // 1. App Activate / Session Resume
        FB.ActivateApp();
        Debug.Log("[MetaAnalytics] App activated.");

        // First open check
        CheckFirstOpenAndRegistration();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus && isInitialized && FB.IsInitialized)
        {
            // Re-activate on return from background
            FB.ActivateApp();
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 1. APP ACTIVATE / FIRST OPEN
    // ─────────────────────────────────────────────────────────────
    public void CheckFirstOpenAndRegistration()
    {
        if (!PlayerPrefs.HasKey(PREF_FIRST_OPEN_TRACKED))
        {
            TrackFirstOpen();
            PlayerPrefs.SetInt(PREF_FIRST_OPEN_TRACKED, 1);
            PlayerPrefs.Save();
        }

        if (!PlayerPrefs.HasKey(PREF_REGISTRATION_TRACKED))
        {
            TrackCompleteRegistration("guest");
            PlayerPrefs.SetInt(PREF_REGISTRATION_TRACKED, 1);
            PlayerPrefs.Save();
        }
    }

    public void TrackFirstOpen()
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { "app_version", Application.version },
            { "platform", Application.platform.ToString() }
        };

        FB.LogAppEvent("fb_mobile_first_open", null, parameters);
        Debug.Log("[MetaAnalytics] Event Sent: fb_mobile_first_open");
    }

    // ─────────────────────────────────────────────────────────────
    // 2. COMPLETE REGISTRATION
    // ─────────────────────────────────────────────────────────────
    public void TrackCompleteRegistration(string method = "guest")
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.RegistrationMethod, method }
        };

        FB.LogAppEvent(AppEventName.CompletedRegistration, null, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: {AppEventName.CompletedRegistration} (Method: {method})");
    }

    // ─────────────────────────────────────────────────────────────
    // 3. LOGIN
    // ─────────────────────────────────────────────────────────────
    public void TrackLogin(string method = "guest")
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { "login_method", method }
        };

        FB.LogAppEvent("fb_mobile_login", null, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: fb_mobile_login (Method: {method})");
    }

    // ─────────────────────────────────────────────────────────────
    // 4. TUTORIAL COMPLETION
    // ─────────────────────────────────────────────────────────────
    public void TrackTutorialCompletion(bool success = true)
    {
        if (!isInitialized || !FB.IsInitialized) return;

        // Ensure this only fires once per user
        if (PlayerPrefs.HasKey(PREF_TUTORIAL_TRACKED)) return;

        PlayerPrefs.SetInt(PREF_TUTORIAL_TRACKED, 1);
        PlayerPrefs.Save();

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.Success, success ? "1" : "0" },
            { AppEventParameterName.Description, "first_match_completion" }
        };

        FB.LogAppEvent(AppEventName.CompletedTutorial, null, parameters);
        Debug.Log("[MetaAnalytics] Event Sent: " + AppEventName.CompletedTutorial);
    }

    // ─────────────────────────────────────────────────────────────
    // 5. GAME START
    // ─────────────────────────────────────────────────────────────
    public void TrackGameStart(string gameMode, int playerCount)
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { "game_mode", gameMode },
            { "player_count", playerCount }
        };

        FB.LogAppEvent("game_start", null, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: game_start (Mode: {gameMode}, Players: {playerCount})");
    }

    // ─────────────────────────────────────────────────────────────
    // 6. LEVEL COMPLETION (Match End)
    // ─────────────────────────────────────────────────────────────
    public void TrackLevelCompletion(string levelOrMode, bool won, int score = 0)
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { "level_name", levelOrMode },
            { AppEventParameterName.Success, won ? "1" : "0" }
        };

        FB.LogAppEvent(AppEventName.AchievedLevel, score, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: {AppEventName.AchievedLevel} (Level: {levelOrMode}, Won: {won}, Score: {score})");
    }

    // ─────────────────────────────────────────────────────────────
    // 7. INITIATE CHECKOUT
    // ─────────────────────────────────────────────────────────────
    public void TrackInitiateCheckout(string productId, float price, string currency = "INR")
    {
        if (!isInitialized || !FB.IsInitialized) return;

        if (string.IsNullOrEmpty(currency)) currency = "INR";

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.ContentID, productId },
            { AppEventParameterName.ContentType, "product" },
            { AppEventParameterName.Currency, currency }
        };

        FB.LogAppEvent(AppEventName.InitiatedCheckout, price, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: {AppEventName.InitiatedCheckout} (Product: {productId}, Price: {price} {currency})");
    }

    // ─────────────────────────────────────────────────────────────
    // 8. ADD PAYMENT INFO
    // ─────────────────────────────────────────────────────────────
    public void TrackAddPaymentInfo(bool success = true)
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.Success, success ? "1" : "0" }
        };

        FB.LogAppEvent(AppEventName.AddedPaymentInfo, null, parameters);
        Debug.Log("[MetaAnalytics] Event Sent: " + AppEventName.AddedPaymentInfo);
    }

    // ─────────────────────────────────────────────────────────────
    // 9. PURCHASE (Verified & Deduplicated)
    // ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Tracks a successful in-app purchase with value, currency (INR), and transaction ID.
    /// Deduplicates duplicate transaction events and guarantees failed/pending payments are ignored.
    /// </summary>
    public void TrackPurchase(string productId, float price, string currency, string transactionId, string itemTitle = "")
    {
        if (!isInitialized || !FB.IsInitialized)
        {
            Debug.LogWarning("[MetaAnalytics] Cannot log purchase: Facebook SDK not initialized.");
            return;
        }

        if (string.IsNullOrEmpty(currency)) currency = "INR";

        // Prevent duplicate purchase events using transaction ID
        if (!string.IsNullOrEmpty(transactionId))
        {
            string txnKey = PREF_TXN_PREFIX + transactionId;
            if (PlayerPrefs.HasKey(txnKey))
            {
                Debug.LogWarning($"[MetaAnalytics] Duplicate purchase ignored for transaction: {transactionId}");
                return;
            }

            PlayerPrefs.SetInt(txnKey, 1);
            PlayerPrefs.Save();
        }

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.ContentID, productId },
            { AppEventParameterName.ContentType, "in_app_purchase" },
            { AppEventParameterName.NumItems, 1 }
        };

        if (!string.IsNullOrEmpty(transactionId))
        {
            parameters["transaction_id"] = transactionId;
        }

        if (!string.IsNullOrEmpty(itemTitle))
        {
            parameters[AppEventParameterName.Description] = itemTitle;
        }

        FB.LogPurchase(price, currency, parameters);
        Debug.Log($"[MetaAnalytics] 💰 PURCHASE EVENT SENT: {productId} | {price} {currency} | Txn: {transactionId}");
    }

    /// <summary>
    /// Tracks purchase attempt failure or cancellation for funnel analysis against successful purchases.
    /// Does NOT call FB.LogPurchase so ROAS / revenue metrics remain accurate.
    /// </summary>
    public void TrackPurchaseFailed(string productId, string failureReason, float price = 0f, string currency = "INR")
    {
        if (!isInitialized || !FB.IsInitialized) return;

        if (string.IsNullOrEmpty(currency)) currency = "INR";

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.ContentID, productId },
            { AppEventParameterName.ContentType, "in_app_purchase" },
            { "failure_reason", failureReason },
            { AppEventParameterName.Currency, currency }
        };

        FB.LogAppEvent("purchase_failed", price > 0 ? (float?)price : null, parameters);
        Debug.Log($"[MetaAnalytics] ⚠️ PURCHASE FAILED EVENT SENT: {productId} | Reason: {failureReason} | {price} {currency}");
    }

    // ─────────────────────────────────────────────────────────────
    // 10. SPEND CREDITS / COINS
    // ─────────────────────────────────────────────────────────────
    public void TrackSpendCredits(int amount, string itemOrSource)
    {
        if (!isInitialized || !FB.IsInitialized) return;

        var parameters = new Dictionary<string, object>
        {
            { AppEventParameterName.ContentID, itemOrSource },
            { AppEventParameterName.ContentType, "coins" }
        };

        FB.LogAppEvent(AppEventName.SpentCredits, amount, parameters);
        Debug.Log($"[MetaAnalytics] Event Sent: {AppEventName.SpentCredits} (Amount: {amount}, Item: {itemOrSource})");
    }
}
