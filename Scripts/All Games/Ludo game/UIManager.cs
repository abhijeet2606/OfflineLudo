using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LudoGame
{
    public class UIManager : MonoBehaviour
    {
        public GameObject mainPanel;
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
        
        // Game control buttons
        public Button backButton;
        public Button replayButton;
        public Button menuButton;
        
        /// <summary>
        /// Starts a new game with a specified number of players.
        /// </summary>
        /// <param name="playerCount">The total number of players in the game (2, 3, or 4).</param>
        public void StartGame(int playerCount)
        {
            // First, set the total number of players in the GameManager
            GameManager.gm.totalPlayerCanPlay = playerCount;

            // Reset practice mode when starting a regular game
            ResetPracticeMode();

            // Find RollingDice to reset game state
            RollingDice rollingDice = FindObjectOfType<RollingDice>();
            if (rollingDice != null)
            {
                // Reset all game pieces and state before starting a new game
                rollingDice.ResetAllGamePieces();
                rollingDice.ResetGameState();
            }

            // Transition from the main menu to the game board
            mainPanel.SetActive(false);
            gamePanel.SetActive(true);

            // Configure the board based on the number of players
            ConfigureBoardForPlayers(playerCount);
            
            // Initialize the ranking system
            InitializeRankingSystem();
            
            // Setup game control buttons
            SetupGameButtons();
            
            // Initialize dice to blue player
            GameManager.gm.InitializeDiceToBluePlayer();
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
            // This ensures we start from a clean state regardless of previous game configuration
            ResetAllPlayerPieces();
            
            // By default, assume a 4-player game and deactivate some based on the playerCount
            switch (playerCount)
            {
                case 2:
                    // For 2-player game, ensure Blue and Green are active, hide Red and Yellow
                    redPieces.SetActive(false);
                    yellowPieces.SetActive(false);
                    // Hide all pieces associated with the GameManager for this color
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

        public void PlayPracticeMode()
        {
            GameManager.gm.totalPlayerCanPlay = 2;
            mainPanel.SetActive(false);
            gamePanel.SetActive(true);
            ConfigureBoardForPlayers(2);
            GameManager.gm.practiceMode = true;
            
            // Initialize the ranking system for practice mode
            InitializeRankingSystem();
            
            // Setup game control buttons
            SetupGameButtons();
            
            // Initialize dice to blue player
            GameManager.gm.InitializeDiceToBluePlayer();
        }
        
        /// <summary>
        /// Resets practice mode when starting a regular game
        /// </summary>
        private void ResetPracticeMode()
        {
            // Ensure practice mode is turned off when starting a regular game
            GameManager.gm.practiceMode = false;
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