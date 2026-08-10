using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Optional update popup — has "Later" and "Update" buttons.
/// Wire titleText, messageText, laterButton, updateButton in the Inspector.
/// </summary>
public class OptionalUpdatePopup : MonoBehaviour
{
    [Header("Text Fields")]
    public Text titleText;
    public Text messageText;

    [Header("Buttons")]
    public Button laterButton;
    public Button updateButton;

    private void Awake()
    {
        laterButton?.onClick.AddListener(OnLaterClicked);
        updateButton?.onClick.AddListener(OnUpdateClicked);
    }

    public void Refresh(string title, string message)
    {
        if (titleText   != null) titleText.text   = title;
        if (messageText != null) messageText.text = message;
    }

    private void OnLaterClicked()
    {
        gameObject.SetActive(false);
    }

    private void OnUpdateClicked()
    {
        UpdateManager.OpenPlayStore();
    }
}
