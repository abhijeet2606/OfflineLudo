using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections;

public class SpinWheelManager : MonoBehaviour
{
    [Header("UI References")]
    public Button spinButton;
    public GameObject spinButtonRedIcon; // Red icon child of spin button!
    public Button videoSpinButton;
    public GameObject spinWheel;
    public GameObject spinWheelPanel;
    public Text spinCooldownText;
    public GameObject adsStatusPanel;
    public Text adsStatusText;
    public float panelDisplayTime = 3f;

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
        {
            adsStatusPanel.SetActive(false);
        }

        // Auto-open spin wheel panel ONLY if free spin is available at launch!
        if (spinWheelPanel != null)
        {
            if (IsSpinAvailable())
            {
                spinWheelPanel.SetActive(true);
            }
            else
            {
                spinWheelPanel.SetActive(false);
            }
        }
    }

    private void LoadSpinTime()
    {
        string stored = PlayerPrefs.GetString(SPIN_TIME_KEY, "");
        DateTime todayMidnight = DateTime.Now.Date; // Today's 00:00 LOCAL time
        
        if (!string.IsNullOrEmpty(stored))
        {
            nextFreeSpinTime = DateTime.FromBinary(Convert.ToInt64(stored));
            
            // If nextFreeSpinTime is before today's midnight, reset to now (free spin available)
            if (nextFreeSpinTime < todayMidnight)
            {
                nextFreeSpinTime = DateTime.Now;
            }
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

    private void Update()
    {
        if (spinCooldownText != null)
        {
            bool spinAvailable = IsSpinAvailable();
            
            if (!spinAvailable)
            {
                TimeSpan timeLeft = nextFreeSpinTime - DateTime.Now;
                if (timeLeft.TotalSeconds > 0)
                {
                    spinCooldownText.text = $"Next free spin in: {timeLeft.Hours:D2}:{timeLeft.Minutes:D2}:{timeLeft.Seconds:D2}";
                }
                else
                {
                    spinCooldownText.text = "Free Spin Available!";
                }
                
                // Don't hide spinButton if extraSpinUnlocked is true!
                if (spinButton != null && !extraSpinUnlocked)
                    spinButton.gameObject.SetActive(false);
                
                // Hide red icon when no spin available
                if (spinButtonRedIcon != null)
                    spinButtonRedIcon.SetActive(false);
            }
            else
            {
                spinCooldownText.text = "Free Spin Available!";
                if (spinButton != null)
                    spinButton.gameObject.SetActive(true);
                
                // Show red icon when spin is available!
                if (spinButtonRedIcon != null)
                    spinButtonRedIcon.SetActive(true);
            }
        }
    }

    private bool IsSpinAvailable()
    {
        return DateTime.Now >= nextFreeSpinTime || extraSpinUnlocked;
    }

    private void OnSpinButtonClicked(bool skipAvailabilityCheck = false)
    {
        if (spinWheel == null || isSpinning)
            return;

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

        // Analytics: Track spin type
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackDailyReward(skipAvailabilityCheck ? "video_spin" : "spin");

        StartCoroutine(SpinWheelRoutine());

        if (skipAvailabilityCheck)
        {
            // Video ad spin - don't update the free spin cooldown
        }
        else
        {
            // Normal free spin - update cooldown to TOMORROW'S MIDNIGHT LOCAL TIME (00:00)
            nextFreeSpinTime = DateTime.Now.Date.AddDays(1); 
            SaveSpinTime();
        }
    }

    private IEnumerator SpinWheelRoutine()
    {
        if (spinWheelPanel != null)
            spinWheelPanel.SetActive(true);

        float elapsed = 0f;
        isSpinning = true;

        RectTransform wheelRect = spinWheel.GetComponent<RectTransform>();
        int[] segmentAngles = { 0, 45, 90, 135, 180, 225, 270, 315 };
        int chosenIndex = UnityEngine.Random.Range(0, segmentAngles.Length);
        int chosenAngle = segmentAngles[chosenIndex];
        int reward = rewards[chosenIndex];

        float totalRotation = fullSpins * 360f + chosenAngle;
        float startRotation = wheelRect.localEulerAngles.z;
        float endRotation = startRotation + totalRotation;

        while (elapsed < spinDuration)
        {
            float t = elapsed / spinDuration;
            float smoothT = Mathf.SmoothStep(0, 1, t);
            float currentRotation = Mathf.Lerp(startRotation, endRotation, smoothT);
            wheelRect.localEulerAngles = new Vector3(0, 0, currentRotation);
            elapsed += Time.deltaTime;
            yield return null;
        }

        wheelRect.localEulerAngles = new Vector3(0, 0, endRotation);

        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(reward);
        }
        else
        {
            int currentCoins = PlayerPrefs.GetInt("TotalCoins", 0);
            PlayerPrefs.SetInt("TotalCoins", currentCoins + reward);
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

        yield return new WaitForSeconds(1f);
        ShowStatus($"You won: {reward}!");

        // Play coin sound
        // if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
        //     GameManager.gm.coinSoundClip.Play();

        // Analytics: Track reward claimed
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackDailyReward("claimed", reward);

        yield return new WaitForSeconds(2f);
        wheelRect.localEulerAngles = Vector3.zero;
        isSpinning = false;

        if (spinButton != null)
            spinButton.interactable = true;
    }

    private void OnVideoSpinButtonClicked()
    {
        if (videoSpinButton == null || isSpinning)
            return;

        bool adAvailable = GoogleAdsManager.Instance != null;
        if (!adAvailable)
        {
            ShowStatus("Ad not available right now!");
            return;
        }

        videoSpinButton.interactable = false;

        GoogleAdsManager.Instance.ShowRewardedAd1(success =>
        {
            if (success)
            {
                // Directly spin the wheel instead of giving an extra spin!
                OnSpinButtonClicked(skipAvailabilityCheck: true);
            }
            else
            {
                ShowStatus("Ad not completed! No spin unlocked.");
            }

            if (videoSpinButton != null)
                videoSpinButton.interactable = true;
        }, false);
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
}
