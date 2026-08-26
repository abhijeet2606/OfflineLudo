using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using DG.Tweening;

public class RewardAdButtonManager : MonoBehaviour
{
    [Header("Ad Button")]
    public Button rewardAdButton;
    public int rewardCoins = 100;

    [Header("Status Panel")]
    public GameObject adsStatusPanel;
    public Text adsStatusText;
    public float panelDisplayTime = 3f;

    [Header("Low Coins Bounce Animation")]
    [Tooltip("Bounce animation plays when coins are below this threshold.")]
    public int lowCoinThreshold = 500;
    [Tooltip("Seconds between each bounce burst.")]
    public float intervalSeconds = 120f;
    [Tooltip("How long the bounce animation stays active per interval.")]
    public float activeDurationSeconds = 0.5f;
    [Tooltip("Scale the button grows to during bounce.")]
    public float bounceScale = 1.1f;
    [Tooltip("Duration of one bounce scale tween.")]
    public float bounceDuration = 0.4f;

    private Coroutine hidePanelCoroutine;
    private Coroutine bounceCoroutine;
    private Coroutine coinPollCoroutine;
    private Tween activeTween;

    private void Start()
    {
        if (rewardAdButton != null)
        {
            rewardAdButton.onClick.RemoveAllListeners();
            rewardAdButton.onClick.AddListener(OnRewardAdButtonClicked);
        }

        if (adsStatusPanel != null)
            adsStatusPanel.SetActive(false);

        if (ProgressDataManager.Instance != null)
            ProgressDataManager.Instance.OnSnapshotChanged += OnCoinsChanged;

        CheckAndStartBounce();
        coinPollCoroutine = StartCoroutine(PollCoinsPeriodically());
    }

    private void OnDestroy()
    {
        if (ProgressDataManager.Instance != null)
            ProgressDataManager.Instance.OnSnapshotChanged -= OnCoinsChanged;
    }

    private void OnCoinsChanged(ProgressDataManager.ProgressSnapshot snapshot)
    {
        if (snapshot.coins >= lowCoinThreshold)
            StopBounce();
        else
            StartBounce();
    }

    private void OnEnable()
    {
        CheckAndStartBounce();
        if (coinPollCoroutine == null)
            coinPollCoroutine = StartCoroutine(PollCoinsPeriodically());
    }

    private void OnDisable()
    {
        StopBounce();
        if (coinPollCoroutine != null)
        {
            StopCoroutine(coinPollCoroutine);
            coinPollCoroutine = null;
        }
    }

    private IEnumerator PollCoinsPeriodically()
    {
        var wait = new UnityEngine.WaitForSeconds(3f);
        while (true)
        {
            yield return wait;
            int coins = PlayerPrefs.GetInt("TotalCoins", GetCurrentCoins());
            if (coins >= lowCoinThreshold)
                StopBounce();
            else
                StartBounce();
        }
    }

    private void CheckAndStartBounce()
    {
        if (rewardAdButton == null) return;

        int coins = GetCurrentCoins();
        if (coins < lowCoinThreshold)
        {
            StartBounce();
        }
        else
        {
            StopBounce();
        }
    }

    private void StartBounce()
    {
        if (bounceCoroutine != null) return;
        bounceCoroutine = StartCoroutine(BounceLoop());
    }

    private void StopBounce()
    {
        if (bounceCoroutine != null)
        {
            StopCoroutine(bounceCoroutine);
            bounceCoroutine = null;
        }

        if (activeTween != null && activeTween.IsActive()) activeTween.Kill();
        if (rewardAdButton != null)
            rewardAdButton.transform.localScale = Vector3.one;
    }

    private IEnumerator BounceLoop()
    {
        while (true)
        {
            activeTween = rewardAdButton.transform
                .DOScale(bounceScale, bounceDuration)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutQuad);

            yield return new WaitForSeconds(activeDurationSeconds);

            if (activeTween != null && activeTween.IsActive()) activeTween.Kill();
            rewardAdButton.transform.localScale = Vector3.one;

            float idle = Mathf.Max(0f, intervalSeconds - activeDurationSeconds);
            yield return new WaitForSeconds(idle);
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
            CheckAndStartBounce();
        }
        else
        {
            ShowStatus("No Ads available");
        }
    }

    public void ShowStatus(string text)
    {
        if (adsStatusPanel != null)
            adsStatusPanel.SetActive(true);

        if (adsStatusText != null)
            adsStatusText.text = text;

        if (hidePanelCoroutine != null)
            StopCoroutine(hidePanelCoroutine);

        hidePanelCoroutine = StartCoroutine(HidePanelAfterDelay());
    }

    private IEnumerator HidePanelAfterDelay()
    {
        yield return new WaitForSeconds(panelDisplayTime);

        if (adsStatusPanel != null)
            adsStatusPanel.SetActive(false);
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

        // Play coin sound when coins are received
        if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
            GameManager.gm.coinSoundClip.Play();
    }

    private int GetCurrentCoins()
    {
        if (ProgressDataManager.Instance != null)
            return ProgressDataManager.Instance.GetSnapshotCopy().coins;

        return PlayerPrefs.GetInt("TotalCoins", 0);
    }
}

