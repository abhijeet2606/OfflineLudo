using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class RollingDice : MonoBehaviour
{
    public Sprite[] number;
    public SpriteRenderer SpriteRenderer;
    public int numberGot;
    public SpriteRenderer diceAnimation;
    public Coroutine generateRandomNumber; // Made public so it can be checked in GameManager
    public PathMain pathMain;
    PlayerPieces[] currentPlayerPieces;
    PathPoint[] pathPointToMoveOn;
    public Coroutine movePlayerPieces;
    PlayerPieces outPlayerPiece;
    int maxNumber = 6;

    // Consecutive rolls (while every piece of this colour is still in base) that did NOT
    // come up six. Reset whenever a six is rolled or a piece leaves base; see RollBiasedDiceValue.
    private int noSixStreak = 0;
    
    // UI Button references
    public Button backButton;
    public Button menuButton;
    public Button replayButton;

    private void Awake()
    {
        pathMain = FindObjectOfType<PathMain>();
    }

    void Start()
    {
        
    }

    public void OnMouseDown()
    {
        // Prevent manual rolling for green player in practice mode
        if (GameManager.gm.practiceMode && this == GameManager.gm.manageRollingDice[2])
        {
            return; // Don't allow manual rolling for green player (AI) in practice mode
        }
        
        // Prevent multiple clicks from being processed
        if (!GameManager.gm.canDiceRoll || generateRandomNumber != null || movePlayerPieces != null)
        {
            return; // Exit if dice is already rolling, a piece is moving, or not allowed to roll
        }
        
        RollDiceWithManualValue(GameManager.gm.testDiceValue);
    }

    public void mouseRoll()
    {
        // Prevent multiple clicks from being processed
        if (!GameManager.gm.canDiceRoll || generateRandomNumber != null || movePlayerPieces != null)
        {
            return; // Exit if dice is already rolling, a piece is moving, or not allowed to roll
        }
        
        RollDiceWithManualValue(GameManager.gm.testDiceValue);
    }

    public void RollDiceWithManualValue(int manualValue)
    {
        // Prevent multiple dice rolls while one is in progress
        if (!GameManager.gm.canDiceRoll || generateRandomNumber != null || movePlayerPieces != null)
        {
            return; // Exit if dice is already rolling, a piece is moving, or not allowed to roll
        }
        
        // Start the rolling coroutine
        generateRandomNumber = StartCoroutine(rolling(manualValue));
    }

    IEnumerator rolling(int manualValue)
    {
        bool retryNeeded = false;
        int retryValue = -1;
        GameManager.gm.transferDice = false;
        yield return new WaitForEndOfFrame();

        if (GameManager.gm.canDiceRoll)
        {
            try
            {
                GameManager.gm.diceRollingClip.Play();
                GameManager.gm.canDiceRoll = false;
                SpriteRenderer.gameObject.SetActive(false);
                diceAnimation.gameObject.SetActive(true);
            }
            catch (System.Exception e)
            {
                Debug.LogError("Error setting up dice roll: " + e.Message);
                GameManager.gm.canDiceRoll = true;
                GameManager.gm.transferDice = true;
                SpriteRenderer.gameObject.SetActive(true);
                diceAnimation.gameObject.SetActive(false);
                generateRandomNumber = null;
                yield break;
            }
            
            // Ensure dice animation is properly shown during rolling
            if (!diceAnimation.gameObject.activeSelf)
            {
                diceAnimation.gameObject.SetActive(true);
                SpriteRenderer.gameObject.SetActive(false);
            }
            
            // Use consistent dice animation for all players
            yield return new WaitForSeconds(0.5f); // Consistent animation for all players
            
            // Process dice roll logic
            try
            {
                if (GameManager.gm.totalSix == 2)
                {
                    maxNumber = 5;
                }
                else
                {
                    maxNumber = 6;
                }
                GameManager.gm.RollingDice = this;
                if (GameManager.gm.ludoOnline != null && GameManager.gm.ludoOnline.multiplayerMode && GameManager.gm.manageRollingDice[GameManager.gm.ludoOnline.selfColour] != GameManager.gm.RollingDice)
                {
                    if (Backend.self.checkUpdate("green"))
                    {
                        numberGot = 1;
                    }
                    else
                    {
                        // Avoid recursive coroutine calls which can cause stack overflow
                        if (generateRandomNumber != null)
                        {
                            StopCoroutine(generateRandomNumber);
                            generateRandomNumber = null;
                        }
                        // Ensure dice is in correct state before retrying
                        SpriteRenderer.gameObject.SetActive(true);
                        diceAnimation.gameObject.SetActive(false);
                        
                        // Exit the try block without yielding
                        throw new System.Exception("Need to retry rolling");
                    }
                }
                else
                {
                    if (manualValue >= 1 && manualValue <= 6)
                    {
                        numberGot = manualValue - 1;
                    }
                    else
                    {
                        numberGot = RollBiasedDiceValue(maxNumber);
                    }
                }
                
                if (numberGot == 5)
                {
                    GameManager.gm.totalSix++;
                    // Track Roll Six Mission
                    if (MissionProgressManager.Instance != null)
                    {
                        MissionProgressManager.Instance.OnRollSix();
                    }
                }
                else
                {
                    GameManager.gm.totalSix = 0;
                }
                SpriteRenderer.sprite = number[numberGot];
                GameManager.gm.numberOfStepsToMove = numberGot + 1;
                
                // Always ensure the dice animation is hidden and the sprite is shown
                SpriteRenderer.gameObject.SetActive(true);
                diceAnimation.gameObject.SetActive(false);
            }
            catch (System.Exception e)
            {
                // Check if this is our special retry exception
                bool needsRetry = e.Message == "Need to retry rolling";
                
                if (needsRetry)
                {
                    // Exit the try-catch block to handle retry
                    // Always ensure the dice animation is hidden and the sprite is shown
                    SpriteRenderer.gameObject.SetActive(true);
                    diceAnimation.gameObject.SetActive(false);
                    generateRandomNumber = null;
                    
                    // Set flag to retry after exiting catch block
                    retryNeeded = true;
                    retryValue = manualValue;
                }
                else
                {
                    // Log the error and recover game state for real errors
                    Debug.LogError("Error in rolling dice: " + e.Message + "\n" + e.StackTrace);
                    GameManager.gm.canDiceRoll = true;
                    GameManager.gm.transferDice = true;
                    // Always ensure the dice animation is hidden and the sprite is shown
                    SpriteRenderer.gameObject.SetActive(true);
                    diceAnimation.gameObject.SetActive(false);
                    generateRandomNumber = null;
                    yield break;
                }
            }
        }
        
        // Handle retry if needed
        if (retryNeeded)
        {
            yield return new WaitForEndOfFrame();
            
            // Check if this was a retry from the online multiplayer section
            if (GameManager.gm.ludoOnline != null && GameManager.gm.ludoOnline.multiplayerMode && 
                GameManager.gm.manageRollingDice[GameManager.gm.ludoOnline.selfColour] != GameManager.gm.RollingDice)
            {
                generateRandomNumber = StartCoroutine(rolling(retryValue));
                yield break;
            }
            
            // Retry the roll
            generateRandomNumber = StartCoroutine(rolling(retryValue));
            yield break;
        }
        
        yield return new WaitForEndOfFrame();

        int numberOfSteps = GameManager.gm.numberOfStepsToMove;
        
        (currentPlayerPieces, pathPointToMoveOn) = GetCurrentPlayerDetails();
        
        // Check for null references to prevent crashes
        if (currentPlayerPieces == null || pathPointToMoveOn == null)
        {
            Debug.LogError("Critical error: currentPlayerPieces or pathPointToMoveOn is null");
            GameManager.gm.canDiceRoll = true;
            GameManager.gm.transferDice = true;
            // Ensure dice is visible and animation is hidden
            SpriteRenderer.gameObject.SetActive(true);
            diceAnimation.gameObject.SetActive(false);
            generateRandomNumber = null;
            yield break;
        }
        
        int outPieces = GetOutPlayerCount();
        
        // Check which pieces are able to move
        List<PlayerPieces> movablePieces = GetMovablePieces();

        // New logic to handle automatic moves or manual selection
        if (numberOfSteps == 6 && outPieces == 0 && GameManager.gm.canPlayerMove && (!GameManager.gm.practiceMode || GameManager.gm.currentPlayerIndex != 2))
        {
            GameManager.gm.canPlayerMove = false;
            makePlayerReadyToMove(0);
        }
        else if (numberOfSteps == 6 && outPieces > 0 && outPieces < 4)
        {
            // If it's a 6 and some pieces are out but not all, let player choose
            // (they might want to bring out another piece instead of moving an existing one)
            GameManager.gm.canPlayerMove = true;
            
            // Normalize the size of all pieces that can be moved to make selection easier
            NormalizeMovablePiecesSize();
        }
        else if (movablePieces.Count == 1)
        {
            // If only one piece can move, move it automatically
            GameManager.gm.canPlayerMove = false;
            // Track the coroutine to prevent multiple dice rolls while a piece is moving
            movePlayerPieces = StartCoroutine(moveStep(movablePieces[0].gameObject.name));
        }
        else if (movablePieces.Count > 1)
        {
            // If multiple pieces can move, let the player choose
            GameManager.gm.canPlayerMove = true;
            
            // Normalize the size of all pieces that can be moved to make selection easier
            NormalizeMovablePiecesSize();
        }
        else
        {
            // No pieces can move, transfer the turn
            yield return new WaitForSeconds(0.5f);
            GameManager.gm.selfDice = false;
            GameManager.gm.transferDice = true;
            
            // Restore original scaling of all pieces
            RestoreAllPiecesScaling();
            
            // Ensure movePlayerPieces is null since we're not moving any pieces
            movePlayerPieces = null;
            
            // Call rollingDiceManager directly here since moveStep won't be called
            // when no pieces can move
            GameManager.gm.rollingDiceManager();
        }
        
        // Remove the general call to GameManager.gm.rollingDiceManager(); here.
        // It's now handled by the moveStep coroutine or the special case above.
        
        // Always ensure the dice animation is hidden and the sprite is shown at the end
        SpriteRenderer.gameObject.SetActive(true);
        diceAnimation.gameObject.SetActive(false);
        
        generateRandomNumber = null;
    }

    // Generates the dice face (0-based, i.e. face value - 1) with two fairness/excitement
    // biases layered on top of a uniform roll, applied identically whether the current
    // roller is the bot or the human player:
    //  1. If every one of this colour's pieces is still in base, a six is guaranteed
    //     within 6 consecutive rolls (never leaves a player stuck unable to start).
    //  2. Otherwise, if there's a piece that could escape an immediate capture threat or
    //     capture an opponent this turn, the exact number needed for that has a 50%
    //     chance of coming up - the same "needed number" priority order the bot's own
    //     move selection uses (see LudoBotAI.GetPreferredDiceValue).
    private int RollBiasedDiceValue(int maxFaces)
    {
        var (myPieces, myPath) = GetCurrentPlayerDetails();
        bool allPiecesInBase = myPieces != null && myPieces.Length > 0 &&
            myPieces.All(p => p != null && !p.isReady && !p.isCompleted);

        if (maxFaces >= 6 && allPiecesInBase)
        {
            if (noSixStreak >= 5)
            {
                noSixStreak = 0;
                return 5; // face value 6
            }
        }
        else
        {
            noSixStreak = 0; // rule only applies while every piece is in base
        }

        int neededValue = LudoBotAI.GetPreferredDiceValue(GameManager.gm, pathMain, myPieces, myPath);
        int roll = (neededValue >= 1 && neededValue <= maxFaces && Random.value < 0.5f)
            ? neededValue - 1
            : Random.Range(0, maxFaces);

        if (maxFaces >= 6 && allPiecesInBase)
        {
            noSixStreak = (roll == 5) ? 0 : noSixStreak + 1;
        }

        return roll;
    }

    // Helper method to get a list of all pieces that can move with the current dice roll
    private List<PlayerPieces> GetMovablePieces()
    {
        List<PlayerPieces> movablePieces = new List<PlayerPieces>();
        if (currentPlayerPieces == null) return movablePieces;

        int numberOfSteps = GameManager.gm.numberOfStepsToMove;
        bool canBringOutPiece = (numberOfSteps == 6);

        foreach (var piece in currentPlayerPieces)
        {
            // Include pieces that can be brought out with a 6
            if (canBringOutPiece && !piece.isReady && !piece.isCompleted)
            {
                movablePieces.Add(piece);
            }
            // Include pieces that are already out and can move
            else if (piece.isReady && !piece.isCompleted && 
                isPathPointAbleToMove(numberOfSteps, piece.numberOfStepToAlreadyMoved, pathPointToMoveOn) &&
                piece.numberOfStepToAlreadyMoved + numberOfSteps <= pathPointToMoveOn.Length)
            {
                movablePieces.Add(piece);
            }
        }
        return movablePieces;
    }
    
    // Helper method to normalize the size of all pieces that can be moved
    private void NormalizeMovablePiecesSize()
    {
        List<PlayerPieces> movablePieces = GetMovablePieces();
        
        // Normalize the size of all movable pieces
        foreach (var piece in movablePieces)
        {
            if (piece != null)
            {
                piece.transform.localScale = new Vector3(1f, 1f, 1f);
            }
        }
    }
    
    // Helper method to restore the original scaling of all pieces
    private void RestoreAllPiecesScaling()
    {
        // Get all path points with player pieces from PlayerOnPathList
        List<PathPoint> pathPointsWithPieces = new List<PathPoint>();
        
        // Add all path points with pieces to the list
        foreach (var pathPoint in GameManager.gm.PlayerOnPathList)
        {
            if (pathPoint != null && pathPoint.playerPiecesList.Count > 0)
            {
                pathPointsWithPieces.Add(pathPoint);
            }
        }
        
        // Restore scaling for all path points with pieces
        foreach (var pathPoint in pathPointsWithPieces)
        {
            pathPoint.rescaleAndPositionAllPlayerPieces();
        }
    }
    
    private (PlayerPieces[], PathPoint[]) GetCurrentPlayerDetails()
    {
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0])
        {
            return (GameManager.gm.bluePlayerPieces, pathMain.bluePath);
        }
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1])
        {
            return (GameManager.gm.redPlayerPieces, pathMain.redPath);
        }
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2])
        {
            return (GameManager.gm.greenPlayerPieces, pathMain.greenPath);
        }
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3])
        {
            return (GameManager.gm.yellowPlayerPieces, pathMain.yellowPath);
        }
        return (null, null);
    }
    
    private int GetOutPlayerCount()
    {
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0]) return GameManager.gm.blueOutPlayer;
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1]) return GameManager.gm.redOutPlayer;
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2]) return GameManager.gm.greenOutPlayer;
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3]) return GameManager.gm.yellowOutPlayer;
        return 0;
    }

    private bool CheckIfAnyPieceCanMove()
    {
        if (currentPlayerPieces == null) return false;
        
        foreach (var piece in currentPlayerPieces)
        {
            if (piece.isReady && !piece.isCompleted && 
                isPathPointAbleToMove(GameManager.gm.numberOfStepsToMove, piece.numberOfStepToAlreadyMoved, pathPointToMoveOn) &&
                piece.numberOfStepToAlreadyMoved + GameManager.gm.numberOfStepsToMove <= pathPointToMoveOn.Length)
            {
                return true;
            }
        }
        return false;
    }

    int outPlayerToMove()
    {
        for (int i = 0; i < 4; i++)
        {
            if (!GameManager.gm.greenPlayerPieces[i].isReady)
            {
                return i;
            }
        }
        return 0;
    }

    public bool playerCannotMove()
    {
        (currentPlayerPieces, pathPointToMoveOn) = GetCurrentPlayerDetails();
        int outPieces = GetOutPlayerCount();
        int numberOfSteps = GameManager.gm.numberOfStepsToMove;
        
        // Debug information
        Debug.Log("Checking if player can move with steps: " + numberOfSteps);
        
        // If no pieces are out and we didn't roll a 6, we can't move
        if (outPieces == 0)
        {
            return numberOfSteps != 6;
        }

        // Check if any ready pieces can move
        bool anyReadyPieceCanMove = false;
        for (int i = 0; i < currentPlayerPieces.Length; i++)
        {
            var piece = currentPlayerPieces[i];
            if (piece.isReady && !piece.isCompleted)
            {
                Debug.Log("Piece " + piece.name + " is ready and not completed");
                Debug.Log("Current position: " + piece.numberOfStepToAlreadyMoved + ", Path length: " + pathPointToMoveOn.Length);
                
                if (isPathPointAbleToMove(numberOfSteps, piece.numberOfStepToAlreadyMoved, pathPointToMoveOn) &&
                    piece.numberOfStepToAlreadyMoved + numberOfSteps <= pathPointToMoveOn.Length)
                {
                    Debug.Log("Piece " + piece.name + " can move");
                    anyReadyPieceCanMove = true;
                    break;
                }
            }
        }
        
        // If any piece can move, we're good
        if (anyReadyPieceCanMove)
        {
            return false;
        }
        
        // If we rolled a 6, check if we have any pieces in the base that can be brought out
        if (numberOfSteps == 6)
        {
            for (int i = 0; i < currentPlayerPieces.Length; i++)
            {
                var piece = currentPlayerPieces[i];
                if (!piece.isReady && !piece.isCompleted)
                {
                    // Found a piece that can be brought out
                    Debug.Log("Piece " + piece.name + " can be brought out with a 6");
                    return false;
                }
            }
        }
        
        Debug.Log("Player cannot move any pieces");
        // No pieces can move
        return true;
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

    public void makePlayerReadyToMove(int outPlayer)
    {
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0])
        {
            outPlayerPiece = GameManager.gm.bluePlayerPieces[outPlayer];
            pathPointToMoveOn = pathMain.bluePath;
            GameManager.gm.blueOutPlayer += 1;
            GameManager.gm.ludoOnline.bluePlayer.pieces = outPlayerPiece.gameObject.name;
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1])
        {
            outPlayerPiece = GameManager.gm.redPlayerPieces[outPlayer];
            pathPointToMoveOn = pathMain.redPath;
            GameManager.gm.redOutPlayer += 1;
            GameManager.gm.ludoOnline.redPlayer.pieces = outPlayerPiece.gameObject.name;
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2])
        {
            outPlayerPiece = GameManager.gm.greenPlayerPieces[outPlayer];
            pathPointToMoveOn = pathMain.greenPath;
            GameManager.gm.greenOutPlayer += 1;
            GameManager.gm.ludoOnline.greenPlayer.pieces = outPlayerPiece.gameObject.name;
            
            // Speed up AI decision-making in practice mode
            if (GameManager.gm.practiceMode)
            {
                StartCoroutine(SpeedUpAIDecision());
            }
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3])
        {
            outPlayerPiece = GameManager.gm.yellowPlayerPieces[outPlayer];
            pathPointToMoveOn = pathMain.yellowPath;
            GameManager.gm.yellowOutPlayer += 1;
            GameManager.gm.ludoOnline.yellowPlayer.pieces = outPlayerPiece.gameObject.name;
        }

        StartCoroutine(MakePieceReadyAnimated(outPlayerPiece, pathPointToMoveOn[0]));
    }

    IEnumerator MoveToPosition(Transform piece, Vector3 target, float duration)
    {
        Vector3 start = piece.position;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            piece.position = Vector3.Lerp(start, target, elapsed / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        piece.position = target;
    }

    IEnumerator MakePieceReadyAnimated(PlayerPieces piece, PathPoint targetPathPoint)
    {
        piece.isReady = true;
        Vector3 target = targetPathPoint.transform.position;
        yield return StartCoroutine(MoveToPosition(piece.transform, target, GameManager.gm.piecesOutDuration));

        piece.numberOfStepToAlreadyMoved = 1;
        piece.previusPathPoint = targetPathPoint;
        piece.currentPathPoint = targetPathPoint;
        piece.currentPathPoint.addPlayerPiece(piece);
        GameManager.gm.addPathPoint(piece.currentPathPoint);

        if (GameManager.gm.practiceMode && GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2])
        {
            StartCoroutine(SpeedUpAIDecision());
        }
        else
        {
            StartCoroutine(DelayedSelfDice());
        }
    }
    
    // Coroutine for AI decision-making in practice mode with consistent timing
    IEnumerator SpeedUpAIDecision()
    {
        yield return new WaitForSeconds(0.5f); // Use consistent delay for AI decision
        
        // Proceed to the next action
        GameManager.gm.canDiceRoll = true;
        GameManager.gm.selfDice = true;
        GameManager.gm.transferDice = false;
        GameManager.gm.numberOfStepsToMove = 0;
    }
    
    // Coroutine to add a delay before allowing the same player to roll again
    public IEnumerator DelayedSelfDice()
    {
        yield return new WaitForSeconds(0.5f); // Short delay before allowing the same player to roll again
        
        GameManager.gm.canDiceRoll = true;
        GameManager.gm.selfDice = true;
        GameManager.gm.transferDice = false;
        GameManager.gm.numberOfStepsToMove = 0;
    }

    public IEnumerator moveStep(string pieceName)
    {
        // Restore original scaling of all pieces before moving
        RestoreAllPiecesScaling();
        
        (currentPlayerPieces, pathPointToMoveOn) = GetCurrentPlayerDetails();
        PlayerPieces pieceToMove = System.Array.Find(currentPlayerPieces, piece => piece.gameObject.name == pieceName);
        
        if (pieceToMove == null)
        {
            Debug.LogError("Piece not found with name: " + pieceName);
            yield break;
        }
        
        // Don't allow moving completed pieces
        if (pieceToMove.isCompleted)
        {
            Debug.Log("Piece is already completed, cannot move: " + pieceToMove.name);
            // Ensure the piece stays at its current position
            if (pieceToMove.currentPathPoint != null && pieceToMove.currentPathPoint.name == "CenterPath")
            {
                pieceToMove.transform.position = pieceToMove.currentPathPoint.transform.position;
            }
            GameManager.gm.numberOfStepsToMove = 0;
            GameManager.gm.canPlayerMove = true;
            GameManager.gm.selfDice = false;
            GameManager.gm.transferDice = true;
            GameManager.gm.rollingDiceManager();
            if (movePlayerPieces != null)
            {
                StopCoroutine(movePlayerPieces);
                movePlayerPieces = null;
            }
            yield break;
        }
        
        // If the piece is not ready (in base) and we rolled a 6, bring it out
        if (!pieceToMove.isReady && GameManager.gm.numberOfStepsToMove == 6)
        {
            // Find the index of the piece in the player's pieces array
            int pieceIndex = -1;
            for (int i = 0; i < currentPlayerPieces.Length; i++)
            {
                if (currentPlayerPieces[i] == pieceToMove)
                {
                    pieceIndex = i;
                    break;
                }
            }
            
            if (pieceIndex != -1)
            {
                // Bring the piece out
                makePlayerReadyToMove(pieceIndex);
                yield break;
            }
        }
        
        if (GameManager.gm.ludoOnline != null)
        {
            if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0])
            {
                GameManager.gm.ludoOnline.bluePlayer.pieces = pieceToMove.gameObject.name;
            }
            else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1])
            {
                GameManager.gm.ludoOnline.redPlayer.pieces = pieceToMove.gameObject.name;
            }
            else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2])
            {
                GameManager.gm.ludoOnline.greenPlayer.pieces = pieceToMove.gameObject.name;
            }
            else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3])
            {
                GameManager.gm.ludoOnline.yellowPlayer.pieces = pieceToMove.gameObject.name;
            }
        }
        
        GameManager.gm.transferDice = false;
        yield return new WaitForSeconds(0.25f);
        int numberOfStepToMove = GameManager.gm.numberOfStepsToMove;
        int stepsToMove = GameManager.gm.numberOfStepsToMove;

        // Check if the move would exceed the path length (home position)
        if (pieceToMove.numberOfStepToAlreadyMoved + numberOfStepToMove > pathPointToMoveOn.Length)
        {
            GameManager.gm.canPlayerMove = true;
            GameManager.gm.selfDice = true;
            GameManager.gm.transferDice = false;
            if (movePlayerPieces != null)
            {
                StopCoroutine(movePlayerPieces);
                movePlayerPieces = null;
            }
            yield break;
        }

        for (int i = 1; i <= stepsToMove; i++)
        {
            int nextIndex = pieceToMove.numberOfStepToAlreadyMoved + i - 1;
            if (isPathPointAbleToMove(numberOfStepToMove, pieceToMove.numberOfStepToAlreadyMoved, pathPointToMoveOn))
            {
                GameManager.gm.pieceMovingClip.Play();
                Vector3 nextPosition = pathPointToMoveOn[nextIndex].transform.position;
                yield return StartCoroutine(MoveToPosition(pieceToMove.transform, nextPosition, GameManager.gm.stepMoveDuration));
            }
        }
        
        if (isPathPointAbleToMove(numberOfStepToMove, pieceToMove.numberOfStepToAlreadyMoved, pathPointToMoveOn))
        {
            pieceToMove.previusPathPoint.removePlayerPiece(pieceToMove);
            GameManager.gm.removePathPoint(pieceToMove.previusPathPoint);

            pieceToMove.numberOfStepToAlreadyMoved += numberOfStepToMove;
            pieceToMove.currentPathPoint = pathPointToMoveOn[pieceToMove.numberOfStepToAlreadyMoved - 1];
            
            bool capturedOpponent = pieceToMove.currentPathPoint.addPlayerPiece(pieceToMove);

            // Check if piece reached home (end of path)
            if (pieceToMove.numberOfStepToAlreadyMoved == pathPointToMoveOn.Length)
            {
                pieceToMove.isCompleted = true;
                pieceToMove.isReady = false;
                
                // Disable both Collider2D and Collider
                Collider2D collider2D = pieceToMove.GetComponent<Collider2D>();
                if (collider2D != null)
                {
                    collider2D.enabled = false;
                }
                Collider collider3D = pieceToMove.GetComponent<Collider>();
                if (collider3D != null)
                {
                    collider3D.enabled = false;
                }
                
                Debug.Log("Piece reached home and is now completed: " + pieceToMove.name);
                // Play home audio clip when piece reaches final position
                GameManager.gm.homeAudioClip.Play();
                
                // Update completion counter for the current player
                int playerIndex = -1;
                if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0]) // Blue
                {
                    GameManager.gm.blueCompletePlayer++;
                    playerIndex = 0;
                }
                else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1]) // Red
                {
                    GameManager.gm.redCompletePlayer++;
                    playerIndex = 1;
                }
                else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2]) // Green
                {
                    GameManager.gm.greenCompletePlayer++;
                    playerIndex = 2;
                }
                else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3]) // Yellow
                {
                    GameManager.gm.yellowCompletePlayer++;
                    playerIndex = 3;
                }
                
                if (playerIndex >= 0)
                {
                    // This will trigger the ranking system if all pieces are completed
                    GameManager.gm.IsPlayerCompleted(playerIndex);
                }
            }

            bool gotExtraTurn = capturedOpponent || pieceToMove.isCompleted || (GameManager.gm.numberOfStepsToMove == 6);

            if (gotExtraTurn)
            {
                GameManager.gm.selfDice = true;
                GameManager.gm.transferDice = false;
            }
            else
            {
                GameManager.gm.selfDice = false;
                GameManager.gm.transferDice = true;
            }
            
            GameManager.gm.addPathPoint(pieceToMove.currentPathPoint);
            pieceToMove.previusPathPoint = pieceToMove.currentPathPoint;
        }
        
        GameManager.gm.numberOfStepsToMove = 0;
        GameManager.gm.canPlayerMove = true;
        GameManager.gm.rollingDiceManager();
        if (movePlayerPieces != null)
        {
            StopCoroutine(movePlayerPieces);
            movePlayerPieces = null;
        }
    } 

    int CheckOutPlayer()
    {
        if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[0])
        {
            currentPlayerPieces = GameManager.gm.bluePlayerPieces;
            pathPointToMoveOn = pathMain.bluePath;
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[1])
        {
            currentPlayerPieces = GameManager.gm.redPlayerPieces;
            pathPointToMoveOn = pathMain.redPath;
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[2])
        {
            currentPlayerPieces = GameManager.gm.greenPlayerPieces;
            pathPointToMoveOn = pathMain.greenPath;
        }
        else if (GameManager.gm.RollingDice == GameManager.gm.manageRollingDice[3])
        {
            currentPlayerPieces = GameManager.gm.yellowPlayerPieces;
            pathPointToMoveOn = pathMain.yellowPath;
        }
        if (currentPlayerPieces == null) return -1;
        
        for (int i = 0; i < currentPlayerPieces.Length; i++)
        {
            if (currentPlayerPieces[i].isReady && isPathPointAbleToMove(GameManager.gm.numberOfStepsToMove, currentPlayerPieces[i].numberOfStepToAlreadyMoved, pathPointToMoveOn))
            {
                return i;
            }
        }
        return -1;
    }
    
    public void multiplayerControl()
    {
        if (GameManager.gm.ludoOnline == null || !GameManager.gm.ludoOnline.multiplayerMode) return;
        
        if (GameManager.gm.ludoOnline.selfColour == 0)
        {
            GameManager.gm.ludoOnline.bluePlayer.dice = GameManager.gm.numberOfStepsToMove;
            Backend.self.sendBlueDice();
        }
        else if (GameManager.gm.ludoOnline.selfColour == 1)
        {
            GameManager.gm.ludoOnline.redPlayer.dice = GameManager.gm.numberOfStepsToMove;
        }
        else if (GameManager.gm.ludoOnline.selfColour == 2)
        {
            GameManager.gm.ludoOnline.greenPlayer.dice = GameManager.gm.numberOfStepsToMove;
        }
        else if (GameManager.gm.ludoOnline.selfColour == 3)
        {
            GameManager.gm.ludoOnline.yellowPlayer.dice = GameManager.gm.numberOfStepsToMove;
        }
    }
    
    /// <summary>
    /// Goes back to the main menu panel when the back button is pressed
    /// </summary>
    public void OnBackButtonPressed()
    {
        // Find UIManager to access panels
        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            // If in practice mode and game is NOT over, deduct trophies as it's considered a loss
            if (GameManager.gm != null && GameManager.gm.practiceMode && !GameManager.gm.isGameOver)
            {
                // Random trophy deduction between 2-5
                int trophyDeduction = -UnityEngine.Random.Range(2, 6);
                ProgressDataManager.Instance.AddTrophies(trophyDeduction);
                Debug.Log($"[RollingDice] Quitting practice mode game in progress. Deducting {Mathf.Abs(trophyDeduction)} trophies.");
            }

            // Reset all game pieces and state before returning to main menu
            ResetAllGamePieces();
            ResetGameState();
            
            // Hide game panel and show main menu panel
            uiManager.gamePanel.SetActive(false);
            uiManager.mainPanel.SetActive(true);
        }
    }
    
    /// <summary>
    /// Restarts the current game with the same player configuration
    /// </summary>
    public void OnReplayButtonPressed()
    {
        // If in practice mode, we might want to re-bet
        if (GameManager.gm.practiceMode)
        {
            LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
            if (uiManager != null)
            {
                OnBackButtonPressed(); // Reset and go to menu
                uiManager.OpenPracticeModeBetSelection(); // Show bet selection again
                return;
            }
        }

        // Reset all game pieces and state
        ResetAllGamePieces();
        ResetGameState();
        
        // Reset the dice
        GameManager.gm.canDiceRoll = true;
        GameManager.gm.selfDice = true;
        GameManager.gm.transferDice = false;
        GameManager.gm.numberOfStepsToMove = 0;
        
        // Initialize dice to blue player
        GameManager.gm.InitializeDiceToBluePlayer();
        
        // Reset player ranks and hide game over panel
        GameManager.gm.ResetPlayerRanks();
    }
    
    /// <summary>
    /// Resets all player pieces to their starting positions
    /// </summary>
    public void ResetAllGamePieces()
    {
        // Get reference to UIManager to access player piece containers
        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        
        // Reset pieces for each player color based on current player count
        // For 2-player game, ensure Blue and Green are active
        if (GameManager.gm.totalPlayerCanPlay == 2)
        {
            ResetPlayerPieces(GameManager.gm.bluePlayerPieces, true, uiManager.bluePieces);
            ResetPlayerPieces(GameManager.gm.greenPlayerPieces, true, uiManager.greenPieces);
            ResetPlayerPieces(GameManager.gm.redPlayerPieces, false, uiManager.redPieces);
            ResetPlayerPieces(GameManager.gm.yellowPlayerPieces, false, uiManager.yellowPieces);
        }
        else
        {
            // For other player counts, use the original logic
            ResetPlayerPieces(GameManager.gm.bluePlayerPieces, GameManager.gm.totalPlayerCanPlay >= 1, uiManager.bluePieces);
            ResetPlayerPieces(GameManager.gm.redPlayerPieces, GameManager.gm.totalPlayerCanPlay >= 2, uiManager.redPieces);
            ResetPlayerPieces(GameManager.gm.greenPlayerPieces, GameManager.gm.totalPlayerCanPlay >= 3, uiManager.greenPieces);
            ResetPlayerPieces(GameManager.gm.yellowPlayerPieces, GameManager.gm.totalPlayerCanPlay >= 4, uiManager.yellowPieces);
        }
        
        // Reconfigure the board for the current player count
        uiManager.ConfigureBoardForPlayers(GameManager.gm.totalPlayerCanPlay);
    }
    
    /// <summary>
    /// Resets pieces for a specific player color
    /// </summary>
    /// <param name="playerPieces">Array of player pieces to reset</param>
    /// <param name="isActive">Whether this player is active in the current game</param>
    /// <param name="parentContainer">The parent container GameObject for these pieces</param>
    private void ResetPlayerPieces(PlayerPieces[] playerPieces, bool isActive, GameObject parentContainer)
    {
        if (playerPieces == null || parentContainer == null) return;
        
        // Make sure the parent container is active for proper positioning
        bool wasActive = parentContainer.activeSelf;
        if (!wasActive) parentContainer.SetActive(true);
        
        // Get reference to PathMain to access BasePath
        PathMain pathMain = FindObjectOfType<PathMain>();
        
        foreach (var piece in playerPieces)
        {
            if (piece == null) continue;
            
            // Reset piece state regardless of active status
            piece.isReady = false;
            piece.isCompleted = false;
            piece.numberOfStepToAlreadyMoved = 0;
            
            // Reset piece scale to normal size
            piece.transform.localScale = Vector3.one;
            
            // Re-enable both Collider2D and Collider
            Collider2D collider2D = piece.GetComponent<Collider2D>();
            if (collider2D != null)
            {
                collider2D.enabled = true;
            }
            Collider collider3D = piece.GetComponent<Collider>();
            if (collider3D != null)
            {
                collider3D.enabled = true;
            }
            
            bool positionSet = false;
            
            // Try to use GameManager's allPlayerBasePositions first (most accurate)
            if (piece.startPointIndex >= 0 && GameManager.gm != null && GameManager.gm.allPlayerBasePositions != null)
            {
                if (piece.startPointIndex < GameManager.gm.allPlayerBasePositions.Length)
                {
                    PathPoint basePoint = GameManager.gm.allPlayerBasePositions[piece.startPointIndex];
                    if (basePoint != null)
                    {
                        piece.transform.position = basePoint.transform.position;
                        piece.transform.rotation = basePoint.transform.rotation;
                        positionSet = true;
                    }
                }
            }
            
            // If position not set, try using PathMain.BasePath
            if (!positionSet && pathMain != null && pathMain.BasePath != null)
            {
                int baseIndex = -1;
                
                // Try using colorIndex and baseIndex
                if (piece.baseIndex >= 0 && piece.colorIndex >= 0)
                {
                    int candidate = piece.colorIndex * 4 + piece.baseIndex;
                    if (candidate >= 0 && candidate < pathMain.BasePath.Length)
                    {
                        baseIndex = candidate;
                    }
                }
                
                // If that didn't work, try finding by name
                if (baseIndex == -1)
                {
                    // Extract piece number from name (e.g., "Blue_Piece_1" -> 1)
                    string pieceName = piece.name;
                    int pieceNumber = -1;
                    
                    if (pieceName.Contains("Blue"))
                    {
                        pieceNumber = int.TryParse(pieceName.Replace("Blue_Piece_", ""), out int num) ? num - 1 : -1;
                        if (pieceNumber >= 0) baseIndex = pieceNumber;
                    }
                    else if (pieceName.Contains("Red"))
                    {
                        pieceNumber = int.TryParse(pieceName.Replace("Red_Piece_", ""), out int num) ? num - 1 : -1;
                        if (pieceNumber >= 0) baseIndex = 4 + pieceNumber;
                    }
                    else if (pieceName.Contains("Green"))
                    {
                        pieceNumber = int.TryParse(pieceName.Replace("Green_Piece_", ""), out int num) ? num - 1 : -1;
                        if (pieceNumber >= 0) baseIndex = 8 + pieceNumber;
                    }
                    else if (pieceName.Contains("Yellow"))
                    {
                        pieceNumber = int.TryParse(pieceName.Replace("Yellow_Piece_", ""), out int num) ? num - 1 : -1;
                        if (pieceNumber >= 0) baseIndex = 12 + pieceNumber;
                    }
                }
                
                // Set position if we found a valid base index
                if (baseIndex >= 0 && baseIndex < pathMain.BasePath.Length)
                {
                    piece.transform.position = pathMain.BasePath[baseIndex].transform.position;
                    positionSet = true;
                }
            }
            
            // Fallback to parent position if all else fails
            if (!positionSet)
            {
                Transform homePosition = piece.transform.parent;
                if (homePosition != null)
                {
                    piece.transform.position = homePosition.position;
                }
                else
                {
                    piece.transform.position = parentContainer.transform.position;
                }
            }
            
            // Clear path points
            if (piece.currentPathPoint != null)
            {
                piece.currentPathPoint.removePlayerPiece(piece);
                GameManager.gm.removePathPoint(piece.currentPathPoint);
            }
            
            piece.currentPathPoint = null;
            piece.previusPathPoint = null;
            
            // Set active state based on whether this player color is active in the game
            piece.gameObject.SetActive(isActive);
        }
        
        // Restore the parent container's active state if it wasn't active before
        if (!wasActive && !isActive) {
            parentContainer.SetActive(false);
        }
    }
    
    /// <summary>
    /// Resets the game state variables
    /// </summary>
    public void ResetGameState()
    {
        // Reset player counters
        GameManager.gm.blueOutPlayer = 0;
        GameManager.gm.redOutPlayer = 0;
        GameManager.gm.greenOutPlayer = 0;
        GameManager.gm.yellowOutPlayer = 0;
        
        // Reset completion counters
        GameManager.gm.blueCompletePlayer = 0;
        GameManager.gm.redCompletePlayer = 0;
        GameManager.gm.greenCompletePlayer = 0;
        GameManager.gm.yellowCompletePlayer = 0;
        
        // Reset player ranks
        GameManager.gm.ResetPlayerRanks();
        
        // Reset dice state
        GameManager.gm.totalSix = 0;
        noSixStreak = 0;

        // Reset dice roll and turn state
        GameManager.gm.canDiceRoll = true;
        GameManager.gm.selfDice = false;
        GameManager.gm.transferDice = false;
        GameManager.gm.canPlayerMove = true;
        GameManager.gm.numberOfStepsToMove = 0;
        GameManager.gm.isGameOver = false; // Add this line
        
        // Reset coroutines
        if (GameManager.gm.aiTurnCoroutine != null)
        {
            GameManager.gm.StopCoroutine(GameManager.gm.aiTurnCoroutine);
            GameManager.gm.aiTurnCoroutine = null;
        }
        
        // Reset RollingDice coroutines
        if (generateRandomNumber != null)
        {
            StopCoroutine(generateRandomNumber);
            generateRandomNumber = null;
        }
        
        if (movePlayerPieces != null)
        {
            StopCoroutine(movePlayerPieces);
            movePlayerPieces = null;
        }
    }
}
