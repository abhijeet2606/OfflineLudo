using UnityEngine;
using Unity.Services.Core;
using Unity.Services.PushNotifications;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif

public class UGSManager : MonoBehaviour
{
    public static UGSManager Instance;

    private bool isSubscribed = false;
    private const string TOKEN_KEY = "PUSH_DEVICE_TOKEN";
    private const string COLD_START_KEY = "notification_cold_start";
    private const string COLD_START_TITLE = "notification_cold_start_title";
    private const string COLD_START_BODY  = "notification_cold_start_body";

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Check if app was cold-started by a notification tap
        // Store flag so we can track it once analytics is ready
        DetectColdStartNotification();
    }

    private async void Start()
    {
        try
        {
            // Only initialize if not already initialized (GameAnalyticsManager may have done it first)
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                Debug.Log("[UGS] Initializing Unity Gaming Services...");
                await UnityServices.InitializeAsync();
            }
            else
            {
                Debug.Log("[UGS] Unity Gaming Services already initialized.");
            }

#if UNITY_ANDROID
            SetupAndroidNotificationChannel();
#endif

            SubscribeOnce();
            await RegisterForPushNotificationsAsync();

            // Report cold start notification if app was opened by tapping one
            StartCoroutine(ReportColdStartIfPending());
        }
        catch (Exception e)
        {
            Debug.LogError("[UGS] Initialization failed: " + e.Message);
        }
    }

#if UNITY_ANDROID
    private void SetupAndroidNotificationChannel()
    {
        var channel = new AndroidNotificationChannel
        {
            Id = "default_channel",
            Name = "Default Notifications",
            Description = "General notifications",
            Importance = Importance.Default
        };

        AndroidNotificationCenter.RegisterNotificationChannel(channel);
        Debug.Log("[ANDROID] Notification channel registered");
    }
#endif

    private void SubscribeOnce()
    {
        if (isSubscribed) return;

        PushNotificationsService.Instance.OnRemoteNotificationReceived += OnNotificationReceived;
        isSubscribed = true;
    }

    private async Task RegisterForPushNotificationsAsync()
    {
        try
        {
            Debug.Log("[UGS] Registering device for push notifications...");
            string token = await PushNotificationsService.Instance.RegisterForPushNotificationsAsync();

            if (!string.IsNullOrEmpty(token))
            {
                Debug.Log("[UGS] Push Token received ✅");
                Debug.Log("[UGS] Token: " + token);

                PlayerPrefs.SetString(TOKEN_KEY, token);
                PlayerPrefs.Save();
            }
            else
            {
                Debug.LogWarning("[UGS] Token is empty check platform setup");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[UGS] Push registration failed ❌ " + e.Message);
        }
    }

    private void OnNotificationReceived(Dictionary<string, object> data)
    {
        Debug.Log("[UGS] Push notification received 📩");

        string title = "";
        string body  = "";

        foreach (var kv in data)
        {
            Debug.Log($"[UGS] {kv.Key}: {kv.Value}");
            if (kv.Key == "title") title = kv.Value?.ToString() ?? "";
            if (kv.Key == "body")  body  = kv.Value?.ToString() ?? "";
        }

        // Track in analytics (app was in foreground when notification arrived)
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackNotificationOpened(title, body, coldStart: false);

        // Increment Firebase counter
        NotificationAnalyticsManager.Instance?.RecordNotificationOpened(title, coldStart: false);
    }

    private void DetectColdStartNotification()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer")
                .GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            if (intent == null) return;

            using var extras = intent.Call<AndroidJavaObject>("getExtras");
            if (extras == null) return;

            // Unity push notifications pass data in the intent extras
            string title = extras.Call<string>("getString", "title") ?? "";
            string body  = extras.Call<string>("getString", "body")  ?? "";
            string notifId = extras.Call<string>("getString", "com.unity.gaming.services.push_notifications.NOTIFICATION_ID") ?? "";

            if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(notifId))
            {
                // App was opened by tapping a notification
                // Analytics may not be ready yet — store and report once ready
                PlayerPrefs.SetInt(COLD_START_KEY, 1);
                PlayerPrefs.SetString(COLD_START_TITLE, title);
                PlayerPrefs.SetString(COLD_START_BODY,  body);
                PlayerPrefs.Save();
                Debug.Log($"[UGS] Cold start from notification: {title}");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[UGS] Cold start detection failed: " + e.Message);
        }
#endif
    }

    private IEnumerator ReportColdStartIfPending()
    {
        // Wait for GameAnalyticsManager to be ready
        float timeout = 10f;
        float elapsed = 0f;
        while ((GameAnalyticsManager.Instance == null) && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (PlayerPrefs.GetInt(COLD_START_KEY, 0) == 1)
        {
            string title = PlayerPrefs.GetString(COLD_START_TITLE, "unknown");
            string body  = PlayerPrefs.GetString(COLD_START_BODY,  "");

            GameAnalyticsManager.Instance?.TrackNotificationOpened(title, body, coldStart: true);

            // Increment Firebase counter for cold start
            NotificationAnalyticsManager.Instance?.RecordNotificationOpened(title, coldStart: true);

            PlayerPrefs.DeleteKey(COLD_START_KEY);
            PlayerPrefs.DeleteKey(COLD_START_TITLE);
            PlayerPrefs.DeleteKey(COLD_START_BODY);
            PlayerPrefs.Save();
        }
    }

    public static string GetLastPushToken()
    {
        return PlayerPrefs.GetString(TOKEN_KEY, string.Empty);
    }
}
