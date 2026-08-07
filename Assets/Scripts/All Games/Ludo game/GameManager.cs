using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System.Linq;
using UnityEngine.UI;
using LudoGame; // Required for PracticeModeBetUI.DifficultyMode

public class GameManager : MonoBehaviour
{
    public LudoOnline ludoOnline;
    public static GameManager gm;
    public int numberOfStepsToMove;
    public int testDiceValue = -1;
    public RollingDice RollingDice;
    public AudioSource diceRollingClip, pieceMovingClip, safezoneClip, capturingClip, homeAudioClip;
    public AudioSource coinSoundClip;
    public float stepMoveDuration = 0.25f;
    public float piecesOutDuration = 0.25f;
    public bool canPlayerMove = true;
    public List<PathPoint> PlayerOnPathList = new List<PathPoint>();
    public bool canDiceRoll = true;
    public bool transferDice = false;
    public bool selfDice = false;
    public int blueOutPlayer;
    public int greenOutPlayer;
    public int redOutPlayer;
    public int yellowOutPlayer;
    public RollingDice[] manageRollingDice;
    public int blueCompletePlayer;
    public int redCompletePlayer;
    public int greenCompletePlayer;
    public int yellowCompletePlayer;
    public PlayerPieces[] bluePlayerPieces;
    public PlayerPieces[] redPlayerPieces;
    public PlayerPieces[] greenPlayerPieces;
    public PlayerPieces[] yellowPlayerPieces;
    public GameObject internetNotAvailablePanel;
    
    public PathPoint[] allPlayerBasePositions;
    
    public int totalPlayerCanPlay;
    public int totalSix = 0;
    
    // Ranking system variables
    public int currentRank = 1; // Tracks the next rank to assign (1st, 2nd, 3rd, 4th)
    public int[] playerRanks = new int[4]; // Stores the rank of each player (0=blue, 1=red, 2=green, 3=yellow)
    public Sprite[] winnerSprites; // References to the winner sprites (1st, 2nd, 3rd, 4th position sprites)
    public GameObject[] playerRankPositions; // References to the positions where rank images should be placed
    
    // Game Over reference
    private GameObject gameOverPanel;
    private GameObject winPanel;
    private GameObject losePanel;
    private GameObject multiplayerPanel;
    private Text multiplayerResultText;
    public bool isGameOver = false; // Add this line
    
    // Win reward display & 2x double reward
    private Text winAmountText;
    private Button doubleRewardButton;
    private GameObject doubleRewardPanel; // Parent panel of 2x button (to show/hide)
    private int lastWinCoinReward = 0; // Stores the coin reward so 2x button knows how much to add
    
    // Status panel for 2x reward feedback
    private GameObject doubleRewardStatusPanel;
    private Text doubleRewardStatusText;
    private Coroutine hideStatusCoroutine;
    
    public int currentPlayerIndex = 0;
    public Coroutine aiTurnCoroutine;
    
    // Method to initialize the dice to the blue player (index 0)
    public void InitializeDiceToBluePlayer()
    {
        // Deactivate all dice first
        foreach (var dice in manageRollingDice)
        {
            if (dice != null)
            {
                dice.gameObject.SetActive(false);
            }
        }
        
        // Set current player to blue (index 0)
        currentPlayerIndex = 0;
        
        // Activate blue player's dice
        if (manageRollingDice.Length > 0 && manageRollingDice[0] != null)
        {
            manageRollingDice[0].gameObject.SetActive(true);
            RollingDice = manageRollingDice[0];
        }
    }

