using UnityEngine;
using Unity.Services.Core;
using Unity.Services.PushNotifications;
using System;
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

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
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
                Debug.LogWarning("[UGS] Token is empty – check platform setup");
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

        foreach (var kv in data)
            Debug.Log($"[UGS] {kv.Key}: {kv.Value}");
    }

    public static string GetLastPushToken()
    {
        return PlayerPrefs.GetString(TOKEN_KEY, string.Empty);
    }
}
