using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Force update full-screen panel. No close or back button.
/// Wire titleText, messageText, updateButton in the Inspector.
/// </summary>
public class ForceUpdatePopup : MonoBehaviour
{
    [Header("Text Fields")]
    public Text titleText;
    public Text messageText;

    [Header("Buttons")]
    public Button updateButton;

    private void Awake()
    {
        updateButton?.onClick.AddListener(UpdateManager.OpenPlayStore);
    }

    public void Refresh(string title, string message)
    {
        if (titleText   != null) titleText.text   = title;
        if (messageText != null) messageText.text = message;
    }

    // Back button / escape key blocked — override application quit
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            // Do nothing — user MUST update
        }
    }
}
