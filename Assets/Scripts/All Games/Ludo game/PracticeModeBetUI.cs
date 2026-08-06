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
                UpdateBetUI();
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

            // Entry fee display
            if (entryFeeText != null)
                entryFeeText.text = "" + fee.ToString("N0");

            // Win amount per card — each always shows its own multiplier
            if (easyWinText   != null)
                easyWinText.text   = Mathf.RoundToInt(fee * EasyMultiplier).ToString("N0");

            if (mediumWinText != null)
                mediumWinText.text = Mathf.RoundToInt(fee * MediumMultiplier).ToString("N0");

            if (hardWinText   != null)
                hardWinText.text   = Mathf.RoundToInt(fee * HardMultiplier).ToString("N0");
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
                // Pass both bet amount AND selected difficulty to GameManager
                if (GameManager.gm != null)
                {
                    GameManager.gm.currentBetAmount  = selectedBet;
                    GameManager.gm.currentDifficulty = selectedMode;
                }

                Hide();

                if (uiManager == null) uiManager = GetComponentInParent<UIManager>();
                if (uiManager != null)
                {
                    uiManager.PlayPracticeMode();
                }
                else
                {
                    Debug.LogError("[PracticeModeBetUI] UIManager not found in parents!");
                }
            }
            else
            {
                Debug.LogWarning("Cannot start practice mode: " + error);
                ShowStatus("Not enough coins!");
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

