using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace LudoGame
{
    public class PracticeModeBetUI : MonoBehaviour
    {
        [Header("UI References")]
        public GameObject betPanel;
        public Text entryFeeText;
        public Text winAmountText;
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

        private void Start()
        {
            uiManager = GetComponentInParent<UIManager>();
            
            if (plusButton != null) plusButton.onClick.AddListener(IncreaseBet);
            if (minusButton != null) minusButton.onClick.AddListener(DecreaseBet);
            if (playButton != null) playButton.onClick.AddListener(OnPlayPressed);

            UpdateBetUI();
        }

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
            {
                betPanel.SetActive(false);
            }
        }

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

        private void UpdateBetUI()
        {
            int entryFee = availableBets[currentBetIndex];
            int winAmount = entryFee * 2;

            if (entryFeeText != null) entryFeeText.text = "Entry: " + entryFee.ToString("N0");
            if (winAmountText != null) winAmountText.text = winAmount.ToString("N0");
        }

        private void ShowStatus(string text)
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

        private System.Collections.IEnumerator HidePanelAfterDelay()
        {
            yield return new WaitForSeconds(panelDisplayTime);

            if (adsStatusPanel != null)
            {
                adsStatusPanel.SetActive(false);
            }
        }

        private void OnPlayPressed()
        {
            int selectedBet = availableBets[currentBetIndex];
            
            string error;
            var progress = ProgressDataManager.Instance;
            if (progress == null) progress = ProgressDataManager.EnsureInstance();

            if (progress.TrySpendCoins(selectedBet, out error))
            {
                // Set the bet in GameManager
                if (GameManager.gm != null)
                {
                    GameManager.gm.currentBetAmount = selectedBet;
                }
                
                // Hide this panel and start practice mode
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
    }
}
