using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;

/// <summary>
/// Tracks notification open counts in Firebase Realtime Database.
/// Data lives at: notification_analytics/{notification_title}/
/// View it live in Firebase Console > Realtime Database.
/// </summary>
public class NotificationAnalyticsManager : MonoBehaviour
{
    public static NotificationAnalyticsManager Instance { get; private set; }

    [Header("Firebase")]
    [Tooltip("Drag your RealtimeAPI component here.")]
    public RealtimeAPI realtimeAPI;

    private const string ROOT = "notification_analytics";

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ── Public API ────────────────────────────────────────────────

    /// <summary>
    /// Call whenever a notification is opened (foreground or cold start).
    /// Increments the opened_count for that notification in Firebase.
    /// </summary>
    public void RecordNotificationOpened(string notificationTitle, bool coldStart = false)
    {
        if (realtimeAPI == null)
        {
            Debug.LogWarning("[NotifAnalytics] RealtimeAPI not assigned.");
            return;
        }

        if (string.IsNullOrEmpty(notificationTitle))
            notificationTitle = "unknown";

        // Sanitize title for Firebase key (remove special characters)
        string key = SanitizeKey(notificationTitle);
        string path = $"{ROOT}/{key}";

        // Read existing count, then increment
        realtimeAPI.Get(path, (json) =>
        {
            int currentCount = 0;

            if (!string.IsNullOrEmpty(json) && json != "null")
            {
                try
                {
                    var data = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                    if (data != null && data.ContainsKey("opened_count"))
                        currentCount = Convert.ToInt32(data["opened_count"]);
                }
                catch { }
            }

            currentCount++;

            // Write back updated stats
            realtimeAPI.Patch(path, new
            {
                notification_title = notificationTitle,
                opened_count       = currentCount,
                last_opened        = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                cold_start_count   = GetColdStartCount(path, json, coldStart)
            });

            Debug.Log($"[NotifAnalytics] {notificationTitle} opened {currentCount} times.");
        });
    }

    // ── Helpers ────────────────────────────────────────────────────

    private int GetColdStartCount(string path, string existingJson, bool coldStart)
    {
        if (!coldStart) 
        {
            // Return existing cold_start_count unchanged
            if (!string.IsNullOrEmpty(existingJson) && existingJson != "null")
            {
                try
                {
                    var data = JsonConvert.DeserializeObject<Dictionary<string, object>>(existingJson);
                    if (data != null && data.ContainsKey("cold_start_count"))
                        return Convert.ToInt32(data["cold_start_count"]);
                }
                catch { }
            }
            return 0;
        }

        // Increment cold start count
        int coldCount = 0;
        if (!string.IsNullOrEmpty(existingJson) && existingJson != "null")
        {
            try
            {
                var data = JsonConvert.DeserializeObject<Dictionary<string, object>>(existingJson);
                if (data != null && data.ContainsKey("cold_start_count"))
                    coldCount = Convert.ToInt32(data["cold_start_count"]);
            }
            catch { }
        }
        return coldCount + 1;
    }

    /// <summary>
    /// Firebase keys cannot contain . # $ [ ] /
    /// Replace spaces with underscores.
    /// </summary>
    private string SanitizeKey(string key)
    {
        return key.Replace(" ", "_")
                  .Replace(".", "")
                  .Replace("#", "")
                  .Replace("$", "")
                  .Replace("[", "")
                  .Replace("]", "")
                  .Replace("/", "");
    }
}
