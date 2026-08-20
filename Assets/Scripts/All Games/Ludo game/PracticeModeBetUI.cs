using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace LudoGame
{
    public class PracticeModeBetUI : MonoBehaviour
    {
        // ── Difficulty ──────────────────────────────────────────
        public enum DifficultyMode { Easy, Medium, Hard }

        private const float EasyMultiplier   = 1.8f;
        private const float MediumMultiplier = 2.0f;
        private const float HardMultiplier   = 2.5f;

        // Whether the user watched a 2x rewarded ad before starting
        private bool rewardMultiplierActive = false;

        [HideInInspector]
        public DifficultyMode selectedMode = DifficultyMode.Medium;

        // ── Mode Buttons ────────────────────────────────────────
        [Header("Difficulty Mode Buttons")]
        public Button easyButton;
        public Button mediumButton;
        public Button hardButton;

        // ── Win Texts (one per card) ────────────────────────────
        [Header("Win Amount Texts (per card)")]
        public Text easyWinText;
        public Text mediumWinText;
        public Text hardWinText;

        // ── Tick Marks (selected indicator per card) ────────────
        [Header("Tick Mark GameObjects (selected indicator)")]
        public GameObject easyTickMark;
        public GameObject mediumTickMark;
        public GameObject hardTickMark;

        // ── Entry Fee UI ────────────────────────────────────────
        [Header("UI References")]
        public GameObject betPanel;
        public Text entryFeeText;
        public Button plusButton;
        public Button minusButton;
        public Button playButton;
        public Button rewardedMultiplierPlayButton; // "Get 2x Rewards" button

        [Header("Status Panel")]
        public GameObject adsStatusPanel;
        public Text adsStatusText;
        public float panelDisplayTime = 3f;

        private Coroutine hidePanelCoroutine;

        [Header("Bet Settings")]
        public List<int> availableBets = new List<int> { 500, 1000, 2000, 5000, 10000 };
        private int currentBetIndex = 0;

        private UIManager uiManager;

        // ─────────────────────────────────────────────────────────
        // LIFECYCLE
        // ─────────────────────────────────────────────────────────

        private void Start()
        {
            uiManager = GetComponentInParent<UIManager>();

            // Entry fee buttons
            if (plusButton  != null) plusButton.onClick.AddListener(IncreaseBet);
            if (minusButton != null) minusButton.onClick.AddListener(DecreaseBet);
            if (playButton  != null) playButton.onClick.AddListener(OnPlayPressed);
            if (rewardedMultiplierPlayButton != null)
                rewardedMultiplierPlayButton.onClick.AddListener(OnRewardedMultiplierPressed);

            // Difficulty mode buttons
            if (easyButton   != null) easyButton.onClick.AddListener(SelectEasy);
            if (mediumButton != null) mediumButton.onClick.AddListener(SelectMedium);
            if (hardButton   != null) hardButton.onClick.AddListener(SelectHard);

            // Default: Medium selected
            selectedMode = DifficultyMode.Medium;
            SetTickMark(DifficultyMode.Medium);
            UpdateBetUI();
        }

        // ─────────────────────────────────────────────────────────
        // SHOW / HIDE
        // ─────────────────────────────────────────────────────────

        public void Show()
        {
            if (betPanel != null)
            {
                betPanel.SetActive(true);
                rewardMultiplierActive = false; // reset 2x state each time panel opens
                UpdateBetUI(); // refreshes UI + validates buttons with fresh coin count
            }
        }

        public void Hide()
        {
            if (betPanel != null)
                betPanel.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────
        // DIFFICULTY SELECTION
        // ─────────────────────────────────────────────────────────

        public void SelectEasy()
        {
            selectedMode = DifficultyMode.Easy;
            SetTickMark(DifficultyMode.Easy);
            UpdateBetUI();
        }

        public void SelectMedium()
        {
            selectedMode = DifficultyMode.Medium;
            SetTickMark(DifficultyMode.Medium);
            UpdateBetUI();
        }

        public void SelectHard()
        {
            selectedMode = DifficultyMode.Hard;
            SetTickMark(DifficultyMode.Hard);
            UpdateBetUI();
        }

        // ─────────────────────────────────────────────────────────
        // TICK MARK TOGGLE
        // ─────────────────────────────────────────────────────────

        private void SetTickMark(DifficultyMode mode)
        {
            if (easyTickMark   != null) easyTickMark.SetActive(mode == DifficultyMode.Easy);
            if (mediumTickMark != null) mediumTickMark.SetActive(mode == DifficultyMode.Medium);
            if (hardTickMark   != null) hardTickMark.SetActive(mode == DifficultyMode.Hard);
        }

        // ─────────────────────────────────────────────────────────
        // ENTRY FEE BUTTONS
        // ─────────────────────────────────────────────────────────

        private void IncreaseBet()
        {
            if (currentBetIndex < availableBets.Count - 1)
            {
                currentBetIndex++;
                UpdateBetUI();
            }
        }

        private void DecreaseBet()
        {
            if (currentBetIndex > 0)
            {
                currentBetIndex--;
                UpdateBetUI();
            }
        }

        // ─────────────────────────────────────────────────────────
        // UI UPDATE — refreshes entry fee label + all 3 win cards
        // ─────────────────────────────────────────────────────────

        private void UpdateBetUI()
        {
            int fee = availableBets[currentBetIndex];
            float boost = rewardMultiplierActive ? 2f : 1f;

            // Entry fee display
            if (entryFeeText != null)
                entryFeeText.text = "" + fee.ToString("N0");

            // Win amount per card — apply 2x boost if rewarded ad was watched
            if (easyWinText   != null)
                easyWinText.text   = Mathf.RoundToInt(fee * EasyMultiplier   * boost).ToString("N0");

            if (mediumWinText != null)
                mediumWinText.text = Mathf.RoundToInt(fee * MediumMultiplier * boost).ToString("N0");

            if (hardWinText   != null)
                hardWinText.text   = Mathf.RoundToInt(fee * HardMultiplier   * boost).ToString("N0");

            // Always validate button states after any UI refresh
            ValidateButtonStates();
        }

        // ─────────────────────────────────────────────────────────
        // COIN VALIDATION — enable/disable buttons based on coins
        // ─────────────────────────────────────────────────────────

        private int GetPlayerCoins()
        {
            // Use ProgressDataManager if available (source of truth)
            if (ProgressDataManager.Instance != null)
                return ProgressDataManager.Instance.GetSnapshotCopy().coins;

            // Fallback to PlayerPrefs
            return PlayerPrefs.GetInt("TotalCoins", 0);
        }

        private void ValidateButtonStates()
        {
            int playerCoins   = GetPlayerCoins();
            int currentFee    = availableBets[currentBetIndex];
            bool canAfford    = playerCoins >= currentFee;

            // ── Play & 2x button ──
            // Disabled if player cannot afford the current entry fee
            if (playButton != null)
                playButton.interactable = canAfford;

            bool adsAvailable = GoogleAdsManager.Instance != null &&
                                 GoogleAdsManager.Instance.IsRewardedAdAvailable();
            if (rewardedMultiplierPlayButton != null)
                rewardedMultiplierPlayButton.interactable = canAfford && adsAvailable;

            // ── Plus (+) button ──
            // Disabled if already at max bet OR next bet level exceeds player coins
            bool hasNextBet     = currentBetIndex < availableBets.Count - 1;
            bool canAffordNext  = hasNextBet && playerCoins >= availableBets[currentBetIndex + 1];

            if (plusButton != null)
                plusButton.interactable = canAffordNext;

            // ── Minus (-) button ──
            // Disabled only if already at minimum bet index
            if (minusButton != null)
                minusButton.interactable = currentBetIndex > 0;

            Debug.Log($"[PracticeModeBetUI] Coins: {playerCoins} | Fee: {currentFee} | " +
                      $"CanAfford: {canAfford} | Plus: {canAffordNext} | Minus: {currentBetIndex > 0}");
        }

        // ─────────────────────────────────────────────────────────
        // PLAY BUTTON
        // ─────────────────────────────────────────────────────────

        private void OnPlayPressed()
        {
            int selectedBet = availableBets[currentBetIndex];

            string error;
            var progress = ProgressDataManager.Instance;
            if (progress == null) progress = ProgressDataManager.EnsureInstance();

            if (progress.TrySpendCoins(selectedBet, out error))
            {
                // Pass bet amount, difficulty, and 2x flag to GameManager
                if (GameManager.gm != null)
                {
                    GameManager.gm.currentBetAmount      = selectedBet;
                    GameManager.gm.currentDifficulty     = selectedMode;
                    GameManager.gm.rewardMultiplierActive = rewardMultiplierActive;
                }

                Hide();

                if (uiManager == null) uiManager = GetComponentInParent<UIManager>();
                if (uiManager != null)
                    uiManager.PlayPracticeMode();
                else
                    Debug.LogError("[PracticeModeBetUI] UIManager not found in parents!");
            }
            else
            {
                Debug.LogWarning("Cannot start practice mode: " + error);
                ShowStatus("Not enough coins!");
            }
        }

        // ─────────────────────────────────────────────────────────
        // GET 2x REWARDS BUTTON
        // ─────────────────────────────────────────────────────────

        private void OnRewardedMultiplierPressed()
        {
            if (GoogleAdsManager.Instance == null)
            {
                ShowStatus("Ads not available right now.");
                return;
            }

            GoogleAdsManager.Instance.ShowRewardedAd(success =>
            {
                if (success)
                {
                    rewardMultiplierActive = true;
                    UpdateBetUI(); // refresh all win texts to show 2x values
                    ShowStatus("Congrats! You've doubled your winning amount!");

                    // Start the game after a short delay so the user can read the status
                    StartCoroutine(StartGameAfterDelay(panelDisplayTime));
                }
                else
                {
                    ShowStatus("Ad not completed. Watch the full ad to get 2x rewards!");
                }
            });
        }

        private System.Collections.IEnumerator StartGameAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);

            int selectedBet = availableBets[currentBetIndex];

            string error;
            var progress = ProgressDataManager.Instance;
            if (progress == null) progress = ProgressDataManager.EnsureInstance();

            if (progress.TrySpendCoins(selectedBet, out error))
            {
                if (GameManager.gm != null)
                {
                    GameManager.gm.currentBetAmount      = selectedBet;
                    GameManager.gm.currentDifficulty     = selectedMode;
                    GameManager.gm.rewardMultiplierActive = true;
                }

                Hide();

                if (uiManager == null) uiManager = GetComponentInParent<UIManager>();
                if (uiManager != null)
                    uiManager.PlayPracticeMode();
                else
                    Debug.LogError("[PracticeModeBetUI] UIManager not found in parents!");
            }
            else
            {
                ShowStatus("Not enough coins!");
                rewardMultiplierActive = false;
                UpdateBetUI();
            }
        }

        // ─────────────────────────────────────────────────────────
        // STATUS PANEL
        // ─────────────────────────────────────────────────────────

        private void ShowStatus(string text)
        {
            if (adsStatusPanel != null)
                adsStatusPanel.SetActive(true);

            if (adsStatusText != null)
                adsStatusText.text = text;

            if (hidePanelCoroutine != null)
                StopCoroutine(hidePanelCoroutine);

            hidePanelCoroutine = StartCoroutine(HidePanelAfterDelay());
        }

        private System.Collections.IEnumerator HidePanelAfterDelay()
        {
            yield return new WaitForSeconds(panelDisplayTime);

            if (adsStatusPanel != null)
                adsStatusPanel.SetActive(false);
        }
    }
}

