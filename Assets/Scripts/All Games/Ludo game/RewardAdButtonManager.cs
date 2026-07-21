using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class RewardAdButtonManager : MonoBehaviour
{
    public Button rewardAdButton;
    public GameObject adsStatusPanel;
    public Text adsStatusText;
    public int rewardCoins = 100;
    public float panelDisplayTime = 3f;

    private Coroutine hidePanelCoroutine;

    private void Start()
    {
        if (rewardAdButton != null)
        {
            rewardAdButton.onClick.RemoveAllListeners();
            rewardAdButton.onClick.AddListener(OnRewardAdButtonClicked);
        }

        if (adsStatusPanel != null)
        {
            adsStatusPanel.SetActive(false);
        }
    }

    private void OnRewardAdButtonClicked()
    {
        if (GoogleAdsManager.Instance == null)
        {
            ShowStatus("GoogleAdsManager not found!");
            return;
        }

        GoogleAdsManager.Instance.ShowRewardedAd3(OnRewardedComplete, false);
    }

    private void OnRewardedComplete(bool success)
    {
        if (success)
        {
            ShowStatus($"{rewardCoins} coins received");
            GiveCoins(rewardCoins);
        }
        else
        {
            ShowStatus("No Ads available");
        }
    }

    public void ShowStatus(string text)
    {
        if (adsStatusPanel != null)
        {
            adsStatusPanel.SetActive(true);
        }

        if (adsStatusText != null)
        {
            adsStatusText.text = text;
        }

        if (hidePanelCoroutine != null)
        {
            StopCoroutine(hidePanelCoroutine);
        }

        hidePanelCoroutine = StartCoroutine(HidePanelAfterDelay());
    }

    private IEnumerator HidePanelAfterDelay()
    {
        yield return new WaitForSeconds(panelDisplayTime);

        if (adsStatusPanel != null)
        {
            adsStatusPanel.SetActive(false);
        }
    }

    private void GiveCoins(int amount)
    {
        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(amount);
        }
        else
        {
            int currentCoins = PlayerPrefs.GetInt("TotalCoins", 0);
            PlayerPrefs.SetInt("TotalCoins", currentCoins + amount);
            PlayerPrefs.Save();
        }

        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            if (uiManager.useInspectorData)
            {
                int newTotal = PlayerPrefs.GetInt("TotalCoins", 0);
                uiManager.testCoins = newTotal;
            }
            uiManager.UpdateCurrencyUI();
        }
    }
}
