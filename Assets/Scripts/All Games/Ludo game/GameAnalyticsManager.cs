using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Analytics;
using System.Threading.Tasks;
using System;
using System.Collections;
using System.Collections.Generic;

// ───────────────────────────────────────────────────────────────
// Event name constants — 17 event types (well under Unity's 100 limit)
// ───────────────────────────────────────────────────────────────
public static class AnalyticsEvents
{
    // Session
    public const string FirstOpen    = "first_open";
    public const string SessionStart = "session_start";
    public const string SessionEnd   = "session_end";

    // Screen & UI
    public const string ScreenView   = "screen_view";
    public const string ButtonClick  = "button_click";

    // Gameplay
    public const string GameStart    = "game_start";
    public const string GameEnd      = "game_end";
    public const string GameQuit     = "game_quit";

    // Monetization
    public const string AdEvent      = "ad_event";
    public const string IapPurchase  = "iap_purchase";

    // Economy & Shop
    public const string EconomyEvent = "economy_event";
    public const string ShopEvent    = "shop_event";

    // Engagement
    public const string DailyReward  = "daily_reward";

    // Game-Specific
    public const string LudoAction       = "ludo_action";
    public const string PlayModeSelect   = "play_mode_select";

    // Diagnostics
    public const string ErrorEvent       = "error_event";
    public const string PerformanceEvent = "performance_event";

    // Growth
    public const string FunnelStep   = "funnel_step";

    // Notifications
    public const string NotificationOpened = "notification_opened";
}

// ───────────────────────────────────────────────────────────────
// GameAnalyticsManager — singleton, DontDestroyOnLoad
// ───────────────────────────────────────────────────────────────
public class GameAnalyticsManager : MonoBehaviour
{
    public static GameAnalyticsManager Instance;

    private static bool isInitialized = false;

    // ── Session tracking ──
    private string  currentSessionId;
    private int     sessionNumber;
    private float   sessionStartTime;
    private int     screensVisitedCount;

    // ── Screen tracking ──
    private string  currentScreen = "";
    private float   screenOpenTime;
    private string  previousScreen = "";

    // ── Gameplay tracking ──
    private float   gameStartTime;
    private string  currentGameMode = "";
    private int     currentPlayerCount;

    // ── Performance tracking ──
    private List<float> fpsSamples = new List<float>();
    private float fpsMinThisSession = float.MaxValue;
    private Coroutine fpsSamplerCoroutine;

    // ── Shutdown safety ──
    private static bool isQuitting = false;

    // ── Safe recording helper ──
    private bool IsReady => isInitialized && !isQuitting && AnalyticsService.Instance != null;

    // ═══════════════════════════════════════════════════════════
    // LIFECYCLE
    // ═══════════════════════════════════════════════════════════

    private async void Awake()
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

