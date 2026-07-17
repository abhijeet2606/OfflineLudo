using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Analytics;
using System.Threading.Tasks;

public static class AnalyticsEvents
{
    public const string FirstOpen = "first_open";
    public const string SessionStart = "session_start";
    public const string SessionEnd = "session_end";

    public const string ButtonClick = "button_click";
    public const string IapPurchase = "iap_purchase"; // generic IAP result event
}

public class GameAnalyticsManager : MonoBehaviour
{
    public static GameAnalyticsManager Instance;  // ✅ ADD THIS

    private static bool isInitialized = false;

    private async void Awake()
    {
        // ✅ SINGLETON SETUP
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

    // ---------------------------
    // INITIALIZATION
    // ---------------------------
    private async Task InitializeAnalyticsAsync()
    {
        if (isInitialized) return;

        try
        {
            await UnityServices.InitializeAsync();
            AnalyticsService.Instance.StartDataCollection();

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.Log("[Analytics] Initialized");
#endif

            if (!PlayerPrefs.HasKey("first_open_tracked"))
            {
                TrackFirstOpen();
                PlayerPrefs.SetInt("first_open_tracked", 1);
            }

            TrackSessionStart();

            isInitialized = true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Analytics] Init failed: " + e.Message);
        }
    }

    // ---------------------------
    // BASIC EVENTS
    // ---------------------------
    private void TrackFirstOpen()
    {
        var evt = new CustomEvent(AnalyticsEvents.FirstOpen);
        evt.Add("game_name", Application.productName);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    private void TrackSessionStart()
    {
        var evt = new CustomEvent(AnalyticsEvents.SessionStart);
        evt.Add("session_id", System.Guid.NewGuid().ToString());
        AnalyticsService.Instance.RecordEvent(evt);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            var evt = new CustomEvent(AnalyticsEvents.SessionEnd);
            AnalyticsService.Instance.RecordEvent(evt);
        }
    }

    private void OnApplicationQuit()
    {
        try
        {
            AnalyticsService.Instance.Flush();
        }
        catch { }
    }

    // ---------------------------
    // BUTTON CLICKS
    // ---------------------------
    public void TrackButtonClick(string buttonName)
    {
        var evt = new CustomEvent(AnalyticsEvents.ButtonClick);
        // Use param name 'name' to match dashboard schema
        evt.Add("name", buttonName);
        AnalyticsService.Instance.RecordEvent(evt);
    }

    // ---------------------------
    // IAP PURCHASE TRACKING (generic)
    // ---------------------------
    public void TrackIapResult(string productId, bool success, string reason = null)
    {
        var evt = new CustomEvent(AnalyticsEvents.IapPurchase);
        evt.Add("product_id", productId);
        evt.Add("result", success ? "success" : "failed");
        if (!string.IsNullOrEmpty(reason)) evt.Add("reason", reason);
        AnalyticsService.Instance.RecordEvent(evt);
    }
}
