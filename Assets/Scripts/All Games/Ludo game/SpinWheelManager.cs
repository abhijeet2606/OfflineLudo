using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;

public class SpinWheelManager : MonoBehaviour
{
    [Header("UI References")]
    public Button spinButton;
    public GameObject spinButtonRedIcon; // Red icon child of spin button
    public Button videoSpinButton;
    public GameObject spinWheel;
    public GameObject spinWheelPanel;
    public Text spinCooldownText;
    public GameObject adsStatusPanel;
    public Text adsStatusText;
    public float panelDisplayTime = 3f;

    [Header("Congrats Popup")]
    public GameObject congratsPopup;      // Root of the Congrats Popup
    public Text congratsRewardText;       // StatusText showing e.g. "+500"
    public Button claimButton;            // Takes reward as-is
    public Button doubleClaimButton;      // Watch ad to get 2x reward

    [Header("Rewards")]
    public int[] rewards = { 10, 20, 50, 100, 150, 200, 250, 300 };

    [Header("Audio")]
    public AudioSource rotatingWheelAudio;

    [Header("Settings")]
    public float spinDuration = 3f;
    public int fullSpins = 5;

    private bool isSpinning = false;
    private Coroutine hidePanelCoroutine;
    private DateTime nextFreeSpinTime;
    private const string SPIN_TIME_KEY = "NextFreeSpinTime";
    private bool extraSpinUnlocked = false;

    /// <summary>Reward held until the player presses Claim or Double.</summary>
    private int pendingReward = 0;

    // ── Lifecycle ─────────────────────────────────────────────────────────

    private void Start()
    {
        LoadSpinTime();

        if (spinButton != null)
        {
            spinButton.onClick.RemoveAllListeners();
            spinButton.onClick.AddListener(() => OnSpinButtonClicked());
        }

        if (videoSpinButton != null)
        {
            videoSpinButton.onClick.RemoveAllListeners();
            videoSpinButton.onClick.AddListener(OnVideoSpinButtonClicked);
        }

        if (adsStatusPanel != null)
            adsStatusPanel.SetActive(false);

        // Wire Congrats popup buttons
        if (claimButton != null)
        {
            claimButton.onClick.RemoveAllListeners();
            claimButton.onClick.AddListener(OnClaimButtonClicked);
        }

        if (doubleClaimButton != null)
        {
            doubleClaimButton.onClick.RemoveAllListeners();
            doubleClaimButton.onClick.AddListener(OnDoubleClaimButtonClicked);
        }

        if (congratsPopup != null)
            congratsPopup.SetActive(false);

        // Auto-open spin wheel panel only if a free spin is available
        if (spinWheelPanel != null)
            spinWheelPanel.SetActive(IsSpinAvailable());
    }

    private void Update()
    {
        if (spinCooldownText == null) return;

        bool spinAvailable = IsSpinAvailable();

        if (!spinAvailable)
        {
            TimeSpan timeLeft = nextFreeSpinTime - DateTime.Now;
            spinCooldownText.text = timeLeft.TotalSeconds > 0
                ? $"Next free spin in: {timeLeft.Hours:D2}:{timeLeft.Minutes:D2}:{timeLeft.Seconds:D2}"
                : "Free Spin Available!";

            if (spinButton != null && !extraSpinUnlocked)
                spinButton.gameObject.SetActive(false);

            if (spinButtonRedIcon != null)
                spinButtonRedIcon.SetActive(false);
        }
        else
        {
            spinCooldownText.text = "Free Spin Available!";

            if (spinButton != null)
                spinButton.gameObject.SetActive(true);

            if (spinButtonRedIcon != null)
                spinButtonRedIcon.SetActive(true);
        }
    }

    // ── Spin logic ────────────────────────────────────────────────────────

    private bool IsSpinAvailable() => DateTime.Now >= nextFreeSpinTime || extraSpinUnlocked;

    private void OnSpinButtonClicked(bool skipAvailabilityCheck = false)
    {
        if (spinWheel == null || isSpinning) return;

        if (!skipAvailabilityCheck && !IsSpinAvailable())
        {
            ShowStatus("Free spin not available yet. Watch ad or wait.");
            return;
        }

        isSpinning = true;

        if (rotatingWheelAudio != null)
            rotatingWheelAudio.Play();

        if (spinButton != null)
        {
            spinButton.interactable = false;
            spinButton.gameObject.SetActive(false);
        }

        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackDailyReward(skipAvailabilityCheck ? "video_spin" : "spin");

        StartCoroutine(SpinWheelRoutine());

        if (!skipAvailabilityCheck)
        {
            nextFreeSpinTime = DateTime.Now.Date.AddDays(1); // next midnight
            SaveSpinTime();
        }
    }

    private IEnumerator SpinWheelRoutine()
    {
        if (spinWheelPanel != null)
            spinWheelPanel.SetActive(true);

        float elapsed = 0f;

        RectTransform wheelRect = spinWheel.GetComponent<RectTransform>();
        int[] segmentAngles = { 0, 45, 90, 135, 180, 225, 270, 315 };
        int chosenIndex = UnityEngine.Random.Range(0, segmentAngles.Length);
        int chosenAngle = segmentAngles[chosenIndex];
        int reward = rewards[chosenIndex];

        float totalRotation = fullSpins * 360f + chosenAngle;
        float startRotation = wheelRect.localEulerAngles.z;
        float endRotation   = startRotation + totalRotation;

        while (elapsed < spinDuration)
        {
            float smoothT = Mathf.SmoothStep(0, 1, elapsed / spinDuration);
            wheelRect.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(startRotation, endRotation, smoothT));
            elapsed += Time.deltaTime;
            yield return null;
        }

