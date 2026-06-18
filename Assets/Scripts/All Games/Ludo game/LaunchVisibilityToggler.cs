using UnityEngine;

// Attach this to any GameObject (or a manager object) to
// show/hide a target across app launches in repeated pairs:
// 1,2 = hide; 3,4 = show; 5,6 = hide; 7,8 = show; ...
public class LaunchVisibilityToggler : MonoBehaviour
{
    [Tooltip("Object to show/hide. If null, uses this GameObject.")]
    public GameObject target;

    [Tooltip("Number of consecutive launches to hide.")]
    public int hideConsecutiveCount = 2;

    [Tooltip("Number of consecutive launches to show.")]
    public int showConsecutiveCount = 2;

    [Tooltip("PlayerPrefs key used to store the launch count.")]
    public string prefsKey = "app_launch_count";

    private void Awake()
    {
        // Increment launch count on every app start
        int count = PlayerPrefs.GetInt(prefsKey, 0) + 1;
        PlayerPrefs.SetInt(prefsKey, count);
        PlayerPrefs.Save();

        // Decide which object to toggle
        var t = target != null ? target : gameObject;

        // Compute cycle and position within cycle
        int hideCount = Mathf.Max(1, hideConsecutiveCount);
        int showCount = Mathf.Max(1, showConsecutiveCount);
        int cycle = hideCount + showCount; // e.g., 2 + 2 = 4
        int mod = (count - 1) % cycle;     // 0-based within cycle

        // First 'hideCount' launches in the cycle are hidden, next 'showCount' are shown
        bool shouldShow = mod >= hideCount;

        if (t != null)
            t.SetActive(shouldShow);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[LaunchVisibilityToggler] Launch #{count} → {(shouldShow ? "SHOW" : "HIDE")} (cycle {cycle}, mod {mod})");
#endif
    }

    // Helper to read current launch count
    public static int GetLaunchCount(string key = "app_launch_count")
    {
        return PlayerPrefs.GetInt(key, 0);
    }

    // Helper to reset for testing
    public static void ResetLaunchCount(string key = "app_launch_count")
    {
        PlayerPrefs.DeleteKey(key);
    }
}

