using UnityEngine;

/// <summary>
/// The brain of the update system.
/// Reads VersionUtility.Evaluate() and opens the correct UI panel.
/// Attach to a persistent GameObject in the first scene.
/// </summary>
public class UpdateManager : MonoBehaviour
{
    public static UpdateManager Instance { get; private set; }

    [Header("Update Panels")]
    public GameObject optionalUpdatePanel;
    public GameObject forceUpdatePanel;
    public GameObject maintenancePanel;

    [Header("Editor Testing")]
    [Tooltip("Enable this to bypass Remote Config and test a specific state in the Editor.")]
    public bool testModeEnabled = false;
    public VersionUtility.UpdateState testState = VersionUtility.UpdateState.ForceUpdate;

    private void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// Call after RemoteConfigManager has populated GameConfig.
    /// </summary>
    public void Initialize()
    {
        HideAll();

        VersionUtility.UpdateState state;

        if (testModeEnabled)
        {
            // Use the state selected in the Inspector — no Remote Config needed
            state = testState;
            Debug.Log($"[UpdateManager] TEST MODE — forcing state: {state}");
        }
        else
        {
            state = VersionUtility.Evaluate();
            Debug.Log($"[UpdateManager] State = {state}");
        }

        switch (state)
        {
            case VersionUtility.UpdateState.Maintenance:
                ShowMaintenance();
                break;

            case VersionUtility.UpdateState.ForceUpdate:
                ShowForceUpdate();
                break;

            case VersionUtility.UpdateState.OptionalUpdate:
                ShowOptionalUpdate();
                break;

            case VersionUtility.UpdateState.Latest:
            default:
                // Nothing to show — continue to menu
                break;
        }
    }

    // ── Panel Helpers ────────────────────────────────

    private void HideAll()
    {
        if (optionalUpdatePanel != null) optionalUpdatePanel.SetActive(false);
        if (forceUpdatePanel    != null) forceUpdatePanel.SetActive(false);
        if (maintenancePanel    != null) maintenancePanel.SetActive(false);
    }

    private void ShowOptionalUpdate()
    {
        if (optionalUpdatePanel != null)
        {
            optionalUpdatePanel.SetActive(true);
            var ui = optionalUpdatePanel.GetComponent<OptionalUpdatePopup>();
            if (ui != null) ui.Refresh(GameConfig.UpdateTitle, GameConfig.UpdateMessage);
        }
    }

    private void ShowForceUpdate()
    {
        if (forceUpdatePanel != null)
        {
            forceUpdatePanel.SetActive(true);
            var ui = forceUpdatePanel.GetComponent<ForceUpdatePopup>();
            if (ui != null) ui.Refresh(GameConfig.ForceTitle, GameConfig.ForceMessage);
        }
    }

    private void ShowMaintenance()
    {
        if (maintenancePanel != null)
        {
            maintenancePanel.SetActive(true);
            var ui = maintenancePanel.GetComponent<MaintenancePopup>();
            if (ui != null) ui.Refresh(GameConfig.MaintenanceTitle, GameConfig.MaintenanceMessage);
        }
    }

    // ── Play Store ────────────────────────────────────

    public static void OpenPlayStore()
    {
#if UNITY_ANDROID
        Application.OpenURL("market://details?id=com.nhs.offlineludo");
#elif UNITY_IOS
        Application.OpenURL("itms-apps://itunes.apple.com/app/idcom.nhs.offlineludo"); // Adjust if iOS ID differs
#else
        Application.OpenURL("https://play.google.com/store/apps/details?id=com.nhs.offlineludo&hl=en_IN");
#endif
    }
}
