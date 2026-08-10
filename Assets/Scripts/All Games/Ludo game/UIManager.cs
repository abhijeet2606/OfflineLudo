using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LudoGame
{
    public class UIManager : MonoBehaviour
    {
        public GameObject mainPanel;
        public GameObject homeScreenPanel;
        public GameObject playNowPanel;
        public GameObject selectionPanel;
        public GameObject gamePanel;
        public GameObject redPieces;
        public GameObject yellowPieces;
        public GameObject greenPieces; 
        public GameObject bluePieces;  
        
        // Ranking system UI elements
        public Sprite[] winnerSprites; // References to winner1, winner2, winner3, winner4 sprites
        public GameObject[] playerRankSprites; // References to player sprites that will be activated when they complete
        
        // Game Over panel
        public GameObject gameOverPanel;
        public GameObject winPanel;
        public GameObject losePanel;
        public GameObject multiplayerPanel;
        public Text multiplayerResultText;
        public PracticeModeBetUI practiceBetUI;
        
        [Header("Win Reward UI")]
        public Text winAmountText; // Text on win panel showing "You won X!"
        public Text difficultyText; // Text on game board showing current difficulty (Easy/Medium/Hard)

        public Button doubleRewardButton; // The 2x button
        public GameObject doubleRewardPanel; // Parent of the 2x button (to show/hide)
        public GameObject doubleRewardStatusPanel; // Status panel shown after 2x attempt
        public Text doubleRewardStatusText; // Text in the status panel
        
        // Game control buttons
        public Button backButton;
        public Button replayButton;
        public Button menuButton;
        
        [Header("Currency UI")]
        public Text coinText;
        public Text trophyText;
        public Text nameText;
        public GameObject missionNotificationIcon;
        
        [Header("Test Data Source of Truth")]
        [Tooltip("When checked, use the Sync button (Context Menu) to overwrite game data with values below. Values will NOT be pushed automatically on Start.")]
        public bool useInspectorData = false;
        public int testCoins = 1000;
        public int testTrophies = 0;
        public string testPlayerName = "You";

        [Header("Local Game Entry Fees")]
        public int entryFee2Players = 20;
        public int entryFee3Players = 30;
        public int entryFee4Players = 40;

        [Header("Shop")]
        public ShopManager shopManager;
        public Button shopButton;

        [Header("Status Panel")]
        public GameObject adsStatusPanel;
        public Text adsStatusText;
        public float panelDisplayTime = 3f;

        private Coroutine hidePanelCoroutine;
        private Coroutine subscriptionCoroutine;

        private void OnEnable()
        {
            if (subscriptionCoroutine != null) StopCoroutine(subscriptionCoroutine);
            subscriptionCoroutine = StartCoroutine(SubscribeToProgressData());
        }

        private IEnumerator SubscribeToProgressData()
        {
            while (ProgressDataManager.Instance == null)
            {
                yield return null;
            }
            
            // Unsubscribe first to avoid double subscription
            ProgressDataManager.Instance.OnSnapshotChanged -= HandleSnapshotChanged;
            ProgressDataManager.Instance.OnSnapshotChanged += HandleSnapshotChanged;

            if (MissionProgressManager.Instance != null)
            {
                MissionProgressManager.Instance.OnAnyProgressChanged -= UpdateMissionNotification;
                MissionProgressManager.Instance.OnAnyProgressChanged += UpdateMissionNotification;
            }

            MissionUIManager.OnMissionsCacheUpdated -= UpdateMissionNotification;
            MissionUIManager.OnMissionsCacheUpdated += UpdateMissionNotification;
            
            // Initialize inspector test fields from the actual saved data at launch.
            // This prevents the Inspector's default values (like 1000) from overwriting 
            // the real saved progress during the initial sync.
            var snapshot = ProgressDataManager.Instance.GetSnapshotCopy();
            testCoins = snapshot.coins;
            testTrophies = PlayerPrefs.GetInt("Trophies", 0);
            testPlayerName = PlayerPrefs.GetString("PlayerName", "You");

            // Initial UI update after subscription
            UpdateCurrencyUI();
        }

        private void OnDisable()
        {
            if (subscriptionCoroutine != null)
            {
                StopCoroutine(subscriptionCoroutine);
                subscriptionCoroutine = null;
            }

            if (ProgressDataManager.Instance != null)
            {
                ProgressDataManager.Instance.OnSnapshotChanged -= HandleSnapshotChanged;
            }

            if (MissionProgressManager.Instance != null)
            {
                MissionProgressManager.Instance.OnAnyProgressChanged -= UpdateMissionNotification;
            }

            MissionUIManager.OnMissionsCacheUpdated -= UpdateMissionNotification;
        }

        private void Start()
        {
            // First, try to show whatever is in PlayerPrefs immediately before ProgressDataManager is even ready
            if (PlayerPrefs.HasKey("TotalCoins"))
            {
                if (coinText != null) coinText.text = PlayerPrefs.GetInt("TotalCoins").ToString();
            }
            else
            {
                if (coinText != null) coinText.text = "1000";
            }
            
            if (trophyText != null) trophyText.text = PlayerPrefs.GetInt("Trophies", 0).ToString();
            if (nameText != null) nameText.text = PlayerPrefs.GetString("PlayerName", "You");

            // Then start the subscription which will update the UI with the latest "official" data
            UpdateCurrencyUI();
            SetupShopButton();
            UpdateMissionNotification();

            // Analytics: Track home screen as initial screen
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackScreenOpen("home");
        }
    
    private void SetupShopButton()
    {
        if (shopButton != null)
        {
            shopButton.onClick.RemoveAllListeners();
            shopButton.onClick.AddListener(OpenShop);
        }
    }

    public void OpenShop()
    {
        Debug.Log("[HomeUI] Opening shop...");
        // Analytics: Track shop screen open
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackScreenOpen("shop");
        if (shopManager != null)
        {
            shopManager.OpenShop();
        }
        else
        {
            Debug.LogWarning("[HomeUI] ShopManager reference not assigned!");
        }
    }

    public void CloseShop()
    {
        Debug.Log("[HomeUI] Closing shop...");
        if (shopManager != null)
        {
            shopManager.CloseShop();
        }
    }

        private void UpdateMissionNotification()
        {
            if (missionNotificationIcon != null && MissionProgressManager.Instance != null)
            {
                missionNotificationIcon.SetActive(MissionProgressManager.Instance.HasUnclaimedMissions());
            }
        }

        private void OnValidate()
        {
            // Allow real-time updates from inspector to game data while playing
            if (Application.isPlaying && useInspectorData)
            {
                SyncInspectorToGlobal();
            }
        }

        /// <summary>
        /// Manually push Inspector values to the global data managers.
        /// </summary>
        [ContextMenu("Sync Inspector to Global")]
        public void SyncInspectorToGlobal()
        {
            // Sync Player Name and Trophies to PlayerPrefs
            PlayerPrefs.SetString("PlayerName", testPlayerName);
            PlayerPrefs.SetInt("Trophies", testTrophies);
            
            // Sync Coins to both PlayerPrefs and ProgressDataManager
            PlayerPrefs.SetInt("TotalCoins", testCoins);
            
            if (ProgressDataManager.Instance != null)
            {
                ProgressDataManager.Instance.UpdateCoins(testCoins);
            }

            // Save immediately
            PlayerPrefs.Save();

            // Update UI to reflect changes
            UpdateCurrencyUI();
            
            // Notify Leaderboard if it's open
            var lb = FindObjectOfType<LeaderboardManager>();
            if (lb != null) lb.RefreshLeaderboard();

            Debug.Log($"[UIManager] Forced Sync: {testCoins} Coins, {testTrophies} Trophies");
        }

        private void HandleSnapshotChanged(ProgressDataManager.ProgressSnapshot snapshot)
        {
            if (useInspectorData)
            {
                // Keep the inspector fields in sync with the actual data
                // This ensures mission rewards update the inspector field
                testCoins = snapshot.coins;
                testTrophies = PlayerPrefs.GetInt("Trophies", 0);
                testPlayerName = PlayerPrefs.GetString("PlayerName", "You");
            }
            UpdateCurrencyUI();
        }

        public void UpdateCurrencyUI()
        {
            // If we are using inspector data, prioritize the test fields as the source of truth for the UI
            if (useInspectorData)
            {
                if (coinText != null) coinText.text = testCoins.ToString();
                if (trophyText != null) trophyText.text = testTrophies.ToString();
                if (nameText != null) nameText.text = testPlayerName;
                return;
            }

            int coinsToDisplay = PlayerPrefs.GetInt("TotalCoins", 1000);

            if (ProgressDataManager.Instance != null)
            {
                var snapshot = ProgressDataManager.Instance.GetSnapshotCopy();
                coinsToDisplay = snapshot.coins;
                if (coinText != null)
                {
                    coinText.text = coinsToDisplay.ToString();
                }
            }
            else
            {
                if (coinText != null)
                {
                    coinText.text = coinsToDisplay.ToString();
                }
            }

            if (trophyText != null)
            {
                // Ensure default 0 trophies if no data exists
                if (!PlayerPrefs.HasKey("Trophies"))
                {
                    PlayerPrefs.SetInt("Trophies", 0);
                }
                int trophies = PlayerPrefs.GetInt("Trophies", 0);
                trophyText.text = trophies.ToString();
                // Debug.Log($"[UIManager] UI Update: {trophies} Trophies");
            }

            if (nameText != null)
            {
                // Ensure default "You" if no data exists
                if (!PlayerPrefs.HasKey("PlayerName"))
                {
                    PlayerPrefs.SetString("PlayerName", "You");
                }
                string name = PlayerPrefs.GetString("PlayerName", "You");
                nameText.text = name;
            }
            
            PlayerPrefs.Save();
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
        
        /// <summary>
        /// Starts a new game with a specified number of players.
        /// </summary>
        /// <param name="playerCount">The total number of players in the game (2, 3, or 4).</param>
        public void StartGame(int playerCount)
        {
            // Get entry fee based on player count
            int entryFee = 0;
            switch (playerCount)
            {
                case 2: entryFee = entryFee2Players; break;
                case 3: entryFee = entryFee3Players; break;
                case 4: entryFee = entryFee4Players; break;
            }

            // Try to deduct entry fee
            string error;
            var progress = ProgressDataManager.Instance;
            if (progress == null) progress = ProgressDataManager.EnsureInstance();

            if (!progress.TrySpendCoins(entryFee, out error))
            {
                Debug.LogWarning($"Cannot start game: {error}");
                ShowStatus("Not enough coins!");
                return;
            }

            // Set the bet amount in GameManager (for reference)
            if (GameManager.gm != null)
            {
                GameManager.gm.currentBetAmount = entryFee;
            }

            // First, set the total number of players in the GameManager
            GameManager.gm.totalPlayerCanPlay = playerCount;

            // Reset practice mode when starting a regular game
            ResetPracticeMode();

            // Analytics: Track play mode selection (play with friends)
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackPlayModeSelect("play_with_friends", playerCount);

            // Find RollingDice to reset game state
            RollingDice rollingDice = FindObjectOfType<RollingDice>();
            if (rollingDice != null)
            {
                // Reset all game pieces and state before starting a new game
                rollingDice.ResetAllGamePieces();
                rollingDice.ResetGameState();
            }

            // Transition from the main menu to the game board
            if (homeScreenPanel != null) homeScreenPanel.SetActive(false);
            if (playNowPanel != null) playNowPanel.SetActive(false);
            if (selectionPanel != null) selectionPanel.SetActive(false);
            if (mainPanel != null) mainPanel.SetActive(false);
            if (gamePanel != null) gamePanel.SetActive(true);

            // Configure the board based on the number of players
            ConfigureBoardForPlayers(playerCount);
            
            // Initialize the ranking system
            InitializeRankingSystem();
            
            // Setup game control buttons
            SetupGameButtons();
            
            // Initialize dice to blue player
            GameManager.gm.InitializeDiceToBluePlayer();

            // Analytics: Track game start & screen transition
            if (GameAnalyticsManager.Instance != null)
            {
                GameAnalyticsManager.Instance.TrackGameStart(playerCount, "local_multiplayer", entryFee);
                GameAnalyticsManager.Instance.TrackScreenOpen("gameplay");
            }
        }
        
        /// <summary>
        /// Sets up the back and replay buttons
        /// </summary>
        private void SetupGameButtons()
        {
            if (backButton != null && replayButton != null)
            {
                // Find the RollingDice component to connect the buttons
                RollingDice rollingDice = FindObjectOfType<RollingDice>();
                if (rollingDice != null)
                {
                    // Set button references in RollingDice
                    rollingDice.backButton = backButton;
                    rollingDice.menuButton = menuButton;
                    rollingDice.replayButton = replayButton;
                    
                    // Add listeners to the buttons
                    backButton.onClick.RemoveAllListeners();
                    menuButton.onClick.RemoveAllListeners();
                    replayButton.onClick.RemoveAllListeners();
                    
                    backButton.onClick.AddListener(rollingDice.OnBackButtonPressed);
                    menuButton.onClick.AddListener(rollingDice.OnBackButtonPressed);
                    replayButton.onClick.AddListener(rollingDice.OnReplayButtonPressed);
                }
            }
        }
        
        /// <summary>
        /// Initializes the ranking system by setting up references in the GameManager.
        /// </summary>
        private void InitializeRankingSystem()
        {
            // Reset the current rank to 1
            GameManager.gm.currentRank = 1;
            
            // Reset player ranks
            for (int i = 0; i < GameManager.gm.playerRanks.Length; i++)
            {
                GameManager.gm.playerRanks[i] = 0;
            }
            
            // Set up references to rank sprites and player positions
            GameManager.gm.winnerSprites = winnerSprites;
            GameManager.gm.playerRankPositions = playerRankSprites;
            
            // Set up reference to game over panel
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
                GameManager.gm.SetGameOverPanel(gameOverPanel);
                if (winPanel != null) winPanel.SetActive(false);
                if (losePanel != null) losePanel.SetActive(false);
                GameManager.gm.SetWinLosePanels(winPanel, losePanel);
                
                if (multiplayerPanel != null) multiplayerPanel.SetActive(false);
                GameManager.gm.SetMultiplayerPanel(multiplayerPanel, multiplayerResultText);
                
                // Set up win reward UI (win amount text + 2x button + status panel)
                GameManager.gm.SetWinRewardUI(winAmountText, doubleRewardButton, doubleRewardPanel, doubleRewardStatusPanel, doubleRewardStatusText);
            }
            
            // Make sure all player rank sprites are initially inactive
            foreach (GameObject sprite in playerRankSprites)
            {
                if (sprite != null)
                {
                    sprite.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Configures the game board by hiding player pieces not participating.
        /// </summary>
        /// <param name="playerCount">The number of players to enable.</param>
        public void ConfigureBoardForPlayers(int playerCount)
        {
            // First, reset all player pieces to their active state
            ResetAllPlayerPieces();
            
            // By default, assume a 4-player game and deactivate some based on the playerCount
            switch (playerCount)
            {
                case 2:
                    // For 2-player game, ensure Blue and Green are active, hide Red and Yellow
                    redPieces.SetActive(false);
                    yellowPieces.SetActive(false);
                    hidePlayer(GameManager.gm.redPlayerPieces);
                    hidePlayer(GameManager.gm.yellowPlayerPieces);
                    break;
                case 3:
                    // Hide only Yellow pieces for a 3-player game
                    yellowPieces.SetActive(false);
                    hidePlayer(GameManager.gm.yellowPlayerPieces);
                    break;
                case 4:
                    // All players are active by default.
                    break;
            }

            // Refresh GET 6 button visibility to match active pieces (regular game only).
            if (!GameManager.gm.practiceMode)
                GetSixButtonController.RefreshAll();
        }
        
        /// <summary>
        /// Resets all player pieces to their active state
        /// </summary>
        private void ResetAllPlayerPieces()
        {
            // Activate all player piece containers
            bluePieces.SetActive(true);
            greenPieces.SetActive(true);
            redPieces.SetActive(true);
            yellowPieces.SetActive(true);
            
            // Activate all individual player pieces
            ActivatePlayer(GameManager.gm.bluePlayerPieces);
            ActivatePlayer(GameManager.gm.greenPlayerPieces);
            ActivatePlayer(GameManager.gm.redPlayerPieces);
            ActivatePlayer(GameManager.gm.yellowPlayerPieces);
        }
        
        /// <summary>
        /// Hides all player pieces of a specific color.
        /// </summary>
        /// <param name="playerPieces">An array of PlayerPieces to hide.</param>
        private void hidePlayer(PlayerPieces[] playerPieces)
        {
            if (playerPieces == null) return;

            for (int i = 0; i < playerPieces.Length; i++)
            {
                if (playerPieces[i] != null)
                {
                    playerPieces[i].gameObject.SetActive(false);
                }
            }
        }
        
        /// <summary>
        /// Activates all player pieces of a specific color.
        /// </summary>
        /// <param name="playerPieces">An array of PlayerPieces to activate.</param>
        private void ActivatePlayer(PlayerPieces[] playerPieces)
        {
            if (playerPieces == null) return;

            for (int i = 0; i < playerPieces.Length; i++)
            {
                if (playerPieces[i] != null)
                {
                    playerPieces[i].gameObject.SetActive(true);
                }
            }
        }

        public void OpenPracticeModeBetSelection()
        {
            // Analytics: Track play mode selection (play with coins)
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackPlayModeSelect("play_with_coins");

            if (practiceBetUI != null)
            {
                practiceBetUI.Show();
            }
            else
            {
                // Fallback if UI not assigned
                PlayPracticeMode();
            }
        }

        public void PlayPracticeMode()
        {
            GameManager.gm.totalPlayerCanPlay = 2;
            mainPanel.SetActive(false);
            gamePanel.SetActive(true);
            ConfigureBoardForPlayers(2);
            GameManager.gm.practiceMode = true;

            // Refresh visibility - bots (index 1,2,3) won't show the button in practice mode
            GetSixButtonController.RefreshAll();

            // Show selected difficulty on the game board
            if (difficultyText != null)
            {
                string modeLabel = GameManager.gm.currentDifficulty switch
                {
                    PracticeModeBetUI.DifficultyMode.Easy => "Easy",
                    PracticeModeBetUI.DifficultyMode.Hard => "Hard",
                    _                                     => "Medium"
                };
                difficultyText.text = modeLabel;
                difficultyText.gameObject.SetActive(true);
            }
            
            // Initialize the ranking system for practice mode
            InitializeRankingSystem();
            
            // Setup game control buttons
            SetupGameButtons();
            
            // Initialize dice to blue player
            GameManager.gm.InitializeDiceToBluePlayer();

            // Analytics: Track practice mode game start & screen transition
            if (GameAnalyticsManager.Instance != null)
            {
                GameAnalyticsManager.Instance.TrackGameStart(2, "practice", GameManager.gm.currentBetAmount);
                GameAnalyticsManager.Instance.TrackScreenOpen("gameplay");
            }
        }
        
        /// <summary>
        /// Resets practice mode when starting a regular game
        /// </summary>
        private void ResetPracticeMode()
        {
            // Ensure practice mode is turned off when starting a regular game
            GameManager.gm.practiceMode = false;
            GameManager.gm.currentBetAmount = 0;
            // Hide difficulty label for regular multiplayer games
            if (difficultyText != null) difficultyText.gameObject.SetActive(false);
        }
        public void quit()
        {
            // Add code to quit .
            #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
            #else
                Application.Quit();
            #endif
        }
    }
}