using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Core;
using Unity.Services.RemoteConfig;

/// <summary>
/// Fetches and activates Unity Remote Config, then populates GameConfig.
/// Call Initialize() once at startup before UpdateManager.
/// </summary>
public class RemoteConfigManager : MonoBehaviour
{
    public static RemoteConfigManager Instance { get; private set; }

    // Fired when config has been fetched and GameConfig populated
    public static event System.Action OnConfigReady;

    private struct UserAttributes {}
    private struct AppAttributes {}

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public async Task Initialize()
    {
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            RemoteConfigService.Instance.FetchCompleted += OnFetchCompleted;
            await RemoteConfigService.Instance.FetchConfigsAsync(new UserAttributes(), new AppAttributes());
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[RemoteConfigManager] Fetch failed, using defaults. " + e.Message);
            OnConfigReady?.Invoke();
        }
    }

    private void OnFetchCompleted(ConfigResponse response)
    {
        RemoteConfigService.Instance.FetchCompleted -= OnFetchCompleted;

        if (response.requestOrigin == ConfigOrigin.Default)
            Debug.LogWarning("[RemoteConfigManager] Using default values (no network fetch).");

        var config = RemoteConfigService.Instance.appConfig;

        GameConfig.LatestBuild        = config.GetInt   ("latest_build",       GameConfig.LatestBuild);
        GameConfig.MinimumBuild       = config.GetInt   ("minimum_build",      GameConfig.MinimumBuild);
        GameConfig.LatestVersion      = config.GetString("latest_version",     GameConfig.LatestVersion);
        GameConfig.UpdateTitle        = config.GetString("update_title",       GameConfig.UpdateTitle);
        GameConfig.UpdateMessage      = config.GetString("update_message",     GameConfig.UpdateMessage);
        GameConfig.ForceTitle         = config.GetString("force_title",        GameConfig.ForceTitle);
        GameConfig.ForceMessage       = config.GetString("force_message",      GameConfig.ForceMessage);
        GameConfig.MaintenanceMode    = config.GetBool  ("maintenance_mode",   GameConfig.MaintenanceMode);
        GameConfig.MaintenanceTitle   = config.GetString("maintenance_title",  GameConfig.MaintenanceTitle);
        GameConfig.MaintenanceMessage = config.GetString("maintenance_message",GameConfig.MaintenanceMessage);

        Debug.Log($"[RemoteConfigManager] Config ready. LatestBuild={GameConfig.LatestBuild}, MinBuild={GameConfig.MinimumBuild}");
        OnConfigReady?.Invoke();
    }
}