        wheelRect.localEulerAngles = new Vector3(0, 0, endRotation);

        yield return new WaitForSeconds(0.5f);

        // Hold reward until player decides
        pendingReward = reward;
        ShowCongratsPopup(reward);

        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackDailyReward("earned", reward);

        yield return new WaitForSeconds(0.3f);
        wheelRect.localEulerAngles = Vector3.zero;
        isSpinning = false;

        if (spinButton != null)
            spinButton.interactable = true;
    }

    // ── Congrats Popup ────────────────────────────────────────────────────

    private void ShowCongratsPopup(int reward)
    {
        if (congratsPopup == null) return;

        if (congratsRewardText != null)
            congratsRewardText.text = $"+{reward}";

        if (claimButton != null)       claimButton.interactable       = true;
        if (doubleClaimButton != null) doubleClaimButton.interactable = true;

        congratsPopup.SetActive(true);
    }

    private void HideCongratsPopup()
    {
        if (congratsPopup != null)
            congratsPopup.SetActive(false);
    }

    /// <summary>Claim button — award the base reward as-is.</summary>
    private void OnClaimButtonClicked()
    {
        if (pendingReward <= 0) return;

        int rewardToGive = pendingReward;
        pendingReward = 0;
        HideCongratsPopup();
        AwardCoins(rewardToGive);
        ShowStatus($"Congrats! You got +{rewardToGive} coins");

        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackDailyReward("claimed", rewardToGive);
    }

    /// <summary>Double button — show rewarded ad; on success give 2x reward.</summary>
    private void OnDoubleClaimButtonClicked()
    {
        if (pendingReward <= 0) return;

        if (GoogleAdsManager.Instance == null)
        {
            ShowStatus("No ads available right now, try again later.");
            return;
        }

        // Disable buttons while ad is playing
        if (claimButton != null)       claimButton.interactable       = false;
        if (doubleClaimButton != null) doubleClaimButton.interactable = false;

        int snapshot = pendingReward; // capture value before async callback

        GoogleAdsManager.Instance.ShowRewardedAd1(success =>
        {
            if (success)
            {
                int doubledReward = snapshot * 2;
                pendingReward = 0;
                HideCongratsPopup();
                AwardCoins(doubledReward);
                ShowStatus($"Congrats! You got +{doubledReward} coins");

                if (GameAnalyticsManager.Instance != null)
                    GameAnalyticsManager.Instance.TrackDailyReward("claimed_doubled", doubledReward);
            }
            else
            {
                // Ad not completed — let player still claim or retry double
                ShowStatus("Ad not completed. You can still claim your reward!");
                if (claimButton != null)       claimButton.interactable       = true;
                if (doubleClaimButton != null) doubleClaimButton.interactable = true;
            }
        }, false);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private void AwardCoins(int amount)
    {
        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(amount);
        }
        else
        {
            int current = PlayerPrefs.GetInt("TotalCoins", 0);
            PlayerPrefs.SetInt("TotalCoins", current + amount);
            PlayerPrefs.Save();
        }

        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            if (uiManager.useInspectorData)
                uiManager.testCoins = PlayerPrefs.GetInt("TotalCoins", 0);
            uiManager.UpdateCurrencyUI();
        }

        if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
            GameManager.gm.coinSoundClip.Play();
    }

    // ── Video ad spin ─────────────────────────────────────────────────────

    private void OnVideoSpinButtonClicked()
    {
        if (videoSpinButton == null || isSpinning) return;

        if (GoogleAdsManager.Instance == null)
        {
            ShowStatus("Ad not available right now!");
            return;
        }

        videoSpinButton.interactable = false;

        GoogleAdsManager.Instance.ShowRewardedAd1(success =>
        {
            if (success)
                OnSpinButtonClicked(skipAvailabilityCheck: true);
            else
                ShowStatus("Ad not completed! No spin unlocked.");

            if (videoSpinButton != null)
                videoSpinButton.interactable = true;
        }, false);
    }

    // ── Status panel ──────────────────────────────────────────────────────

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

    // ── Persistence ───────────────────────────────────────────────────────

    private void LoadSpinTime()
    {
        string stored = PlayerPrefs.GetString(SPIN_TIME_KEY, "");
        DateTime todayMidnight = DateTime.Now.Date;

        if (!string.IsNullOrEmpty(stored))
        {
            nextFreeSpinTime = DateTime.FromBinary(Convert.ToInt64(stored));
            if (nextFreeSpinTime < todayMidnight)
                nextFreeSpinTime = DateTime.Now;
        }
        else
        {
            nextFreeSpinTime = DateTime.Now;
        }
    }

    private void SaveSpinTime()
    {
        PlayerPrefs.SetString(SPIN_TIME_KEY, nextFreeSpinTime.ToBinary().ToString());
        PlayerPrefs.Save();
    }
}