        await InitializeAnalyticsAsync();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            try { FlushAndEndSession(); } catch (Exception e) { Debug.LogWarning("[Analytics] Pause flush error: " + e.Message); }
        }
        else if (isInitialized && !isQuitting)
        {
            // Returning from pause — treat as new session
            try { BeginSession(); } catch { }
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
        try { FlushAndEndSession(); } catch { }
    }

    // ═══════════════════════════════════════════════════════════
    // INITIALIZATION
    // ═══════════════════════════════════════════════════════════

    private async Task InitializeAnalyticsAsync()
    {
        if (isInitialized) return;

        try
        {
            // Only initialize if not already done (UGSManager may have done it first)
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }
            AnalyticsService.Instance.StartDataCollection();

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.Log("[Analytics] Initialized successfully");
#endif

            isInitialized = true;

            // First open (one-time)
            if (!PlayerPrefs.HasKey("first_open_tracked"))
            {
                TrackFirstOpen();
                PlayerPrefs.SetInt("first_open_tracked", 1);
                PlayerPrefs.Save();
            }

            // Start session
            BeginSession();

            // Start FPS sampler
            fpsSamplerCoroutine = StartCoroutine(SampleFPS());
        }
        catch (Exception e)
        {
            Debug.LogError("[Analytics] Init failed: " + e.Message);
        }
    }

    // ═══════════════════════════════════════════════════════════
    // 1. SESSION ANALYTICS
    // ═══════════════════════════════════════════════════════════

    private void BeginSession()
    {
        sessionNumber = PlayerPrefs.GetInt("analytics_session_number", 0) + 1;
        PlayerPrefs.SetInt("analytics_session_number", sessionNumber);
        PlayerPrefs.Save();

        currentSessionId    = Guid.NewGuid().ToString();
        sessionStartTime    = Time.realtimeSinceStartup;
        screensVisitedCount = 0;

        TrackSessionStart();
    }

    private void TrackFirstOpen()
    {
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackFirstOpen();
            MetaAnalyticsManager.Instance.TrackCompleteRegistration("guest");
        }

        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.FirstOpen);
        evt.Add("game_name",   Application.productName);
        evt.Add("app_version", Application.version);      // renamed: was game_version (broken schema)
        AnalyticsService.Instance.RecordEvent(evt);
    }

    private void TrackSessionStart()
    {
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackLogin("guest");
        }

        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.SessionStart);
        evt.Add("session_id",     currentSessionId);
        evt.Add("session_nums",    sessionNumber);              // renamed: was session_number (broken schema)
        evt.Add("app_version",    Application.version);       // renamed: was game_version   (broken schema)
        evt.Add("device_name",    SystemInfo.deviceModel);    // renamed: was device_model   (broken schema)
        evt.Add("os_name",        SystemInfo.operatingSystem); // renamed: was os_version     (broken schema)
        AnalyticsService.Instance.RecordEvent(evt);
    }

    private void FlushAndEndSession()
    {
        if (!isInitialized) return;

        // Stop FPS sampler to prevent coroutine access during shutdown
        if (fpsSamplerCoroutine != null)
        {
            try { StopCoroutine(fpsSamplerCoroutine); } catch { }
            fpsSamplerCoroutine = null;
        }

        try
        {
            if (AnalyticsService.Instance == null) return;

            // Close current screen if open
            if (!string.IsNullOrEmpty(currentScreen))
            {
                TrackScreenClose();
            }

            // Send performance data
            TrackPerformanceSnapshot();

            int durationSec = Mathf.RoundToInt(Time.realtimeSinceStartup - sessionStartTime);

            var evt = new CustomEvent(AnalyticsEvents.SessionEnd);
            evt.Add("session_id", currentSessionId);
            evt.Add("session_duration_sec", durationSec);
            evt.Add("screens_visited", screensVisitedCount);
            AnalyticsService.Instance.RecordEvent(evt);

            AnalyticsService.Instance.Flush();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Analytics] FlushAndEndSession error: " + e.Message);
        }
    }

    // ═══════════════════════════════════════════════════════════
    // 2. SCREEN ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Call when a screen/panel opens. Automatically closes the previous screen.
    /// </summary>
    public void TrackScreenOpen(string screenName)
    {
        if (!IsReady) return;

        // Auto-close previous screen
        if (!string.IsNullOrEmpty(currentScreen))
        {
            TrackScreenClose();
        }

        previousScreen  = currentScreen;
        currentScreen   = screenName;
        screenOpenTime  = Time.realtimeSinceStartup;
        screensVisitedCount++;
    }

    /// <summary>
    /// Sends the screen_view event with time spent. Called automatically on next TrackScreenOpen or session end.
    /// </summary>
    public void TrackScreenClose()
    {
        if (!IsReady || string.IsNullOrEmpty(currentScreen)) return;

        float timeSpent = Time.realtimeSinceStartup - screenOpenTime;

        var evt = new CustomEvent(AnalyticsEvents.ScreenView);
        evt.Add("screen_name", currentScreen);
        evt.Add("time_spent_sec", Mathf.RoundToInt(timeSpent));
        evt.Add("previous_screen", string.IsNullOrEmpty(previousScreen) ? "none" : previousScreen);
        AnalyticsService.Instance.RecordEvent(evt);

        currentScreen = "";
    }

    // ═══════════════════════════════════════════════════════════
    // 3. BUTTON CLICK ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track a button click with the current screen context.
    /// </summary>
    public void TrackButtonClick(string buttonName)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.ButtonClick);
        evt.Add("name",        buttonName);
        evt.Add("screen_name", string.IsNullOrEmpty(currentScreen) ? "unknown" : currentScreen);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 4. GAMEPLAY ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Call when a game match starts.
    /// </summary>
    public void TrackGameStart(int playerCount, string mode, int entryFee)
    {
        if (MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackGameStart(mode, playerCount);
        }

        if (!IsReady) return;

        gameStartTime      = Time.realtimeSinceStartup;
        currentGameMode    = mode;
        currentPlayerCount = playerCount;

        var evt = new CustomEvent(AnalyticsEvents.GameStart);
        evt.Add("player_count", playerCount);
        evt.Add("mode", mode);
        evt.Add("entry_fee", entryFee);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    /// <summary>
    /// Call when a game match ends (win/lose).
    /// </summary>
    public void TrackGameEnd(string result, int coinsEarned, int coinsLost)
    {
        if (MetaAnalyticsManager.Instance != null)
        {
            bool won = result == "win" || result == "won";
            MetaAnalyticsManager.Instance.TrackLevelCompletion(currentGameMode, won, coinsEarned);
            if (won)
            {
                MetaAnalyticsManager.Instance.TrackTutorialCompletion(true);
            }
        }

        if (!IsReady) return;

        int durationSec = Mathf.RoundToInt(Time.realtimeSinceStartup - gameStartTime);

        var evt = new CustomEvent(AnalyticsEvents.GameEnd);
        evt.Add("game_result",  result);         // renamed: was 'result' (wrong type on dashboard, can't change)
        evt.Add("mode",         currentGameMode);
        evt.Add("duration_sec", durationSec);
        evt.Add("player_count", currentPlayerCount);
        evt.Add("coins_earned", coinsEarned);
        evt.Add("coins_lost",   coinsLost);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    /// <summary>
    /// Call when player quits mid-game.
    /// </summary>
    public void TrackGameQuit(string reason)
    {
        if (!IsReady) return;

        int durationSec = Mathf.RoundToInt(Time.realtimeSinceStartup - gameStartTime);

        var evt = new CustomEvent(AnalyticsEvents.GameQuit);
        evt.Add("mode", currentGameMode);
        evt.Add("duration_sec", durationSec);
        evt.Add("reason", reason);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 5. AD ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track ad lifecycle events.
    /// adType: "rewarded", "interstitial", "banner"
    /// action: "requested", "loaded", "shown", "failed", "completed"
    /// placement: "spin_wheel", "double_reward", "free_coins", "game_over", etc.
    /// </summary>
    public void TrackAdEvent(string adType, string action, string placement = "")
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.AdEvent);
        evt.Add("ad_type", adType);
        evt.Add("action", action);
        if (!string.IsNullOrEmpty(placement))
            evt.Add("placement", placement);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 6. IAP ANALYTICS (enhanced)
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track IAP purchase result.
    /// </summary>
    public void TrackIapResult(string productId, bool success, string reason = null, int coinsAwarded = 0)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.IapPurchase);
        evt.Add("product_sku", productId);              // renamed: was 'product_id' (Integer on dashboard, we send String)
        evt.Add("iap_status",  success ? "success" : "failed"); // renamed: was 'purchase_result' (Constant schema false)
        if (!string.IsNullOrEmpty(reason)) evt.Add("reason", reason);
        if (coinsAwarded > 0)              evt.Add("coins_awarded", coinsAwarded);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 7. ERROR TRACKING
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track errors and failures.
    /// errorType: "ad_failure", "iap_failure", "api_failure", "network_error"
    /// </summary>
    public void TrackError(string errorType, string message)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.ErrorEvent);
        evt.Add("error_type", errorType);
        // Truncate message to avoid oversized events
        evt.Add("error_message", message.Length > 100 ? message.Substring(0, 100) : message);
        evt.Add("screen", string.IsNullOrEmpty(currentScreen) ? "unknown" : currentScreen);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 8. ECONOMY ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track coin earn/spend events.
    /// action: "earn" or "spend"
    /// source: "match_win", "daily_reward", "ad_reward", "iap", "spin_wheel", "entry_fee", "double_reward", "shop"
    /// </summary>
    public void TrackEconomy(string action, int amount, string source, int balanceAfter)
    {
        if (action == "spend" && MetaAnalyticsManager.Instance != null)
        {
            MetaAnalyticsManager.Instance.TrackSpendCredits(amount, source);
        }

        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.EconomyEvent);
        evt.Add("action", action);
        evt.Add("amount", amount);
        evt.Add("source", source);
        evt.Add("balance_after", balanceAfter);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 9. SHOP ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track shop interactions.
    /// action: "open", "close", "item_view", "purchase_start"
    /// </summary>
    public void TrackShopEvent(string action, string itemId = "", float timeSpentSec = 0f)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.ShopEvent);
        evt.Add("action", action);
        if (!string.IsNullOrEmpty(itemId)) evt.Add("shop_item", itemId);     // renamed: was 'item_id' (Constant schema false)
        if (timeSpentSec > 0f)             evt.Add("time_spent_sec", Mathf.RoundToInt(timeSpentSec));
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 10. DAILY REWARD / SPIN WHEEL ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track spin wheel / daily reward events.
    /// action: "spin", "video_spin", "claimed"
    /// </summary>
    public void TrackDailyReward(string action, int rewardAmount = 0, bool doubled = false)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.DailyReward);
        evt.Add("action", action);
        if (rewardAmount > 0) evt.Add("reward_amount", rewardAmount);
        evt.Add("doubled", doubled);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 11. LUDO-SPECIFIC ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track Ludo game-specific actions.
    /// action: "dice_roll", "token_move", "token_kill", "safe_zone", "home_reached", "extra_turn"
    /// </summary>
    public void TrackLudoAction(string action, string playerColor, int value = 0, bool isBot = false)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.LudoAction);
        evt.Add("action", action);
        evt.Add("player_color", playerColor);
        if (value > 0) evt.Add("value", value);
        evt.Add("is_bot", isBot);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    /// <summary>
    /// Track Rewarded 6 activation by player color and cumulative usage count.
    /// </summary>
    public void TrackRewardedSix(string playerColor, int countForColor, int totalCount)
    {
        if (!IsReady) return;

        // 1. Track in Ludo gameplay actions
        var evt = new CustomEvent(AnalyticsEvents.LudoAction);
        evt.Add("action", "rewarded_six");
        evt.Add("player_color", playerColor);
        evt.Add("value", countForColor);
        evt.Add("is_bot", false);
        AnalyticsService.Instance.RecordEvent(evt);

        // 2. Track in Ad monetization events
        TrackAdEvent("rewarded", "rewarded_six_granted", $"get_six_{playerColor}");

        Debug.Log($"[Analytics] Tracked Rewarded Six: Color='{playerColor}', CountForColor={countForColor}, TotalCount={totalCount}");
    }

    // ═══════════════════════════════════════════════════════════
    // 12. PERFORMANCE METRICS
    // ═══════════════════════════════════════════════════════════

    private IEnumerator SampleFPS()
    {
        while (true)
        {
            yield return new WaitForSeconds(5f); // Sample every 5 seconds
            float fps = 1f / Time.unscaledDeltaTime;
            fpsSamples.Add(fps);
            if (fps < fpsMinThisSession) fpsMinThisSession = fps;
        }
    }

    /// <summary>
    /// Sends aggregated performance data once per session (called at session end).
    /// </summary>
    private void TrackPerformanceSnapshot()
    {
        if (!IsReady || fpsSamples.Count == 0) return;

        float avgFps = 0f;
        for (int i = 0; i < fpsSamples.Count; i++)
            avgFps += fpsSamples[i];
        avgFps /= fpsSamples.Count;

        var evt = new CustomEvent(AnalyticsEvents.PerformanceEvent);
        evt.Add("avg_fps", Mathf.RoundToInt(avgFps));
        evt.Add("min_fps", Mathf.RoundToInt(fpsMinThisSession));
        evt.Add("memory_mb", Mathf.RoundToInt(SystemInfo.systemMemorySize));
        evt.Add("session_duration_sec", Mathf.RoundToInt(Time.realtimeSinceStartup - sessionStartTime));
        AnalyticsService.Instance.RecordEvent(evt);

        // Reset for next session
        fpsSamples.Clear();
        fpsMinThisSession = float.MaxValue;
    }

    // ═══════════════════════════════════════════════════════════
    // 13. FUNNEL ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track funnel progression steps.
    /// funnelName: "first_game", "first_purchase", "onboarding"
    /// step: "install", "home", "play", "finish", "shop", "purchase"
    /// </summary>
    public void TrackFunnelStep(string funnelName, string step, int stepNumber)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.FunnelStep);
        evt.Add("funnel_name", funnelName);
        evt.Add("step", step);
        evt.Add("step_number", stepNumber);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // 18. PLAY MODE SELECTION
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Track which play mode the player selected.
    /// mode: "play_with_coins" or "play_with_friends"
    /// playerCount: 2, 3, or 4 (for friends mode)
    /// </summary>
    public void TrackPlayModeSelect(string mode, int playerCount = 0)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.PlayModeSelect);
        evt.Add("mode", mode);
        if (playerCount > 0)
            evt.Add("player_count", playerCount);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ═══════════════════════════════════════════════════════════
    // HELPER — Get current screen name (for other scripts)
    // ═══════════════════════════════════════════════════════════

    public string GetCurrentScreen() => currentScreen;

    // ═══════════════════════════════════════════════════════════
    // 19. NOTIFICATION ANALYTICS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Call when a push notification is opened or received.
    /// notificationTitle: the notification name (e.g. "After Noon")
    /// coldStart: true if app was launched by tapping the notification
    /// </summary>
    public void TrackNotificationOpened(string notificationTitle, string notificationBody = "", bool coldStart = false)
    {
        if (!IsReady) return;
        var evt = new CustomEvent(AnalyticsEvents.NotificationOpened);
        evt.Add("notification_title", notificationTitle);
        evt.Add("notification_body",  notificationBody);
        evt.Add("cold_start",         coldStart);
        evt.Add("open_timestamp",     DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        AnalyticsService.Instance.RecordEvent(evt);
        AnalyticsService.Instance.Flush();

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        Debug.Log($"[Analytics] notification_opened: {notificationTitle} | cold_start={coldStart}");
#endif
    }
}