    private void Awake()
    {
        if (gm == null)
        {
            gm = this;
            DontDestroyOnLoad(gameObject);
            
            // Start checking internet connectivity
            StartCoroutine(CheckInternetPeriodically());
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private IEnumerator CheckInternetPeriodically()
    {
        while (true)
        {
            bool isConnected = Application.internetReachability != NetworkReachability.NotReachable;
            
            if (internetNotAvailablePanel != null)
                internetNotAvailablePanel.SetActive(!isConnected);
            
            yield return new WaitForSeconds(1f); // Check every  seconds
        }
    }

    public void addPathPoint(PathPoint pathPoint)
    {
        PlayerOnPathList.Add(pathPoint);
    }

    public void removePathPoint(PathPoint pathPoint)
    {
        if (PlayerOnPathList.Contains(pathPoint))
        {
            PlayerOnPathList.Remove(pathPoint);
        }
        else
        {
            Debug.Log("Path point is not available for remove");
        }
    }

    public void rollingDiceManager()
    {
        if (transferDice)
        {
            transferDice = false;
            ShiftDice();
            canDiceRoll = true;
            
            // Reset AI turn coroutine when transferring dice
            if (aiTurnCoroutine != null)
            {
                StopCoroutine(aiTurnCoroutine);
                aiTurnCoroutine = null;
            }
        }
        else if (selfDice)
        {
            selfDice = false;
            canDiceRoll = true;
            
            // Reset AI turn coroutine when getting extra turn
            if (aiTurnCoroutine != null)
            {
                StopCoroutine(aiTurnCoroutine);
                aiTurnCoroutine = null;
            }
        }
    }

    public void SelfRoll()
    {
        if (totalPlayerCanPlay == 1 && RollingDice == manageRollingDice[2])
        {
            Invoke("Rolled", 0.6f);
        }
    }

    void Rolled()
    {
        manageRollingDice[2].RollDiceWithManualValue(testDiceValue);
    }

    void ShiftDice()
    {
        manageRollingDice[currentPlayerIndex].gameObject.SetActive(false);

        int nextPlayerIndex = currentPlayerIndex;
        do
        {
            nextPlayerIndex = (nextPlayerIndex + 1) % manageRollingDice.Length;
        } while (!IsPlayerActive(nextPlayerIndex) || IsPlayerCompleted(nextPlayerIndex));

        currentPlayerIndex = nextPlayerIndex;
        manageRollingDice[currentPlayerIndex].gameObject.SetActive(true);
    }
    
    private bool IsPlayerActive(int index)
    {
        if (totalPlayerCanPlay == 1 && index != 0 && index != 2) return false;
        if (totalPlayerCanPlay == 2 && index != 0 && index != 2) return false;
        if (totalPlayerCanPlay == 3 && index == 3) return false; 
        return true;
    }

    public bool IsPlayerCompleted(int index)
    {
        bool isCompleted = false;
        
        if (index == 0) {
            isCompleted = blueCompletePlayer == 4;
            if (isCompleted && playerRanks[0] == 0) {
                AssignPlayerRank(0); // Assign rank to blue player
            }
            return isCompleted;
        }
        if (index == 1) {
            isCompleted = redCompletePlayer == 4;
            if (isCompleted && playerRanks[1] == 0) {
                AssignPlayerRank(1); // Assign rank to red player
            }
            return isCompleted;
        }
        if (index == 2) {
            isCompleted = greenCompletePlayer == 4;
            if (isCompleted && playerRanks[2] == 0) {
                AssignPlayerRank(2); // Assign rank to green player
            }
            return isCompleted;
        }
        if (index == 3) {
            isCompleted = yellowCompletePlayer == 4;
            if (isCompleted && playerRanks[3] == 0) {
                AssignPlayerRank(3); // Assign rank to yellow player
            }
            return isCompleted;
        }
        return false;
    }

    public bool practiceMode = false;
    public int  currentBetAmount  = 0;
    public PracticeModeBetUI.DifficultyMode currentDifficulty = PracticeModeBetUI.DifficultyMode.Medium;
    public bool rewardMultiplierActive = false; // Set to true when user watches 2x rewarded ad
    public bool forceSixOnNextRoll     = false; // Set to true when user watches "GET 6" rewarded ad

    private void Update()
    {
        if (ludoOnline != null)
        {
            if (ludoOnline.test)
            {
                Rolled();
                ludoOnline.test = false;
            }

            if (ludoOnline.testClick)
            {
                ludoOnline.testClick = false;
                if (greenPlayerPieces.Length > 0 && greenPlayerPieces[0] != null)
                {
                    greenPlayerPieces[0].gameObject.GetComponent<GreenPlayer>().selfClick();
                }
            }
        }
        
        // Semi-automated practice mode - only AI plays automatically
        if (practiceMode)
        {
            // Only automate the AI player (Green)
            if (manageRollingDice[currentPlayerIndex] == manageRollingDice[2]) // AI's turn (Green)
            {
                // Only start the coroutine if one isn't already running and game isn't over
                if (aiTurnCoroutine == null && !isGameOver)
                {
                    aiTurnCoroutine = StartCoroutine(AutomatedAIBotTurn());
                }
            }
        }
    }

    private IEnumerator AutomatedAIBotTurn()
    {
        // Step 1: Roll dice automatically
        if (canDiceRoll && RollingDice.movePlayerPieces == null && RollingDice.generateRandomNumber == null)
        {
            manageRollingDice[currentPlayerIndex].mouseRoll();
            // We now wait for the dice to finish rolling AND the piece to move
            // if a move is made. The RollingDice script will handle setting
            // selfDice or transferDice.
        }
        else
        {
            // If we can't roll the dice right now, exit and try again later
            aiTurnCoroutine = null;
            yield break;
        }

        // Wait for the rolling dice logic to complete and set the turn state.
        // The RollingDice script now directly manages the `movePlayerPieces` coroutine.
        yield return new WaitUntil(() => RollingDice.movePlayerPieces == null && !canDiceRoll);

        // This is a safety check to ensure a small delay before the next action.
        yield return new WaitForSeconds(0.5f);

        int diceValue = numberOfStepsToMove;
        PlayerPieces[] aiPieces = greenPlayerPieces;
        PathMain aiPathMain = manageRollingDice[currentPlayerIndex].pathMain;
        PathPoint[] aiPath = aiPathMain.greenPath;

        // Step 2: Ask the shared bot AI for the best move given the current board state.
        // Priority order (see LudoBotAI.DecideMove): escape a threatened piece > capture
        // an opponent > secure a piece on a safe square > bring a new piece out on a 6 >
        // otherwise advance whichever movable piece has made the most progress.
        // Map PracticeModeBetUI difficulty to LudoBotAI.BotDifficulty
        LudoBotAI.BotDifficulty botDiff = currentDifficulty switch
        {
            PracticeModeBetUI.DifficultyMode.Easy => LudoBotAI.BotDifficulty.Easy,
            PracticeModeBetUI.DifficultyMode.Hard => LudoBotAI.BotDifficulty.Hard,
            _                                     => LudoBotAI.BotDifficulty.Medium
        };
        LudoBotAI.BotMoveDecision decision = LudoBotAI.DecideMove(this, aiPathMain, aiPieces, aiPath, diceValue, botDiff);


        if (decision.ReleaseBaseIndex >= 0)
        {
            manageRollingDice[currentPlayerIndex].makePlayerReadyToMove(decision.ReleaseBaseIndex);
            yield return new WaitForSeconds(0.5f);
        }
        else if (decision.PieceToMove != null)
        {
            yield return StartCoroutine(AutomatedMovePiece(decision.PieceToMove, aiPath, diceValue));
        }
        else
        {
            // No legal moves this turn - just wait briefly before transferring.
            yield return new WaitForSeconds(0.5f);
        }

        // Now, check the final state set by the RollingDice script.
        if (selfDice)
        {
            Debug.Log("AI got an extra turn. Re-rolling...");
            // Reset state for the next turn
            selfDice = false;
            canDiceRoll = true;
            // The coroutine will end here, and the Update loop will start it again
            // on the next frame due to `aiTurnCoroutine` being null.
        }
        else
        {
            Debug.Log("AI's turn is over. Transferring dice...");
            // The RollingDice script already set `transferDice = true`.
            // We just need to trigger the manager to shift the dice.
            rollingDiceManager();
        }

        // IMPORTANT: The coroutine must end here. The Update loop will
        // start a new one when the turn is ready.
        aiTurnCoroutine = null;
    }

    // This method is not currently used but kept for future reference if needed
    private IEnumerator AutomatedHumanBotTurn()
    {
        // This simulates human player for practice mode
        if (!canDiceRoll || RollingDice.movePlayerPieces != null || RollingDice.generateRandomNumber != null)
        {
            aiTurnCoroutine = null;
            yield break;
        }

        yield return new WaitForSeconds(0.5f); // Slightly longer delay for "human" turn

        // Step 1: Roll dice automatically (simulating human click)
        if (manageRollingDice[currentPlayerIndex] != null && manageRollingDice[currentPlayerIndex].gameObject.activeSelf)
        {
            manageRollingDice[currentPlayerIndex].mouseRoll();
        }
        else
        {
            Debug.LogWarning("Cannot roll dice: GameObject is inactive or null.");
            aiTurnCoroutine = null;
            yield break;
        }
        
        yield return new WaitUntil(() => !canDiceRoll);
        yield return new WaitForSeconds(0.5f);

        int diceValue = numberOfStepsToMove;
        PlayerPieces[] humanPieces = bluePlayerPieces;
        PathPoint[] humanPath = manageRollingDice[currentPlayerIndex].pathMain.bluePath;

        // Step 2: Find best move for human automatically
        PlayerPieces pieceToMove = null;

        // Priority 1: Move piece out of base on 6
        if (diceValue == 6 && blueOutPlayer < 4)
        {
            for (int i = 0; i < humanPieces.Length; i++)
            {
                if (!humanPieces[i].isReady && !humanPieces[i].isCompleted)
                {
                    manageRollingDice[currentPlayerIndex].makePlayerReadyToMove(i);
                    yield return new WaitForSeconds(0.5f);
                    break;
                }
            }
        }
        else
        {
            // Find movable pieces
            List<PlayerPieces> movablePieces = new List<PlayerPieces>();
            foreach (var piece in humanPieces)
            {
                if (piece.isReady && !piece.isCompleted && 
                    isPathPointAbleToMove(diceValue, piece.numberOfStepToAlreadyMoved, humanPath))
                {
                    movablePieces.Add(piece);
                }
            }

            if (movablePieces.Count > 0)
            {
                // Simple AI for human player - move furthest piece
                movablePieces.Sort((a, b) => b.numberOfStepToAlreadyMoved.CompareTo(a.numberOfStepToAlreadyMoved));
                pieceToMove = movablePieces[0];

                yield return StartCoroutine(AutomatedMovePiece(pieceToMove, humanPath, diceValue));
            }
            else
            {
                // No moves available for existing pieces
                // Try to take out a new piece if we have any in the base
                bool foundNewPiece = false;
                for (int i = 0; i < humanPieces.Length; i++)
                {
                    if (!humanPieces[i].isReady && !humanPieces[i].isCompleted)
                    {
                        // Found a piece in the base, try to move it next turn
                        foundNewPiece = true;
                        break;
                    }
                }
                
                if (!foundNewPiece)
                {
                    // All pieces are either on the board or completed
                    // Check if all pieces are completed
                    bool allCompleted = true;
                    foreach (var piece in humanPieces)
                    {
                        if (!piece.isCompleted)
                        {
                            allCompleted = false;
                            break;
                        }
                    }
                    
                    if (allCompleted)
                    {
                        // All pieces are completed, nothing to do
                        Debug.Log("All pieces completed for this player");
                    }
                }
                
                yield return new WaitForSeconds(0.5f);
            }
        }

        // Step 3: Transfer turn
        yield return new WaitForSeconds(0.5f);
        if (!selfDice) // Only transfer dice if we didn't get an extra turn
        {
            transferDice = true;
        }
        rollingDiceManager();
        
        aiTurnCoroutine = null;
    }

    private IEnumerator AutomatedMovePiece(PlayerPieces piece, PathPoint[] path, int steps)
    {
        // Find the index of the piece in the appropriate array
        int pieceIndex = -1;
        PlayerPieces[] piecesArray = null;
        
        if (piece.name.Contains("Blue"))
        {
            piecesArray = bluePlayerPieces;
        }
        else if (piece.name.Contains("Green"))
        {
            piecesArray = greenPlayerPieces;
        }
        else if (piece.name.Contains("Red"))
        {
            piecesArray = redPlayerPieces;
        }
        else if (piece.name.Contains("Yellow"))
        {
            piecesArray = yellowPlayerPieces;
        }
        
        if (piecesArray != null)
        {
            for (int i = 0; i < piecesArray.Length; i++)
            {
                if (piecesArray[i] == piece)
                {
                    pieceIndex = i;
                    break;
                }
            }
        }
        
        if (pieceIndex != -1)
        {
            // Use the RollingDice's moveStep method to properly move the piece
            // Get the piece name from the actual piece object
            string pieceName = piece.gameObject.name;
            RollingDice.movePlayerPieces = RollingDice.StartCoroutine(RollingDice.moveStep(pieceName));
            
            // Wait for piece movement to complete
            // Instead of using a fixed time, wait until the movePlayerPieces coroutine is null
            yield return new WaitUntil(() => RollingDice.movePlayerPieces == null);
        }
        else
        {
            // Fallback to the old method if we couldn't find the piece index
            piece.moveSteps(path);
            yield return new WaitForSeconds(1.0f);
        }
    }

    public bool isPathPointAbleToMove(int numberOfStepToMove, int numberOfStepToAlreadyMove, PathPoint[] pathPointToMove)
    {
        if (numberOfStepToMove == 0)
        {
            return false;
        }
        int leftNumberOfPath = pathPointToMove.Length - numberOfStepToAlreadyMove;

        return leftNumberOfPath >= numberOfStepToMove;
    }
    
    // Method to assign rank to a player when they complete all their pieces
    private void AssignPlayerRank(int playerIndex)
    {
        if (playerRanks[playerIndex] == 0) // Only assign if not already ranked
        {
            // Assign the current rank to this player
            playerRanks[playerIndex] = currentRank;
            
            // Activate the player's sprite and show the rank image
            DisplayPlayerRank(playerIndex, currentRank);
            
            // Increment the rank for the next player to complete
            currentRank++;
            
            Debug.Log("Player " + playerIndex + " finished in rank " + playerRanks[playerIndex]);
            
            // Check if game is over based on player count and completed players
            CheckGameOver();
        }
    }
    
    // Method to set the game over panel reference
    public void SetGameOverPanel(GameObject panel)
    {
        gameOverPanel = panel;
    }

    public void SetWinLosePanels(GameObject winPanelObj, GameObject losePanelObj)
    {
        winPanel = winPanelObj;
        losePanel = losePanelObj;
    }

    /// <summary>
    /// Call from UIManager to pass the win amount text, 2x button, its parent panel, and status panel.
    /// </summary>
    public void SetWinRewardUI(Text amountText, Button doubleBtn, GameObject doubleBtnPanel, GameObject statusPanel, Text statusText)
    {
        winAmountText = amountText;
        doubleRewardButton = doubleBtn;
        doubleRewardPanel = doubleBtnPanel;
        doubleRewardStatusPanel = statusPanel;
        doubleRewardStatusText = statusText;

        if (doubleRewardButton != null)
        {
            doubleRewardButton.onClick.RemoveAllListeners();
            doubleRewardButton.onClick.AddListener(OnDoubleRewardClicked);
        }

        // Hide 2x button panel and status panel initially
        if (doubleRewardPanel != null)
            doubleRewardPanel.SetActive(false);
        if (doubleRewardStatusPanel != null)
            doubleRewardStatusPanel.SetActive(false);
    }

    /// <summary>
    /// Called when player clicks the 2x button on win panel.
    /// Shows rewarded video ad → doubles the winning coins.
    /// </summary>
    private void OnDoubleRewardClicked()
    {
        if (lastWinCoinReward <= 0) return;

        if (GoogleAdsManager.Instance == null)
        {
            ShowDoubleRewardStatus("Ads not available right now. Try again later");
            Debug.LogWarning("[GameManager] GoogleAdsManager not available for 2x reward.");
            return;
        }

        GoogleAdsManager.Instance.ShowRewardedAd1(success =>
        {
            if (success)
            {
                // Give the same amount again (effectively doubling)
                int extraCoins = lastWinCoinReward;
                if (ProgressDataManager.Instance != null)
                {
                    ProgressDataManager.Instance.AddCoins(extraCoins);
                }
                else
                {
                    int current = PlayerPrefs.GetInt("TotalCoins", 0);
                    PlayerPrefs.SetInt("TotalCoins", current + extraCoins);
                    PlayerPrefs.Save();
                }

                // Update the win text to show doubled amount
                int totalReward = lastWinCoinReward * 2;
                if (winAmountText != null)
                    winAmountText.text = $"You won {totalReward} !";

                // Update currency UI
                LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
                if (uiManager != null)
                {
                    if (uiManager.useInspectorData)
                    {
                        uiManager.testCoins = PlayerPrefs.GetInt("TotalCoins", 0);
                    }
                    uiManager.UpdateCurrencyUI();
                }

                Debug.Log($"[GameManager] 2x Reward! Extra {extraCoins} coins added. Total reward: {totalReward}");

                // Show success status
                ShowDoubleRewardStatus("Congrats you doubled your coins");

                // Play coin sound
                if (coinSoundClip != null) coinSoundClip.Play();

                // Prevent claiming again — remove all listeners so button does nothing
                lastWinCoinReward = 0;
                if (doubleRewardButton != null)
                    doubleRewardButton.onClick.RemoveAllListeners();
            }
            else
            {
                ShowDoubleRewardStatus("Ads not available right now. Try again later");
                Debug.Log("[GameManager] 2x Reward ad not completed.");
            }
        }, false);
    }

    /// <summary>
    /// Shows the status panel with a message for a few seconds then auto-hides it.
    /// </summary>
    private void ShowDoubleRewardStatus(string message)
    {
        if (doubleRewardStatusPanel != null)
            doubleRewardStatusPanel.SetActive(true);

        if (doubleRewardStatusText != null)
            doubleRewardStatusText.text = message;

        // Cancel any existing hide coroutine
        if (hideStatusCoroutine != null)
            StopCoroutine(hideStatusCoroutine);

        hideStatusCoroutine = StartCoroutine(HideDoubleRewardStatusAfterDelay(3f));
    }

    private IEnumerator HideDoubleRewardStatusAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (doubleRewardStatusPanel != null)
            doubleRewardStatusPanel.SetActive(false);
    }
    
    public void SetMultiplayerPanel(GameObject panel, Text resultText)
    {
        multiplayerPanel = panel;
        multiplayerResultText = resultText;
    }
    
    // Method to check if the game is over based on player count and completed players
    private void CheckGameOver()
    {
        int completedPlayerCount = 0;
        
        // Count completed players
        if (blueCompletePlayer == 4) completedPlayerCount++;
        if (redCompletePlayer == 4) completedPlayerCount++;
        if (greenCompletePlayer == 4) completedPlayerCount++;
        if (yellowCompletePlayer == 4) completedPlayerCount++;
        
        bool gameOverNow = false;
        
        // Determine if game is over based on player count and completed players
        switch (totalPlayerCanPlay)
        {
            case 4: // 4-player game
                gameOverNow = completedPlayerCount >= 3; // Game over when 3 players have completed
                break;
            case 3: // 3-player game
                gameOverNow = completedPlayerCount >= 2; // Game over when 2 players have completed
                break;
            case 2: // 2-player game or practice mode
                gameOverNow = completedPlayerCount >= 1; // Game over when 1 player has completed
                break;
        }
        
        
        // Show game over panel if game is over
        if (gameOverNow && gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            canDiceRoll = false; // Disable dice rolling
            this.isGameOver = true; // Set game over flag
            UpdateResultPanels();

            // Analytics: Track result screen
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackScreenOpen("result");

            // Track Game Played/Won Mission
            if (MissionProgressManager.Instance != null)
            {
                MissionProgressManager.Instance.OnGamePlayed();
                
                // Assuming playerIndex 0 is the local player (Blue)
                if (playerRanks[0] == 1)
                {
                    MissionProgressManager.Instance.OnGameWon();
                }
            }

            // Practice Mode Rewards/Deductions (Playing with Bots)
            if (practiceMode)
            {
                if (playerRanks[0] == 1) // Win
                {
                    // Random trophy reward between 10-15
                    int trophyReward = UnityEngine.Random.Range(10, 16);
                    ProgressDataManager.Instance.AddTrophies(trophyReward);
                    
                    // Reward the player with coins based on selected difficulty multiplier
                    float multiplier = currentDifficulty switch
                    {
                        PracticeModeBetUI.DifficultyMode.Easy => 1.8f,
                        PracticeModeBetUI.DifficultyMode.Hard => 2.5f,
                        _                                     => 2.0f   // Medium (default)
                    };
                    if (rewardMultiplierActive) multiplier *= 2f; // 2x rewarded ad boost
                    int coinReward = Mathf.RoundToInt(currentBetAmount * multiplier);
                    ProgressDataManager.Instance.AddCoins(coinReward);
                    
                    // Store reward for 2x button and show win amount
                    lastWinCoinReward = coinReward;
                    if (winAmountText != null)
                        winAmountText.text = $"You won {coinReward} !";
                    
                    // Show 2x button so player can double via ad
                    if (doubleRewardPanel != null)
                        doubleRewardPanel.SetActive(true);
                    if (doubleRewardButton != null)
                        doubleRewardButton.interactable = true;
                    
                    Debug.Log($"[GameManager] Practice Mode Win! Rewarding {coinReward} coins and {trophyReward} trophies (Bet: {currentBetAmount})");

                    // Play coin sound
                    if (coinSoundClip != null) coinSoundClip.Play();

                    // Analytics: Track practice mode win
                    if (GameAnalyticsManager.Instance != null)
                        GameAnalyticsManager.Instance.TrackGameEnd("win", coinReward, 0);
                }
                else // Loss
                {
                    // Random trophy deduction between 2-5
                    int trophyDeduction = -UnityEngine.Random.Range(2, 6);
                    ProgressDataManager.Instance.AddTrophies(trophyDeduction);
                    
                    // No win reward — hide win amount and 2x button
                    lastWinCoinReward = 0;
                    if (winAmountText != null)
                        winAmountText.text = "";
                    if (doubleRewardPanel != null)
                        doubleRewardPanel.SetActive(false);
                    
                    // Coins are already deducted when the game starts in PracticeModeBetUI.cs
                    Debug.Log($"[GameManager] Practice Mode Loss. Deducting {Mathf.Abs(trophyDeduction)} trophies. (Bet of {currentBetAmount} was lost)");

                    // Analytics: Track practice mode loss
                    if (GameAnalyticsManager.Instance != null)
                        GameAnalyticsManager.Instance.TrackGameEnd("lose", 0, currentBetAmount);
                }
            }
            else
            {
                // Local multiplayer — hide win reward UI
                lastWinCoinReward = 0;
                if (winAmountText != null)
                    winAmountText.text = "";
                if (doubleRewardPanel != null)
                    doubleRewardPanel.SetActive(false);
                    
                Debug.Log("[GameManager] Local multiplayer game - no rewards given");

                // Analytics: Track local multiplayer game end
                if (GameAnalyticsManager.Instance != null)
                {
                    string result = playerRanks[0] == 1 ? "win" : "lose";
                    GameAnalyticsManager.Instance.TrackGameEnd(result, 0, 0);
                }
            }
        }
    }

    private void UpdateResultPanels()
    {
        if (winPanel == null || losePanel == null) return;

        winPanel.SetActive(false);
        losePanel.SetActive(false);

        if (practiceMode)
        {
            bool blueWon = playerRanks[0] == 1;
            winPanel.SetActive(blueWon);
            losePanel.SetActive(!blueWon);
        }
        else
        {
            winPanel.SetActive(false);
            losePanel.SetActive(false);
            
            if (multiplayerPanel != null)
            {
                multiplayerPanel.SetActive(true);
                if (multiplayerResultText != null)
                {
                    for (int i = 0; i < playerRanks.Length; i++)
                    {
                        if (playerRanks[i] == 1)
                        {
                            string winnerColor = "";
                            switch (i)
                            {
                                case 0: winnerColor = "Blue"; break;
                                case 1: winnerColor = "Red"; break;
                                case 2: winnerColor = "Green"; break;
                                case 3: winnerColor = "Yellow"; break;
                            }
                            multiplayerResultText.text = winnerColor + " Player Wins!";
                            break;
                        }
                    }
                }
            }
        }
    }

    // Method to reset player ranks for game restart
    public void ResetPlayerRanks()
    {
        // Reset current rank to 1
        currentRank = 1;
        isGameOver = false; // Reset game over flag
        
        // Reset all player ranks
        for (int i = 0; i < playerRanks.Length; i++)
        {
            playerRanks[i] = 0;
        }
        
        // Hide all player rank sprites
        if (playerRankPositions != null)
        {
            foreach (GameObject sprite in playerRankPositions)
            {
                if (sprite != null)
                {
                    sprite.SetActive(false);
                }
            }
        }
        
        // Hide game over panel
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
        if (winPanel != null) winPanel.SetActive(false);
        if (losePanel != null) losePanel.SetActive(false);
        if (multiplayerPanel != null) multiplayerPanel.SetActive(false);
        
        // Reset win reward UI
        lastWinCoinReward = 0;
        if (winAmountText != null) winAmountText.text = "";
        if (doubleRewardPanel != null) doubleRewardPanel.SetActive(false);
    }
    
    // Method to display the rank image for a player
    private void DisplayPlayerRank(int playerIndex, int rank)
    {
        if (winnerSprites == null || winnerSprites.Length < rank || playerRankPositions == null || playerRankPositions.Length <= playerIndex)
        {
            Debug.LogError("Winner sprites or player positions not properly set up!");
            return;
        }
        
        // Get the rank sprite (winner1, winner2, etc.)
        Sprite winnerSprite = winnerSprites[rank - 1]; // -1 because ranks start at 1 but array indices at 0
        
        if (winnerSprite != null)
        {
            // Get the position where to display the rank image
            GameObject rankPosition = playerRankPositions[playerIndex];
            
            if (rankPosition != null)
            {
                // Activate the player's sprite if it was disabled
                rankPosition.SetActive(true);
                
                // Set the sprite on the SpriteRenderer component
                SpriteRenderer spriteRenderer = rankPosition.GetComponent<SpriteRenderer>();
                if (spriteRenderer != null)
                {
                    spriteRenderer.sprite = winnerSprite;
                }
                else
                {
                    // If there's no SpriteRenderer, try to find one in children
                    spriteRenderer = rankPosition.GetComponentInChildren<SpriteRenderer>();
                    if (spriteRenderer != null)
                    {
                        spriteRenderer.sprite = winnerSprite;
                    }
                    else
                    {
                        Debug.LogError("No SpriteRenderer found on player rank position!");
                    }
                }
                
                Debug.Log("Displayed rank " + rank + " for player " + playerIndex);
            }
        }
    }
}