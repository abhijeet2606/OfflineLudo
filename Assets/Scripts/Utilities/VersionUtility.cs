using UnityEngine;

/// <summary>
/// Compares current app build against Remote Config values and returns the correct UpdateState.
/// </summary>
public static class VersionUtility
{
    public enum UpdateState { Latest, OptionalUpdate, ForceUpdate, Maintenance }

    /// <summary>
    /// Returns the current app's build number.
    /// Uses Android BundleVersionCode on device; falls back to PlayerSettings version parsed as int in editor.
    /// </summary>
    public static int GetCurrentBuild()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer")
                .GetStatic<AndroidJavaObject>("currentActivity");
            using var packageInfo = activity
                .Call<AndroidJavaObject>("getPackageManager")
                .Call<AndroidJavaObject>("getPackageInfo", activity.Call<string>("getPackageName"), 0);
            return packageInfo.Get<int>("versionCode");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[VersionUtility] Could not read versionCode: " + e.Message);
            return 1;
        }
#else
        // Editor / iOS fallback: use the last segment of Application.version
        string version = Application.version;
        string[] parts = version.Split('.');
        if (parts.Length > 0 && int.TryParse(parts[parts.Length - 1], out int build))
            return build;
        return 1;
#endif
    }

    /// <summary>
    /// Evaluates the update state based on current build vs Remote Config values.
    /// </summary>
    public static UpdateState Evaluate()
    {
        if (GameConfig.MaintenanceMode)
            return UpdateState.Maintenance;

        int currentBuild = GetCurrentBuild();

        if (currentBuild >= GameConfig.LatestBuild)
            return UpdateState.Latest;

        if (currentBuild < GameConfig.MinimumBuild)
            return UpdateState.ForceUpdate;

        return UpdateState.OptionalUpdate;
    }
}
