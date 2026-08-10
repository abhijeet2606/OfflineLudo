using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Maintenance full-screen panel. No action buttons — game is blocked.
/// Wire titleText, messageText in the Inspector.
/// </summary>
public class MaintenancePopup : MonoBehaviour
{
    [Header("Text Fields")]
    public Text titleText;
    public Text messageText;

    public void Refresh(string title, string message)
    {
        if (titleText   != null) titleText.text   = title;
        if (messageText != null) messageText.text = message;
    }

    // Block back/escape on Android
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { }
    }
}
