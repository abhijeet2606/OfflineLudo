using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach to the version card inside the Settings panel.
/// Call Refresh() when Settings is opened to show current status.
/// </summary>
public class SettingsUpdateCard : MonoBehaviour
{
    [Header("Text Fields")]
    public Text versionText;       // Shows current version e.g. "1.0.2"
    public Text statusText;        // "Already Latest" OR "New Update Available"

    [Header("Update Button")]
    public Button updateButton;    // Hidden when already on latest
    public Text   updateButtonText;// Optional: "Update" label

    private void OnEnable()
    {
        Refresh();
    }

    public void Refresh()
    {
        // Current app version string
        if (versionText != null)
            versionText.text = Application.version;

        var state = VersionUtility.Evaluate();

        switch (state)
        {
            case VersionUtility.UpdateState.Latest:
                SetStatus("Already Latest", false);
                break;

            case VersionUtility.UpdateState.OptionalUpdate:
                SetStatus("New Update Available", true);
                break;

            case VersionUtility.UpdateState.ForceUpdate:
                SetStatus("Update Required", true);
                break;

            case VersionUtility.UpdateState.Maintenance:
                SetStatus("Under Maintenance", false);
                break;
        }
    }

    private void SetStatus(string message, bool showButton)
    {
        if (statusText  != null) statusText.text = message;
        if (updateButton!= null) updateButton.gameObject.SetActive(showButton);
    }

    // Called by the Update button in Inspector
    public void OnUpdateButtonClicked()
    {
        UpdateManager.OpenPlayStore();
    }
}
