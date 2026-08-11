using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The brain of the update system.
/// Reads VersionUtility.Evaluate() and opens the correct UI panel.
/// Attach to a persistent GameObject in the first scene.
/// </summary>
public class UpdateManager : MonoBehaviour
{
    public static UpdateManager Instance { get; private set; }

    public GameObject optionalUpdatePanel;
    public Text optionalTitleText;
    public Text optionalMessageText;

    [Header("Force Update Panel")]
    public GameObject forceUpdatePanel;
    public Text forceTitleText;
    public Text forceMessageText;

    [Header("Maintenance Panel")]
    public GameObject maintenancePanel;
    public Text maintenanceTitleText;
    public Text maintenanceMessageText;

    [Header("Settings UI")]
    [Tooltip("The sub-text component inside the Settings Update button (e.g. 'New Version is Available')")]
    public Text settingsUpdateStatusText;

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
                if (settingsUpdateStatusText != null) settingsUpdateStatusText.text = "New Version is Available";
                ShowOptionalUpdate();
                break;

            case VersionUtility.UpdateState.Latest:
            default:
                if (settingsUpdateStatusText != null) settingsUpdateStatusText.text = "Already Latest";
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
            if (optionalTitleText != null) optionalTitleText.text = GameConfig.UpdateTitle;
            if (optionalMessageText != null) optionalMessageText.text = GameConfig.UpdateMessage;
        }
    }

    private void ShowForceUpdate()
    {
        if (forceUpdatePanel != null)
        {
            forceUpdatePanel.SetActive(true);
            if (forceTitleText != null) forceTitleText.text = GameConfig.ForceTitle;
            if (forceMessageText != null) forceMessageText.text = GameConfig.ForceMessage;
        }
    }

    private void ShowMaintenance()
    {
        if (maintenancePanel != null)
        {
            maintenancePanel.SetActive(true);
            if (maintenanceTitleText != null) maintenanceTitleText.text = GameConfig.MaintenanceTitle;
            if (maintenanceMessageText != null) maintenanceMessageText.text = GameConfig.MaintenanceMessage;
        }
    }

    public void CloseOptionalUpdate()
    {
        if (optionalUpdatePanel != null) optionalUpdatePanel.SetActive(false);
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
