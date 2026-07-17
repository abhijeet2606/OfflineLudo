using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerPieces : MonoBehaviour
{
    public bool moveNow;
    public bool isReady;
    public int numberOfStepToMove;
    public int numberOfStepToAlreadyMoved;
    public PathMain pathMain;
    public Coroutine movePlayerPice;
    public PathPoint previusPathPoint;
    public PathPoint currentPathPoint;

    public int baseIndex = -1;
    public int colorIndex = -1;
    public int startPointIndex = -1;
    public bool isCompleted = false;

    private void Awake()
    {
        pathMain = FindObjectOfType<PathMain>();
    }
    
    void OnMouseDown()
    {
        // Immediately return if piece is already completed
        if (isCompleted)
        {
            return;
        }
        
        // Only allow interaction if it's the player's turn and they can move
        if (!GameManager.gm.canPlayerMove)
        {
            return;
        }
        
        // Get the current player's dice
        RollingDice currentDice = GameManager.gm.RollingDice;
        
        // Check if this piece belongs to the current player
        bool isCurrentPlayerPiece = false;
        
        if (currentDice == GameManager.gm.manageRollingDice[0] && this.name.Contains("Blue"))
            isCurrentPlayerPiece = true;
        else if (currentDice == GameManager.gm.manageRollingDice[1] && this.name.Contains("Red"))
            isCurrentPlayerPiece = true;
        else if (currentDice == GameManager.gm.manageRollingDice[2] && this.name.Contains("Green"))
            isCurrentPlayerPiece = true;
        else if (currentDice == GameManager.gm.manageRollingDice[3] && this.name.Contains("Yellow"))
            isCurrentPlayerPiece = true;
            
        if (!isCurrentPlayerPiece)
            return;
            
        // Piece sizes are already normalized after dice roll, no need to normalize here
            
        int diceNumber = GameManager.gm.numberOfStepsToMove;
        
        // Check if piece is already completed - if yes, do nothing
        if (isCompleted)
        {
            return;
        }
        
        // Case 1: Piece is not ready and a 6 was rolled
        if (!isReady && diceNumber == 6)
        {
            // Get the appropriate path for this piece
            PathPoint[] path = null;
            if (this.name.Contains("Blue")) path = pathMain.bluePath;
            else if (this.name.Contains("Red")) path = pathMain.redPath;
            else if (this.name.Contains("Green")) path = pathMain.greenPath;
            else if (this.name.Contains("Yellow")) path = pathMain.yellowPath;
            
            if (path != null)
            {
                // Make the piece ready to move
                makePlayerReadyToMove(path);
                
                // Reset all piece colors
                ResetAllPieceColors();
                
                // Disable player movement until next turn
                GameManager.gm.canPlayerMove = false;
            }
            // No need to restore scaling here as we're not normalizing in OnMouseDown anymore
        }
        // Case 2: Piece is ready and can move
        else if (isReady)
        {
            // Get the appropriate path for this piece
            PathPoint[] path = null;
            if (this.name.Contains("Blue")) path = pathMain.bluePath;
            else if (this.name.Contains("Red")) path = pathMain.redPath;
            else if (this.name.Contains("Green")) path = pathMain.greenPath;
            else if (this.name.Contains("Yellow")) path = pathMain.yellowPath;
            
            // Check if the piece can move with the current dice roll
            if (path != null && isPathPointAbleableToMove(diceNumber, numberOfStepToAlreadyMoved, path))
            {
                // Move the piece
                moveSteps(path);
                
                // Reset all piece colors
                ResetAllPieceColors();
                
                // Disable player movement until next turn
                GameManager.gm.canPlayerMove = false;
            }
            // No need to restore scaling here as we're not normalizing in OnMouseDown anymore
        }
    }
    
    // Helper method to reset all piece colors
    private void ResetAllPieceColors()
    {
        // Reset colors for all player pieces
        if (GameManager.gm.bluePlayerPieces != null)
            foreach (var piece in GameManager.gm.bluePlayerPieces) {
                SpriteRenderer renderer = piece.GetComponent<SpriteRenderer>();
                if (renderer != null)
                    renderer.color = Color.white;
            }
                
        if (GameManager.gm.redPlayerPieces != null)
            foreach (var piece in GameManager.gm.redPlayerPieces) {
                SpriteRenderer renderer = piece.GetComponent<SpriteRenderer>();
                if (renderer != null)
                    renderer.color = Color.white;
            }
                
        if (GameManager.gm.greenPlayerPieces != null)
            foreach (var piece in GameManager.gm.greenPlayerPieces) {
                SpriteRenderer renderer = piece.GetComponent<SpriteRenderer>();
                if (renderer != null)
                    renderer.color = Color.white;
            }
                
        if (GameManager.gm.yellowPlayerPieces != null)
            foreach (var piece in GameManager.gm.yellowPlayerPieces) {
                SpriteRenderer renderer = piece.GetComponent<SpriteRenderer>();
                if (renderer != null)
                    renderer.color = Color.white;
            }
    }

    void Start()
    {
        StartCoroutine(AssignBaseIndexCoroutine());
    }

    private IEnumerator AssignBaseIndexCoroutine()
    {
        yield return null;
        var gm = GameManager.gm;
        if (gm == null)
        {
            gm = FindObjectOfType<GameManager>();
            if (gm != null) GameManager.gm = gm;
        }
        if (gm == null) yield break;

        if (gm.bluePlayerPieces != null)
        {
            for (int i = 0; i < gm.bluePlayerPieces.Length; i++)
            {
                if (gm.bluePlayerPieces[i] == this)
                {
                    baseIndex = i;
                    colorIndex = 0;
                    startPointIndex = colorIndex * 4 + baseIndex;
                    yield break;
                }
            }
        }

        if (gm.redPlayerPieces != null)
        {
            for (int i = 0; i < gm.redPlayerPieces.Length; i++)
            {
                if (gm.redPlayerPieces[i] == this)
                {
                    baseIndex = i;
                    colorIndex = 1;
                    startPointIndex = colorIndex * 4 + baseIndex;
                    yield break;
                }
            }
        }

        if (gm.greenPlayerPieces != null)
        {
            for (int i = 0; i < gm.greenPlayerPieces.Length; i++)
            {
                if (gm.greenPlayerPieces[i] == this)
                {
                    baseIndex = i;
                    colorIndex = 2;
                    startPointIndex = colorIndex * 4 + baseIndex;
                    yield break;
                }
            }
        }

        if (gm.yellowPlayerPieces != null)
        {
            for (int i = 0; i < gm.yellowPlayerPieces.Length; i++)
            {
                if (gm.yellowPlayerPieces[i] == this)
                {
                    baseIndex = i;
                    colorIndex = 3;
                    startPointIndex = colorIndex * 4 + baseIndex;
                    yield break;
                }
            }
        }
    }

    public void makePlayerReadyToMove(PathPoint[] pathPointToMoveOn)
    {
        if (isCompleted)
        {
            return;
        }
        StartCoroutine(makePlayerReadyToMoveAnimated(pathPointToMoveOn));
    }

    IEnumerator makePlayerReadyToMoveAnimated(PathPoint[] pathPointToMoveOn)
    {
        if (isCompleted)
        {
            yield break;
        }
        isReady = true;
        Vector3 target = pathPointToMoveOn[0].transform.position;
        yield return StartCoroutine(MoveToPosition(transform, target, GameManager.gm.piecesOutDuration));

        numberOfStepToAlreadyMoved = 1;
        previusPathPoint = pathPointToMoveOn[0];
        currentPathPoint = pathPointToMoveOn[0];
        currentPathPoint.addPlayerPiece(this);
        currentPathPoint.ApplySortingOrderBase();
        GameManager.gm.addPathPoint(currentPathPoint);

        GameManager.gm.RollingDice.StartCoroutine(GameManager.gm.RollingDice.DelayedSelfDice());
        GameManager.gm.transferDice = false;
    }

    public void moveSteps(PathPoint[] pathPointToMoveOn)
    {
        // Restore original scaling of all pieces before moving
        if (currentPathPoint != null)
        {
            currentPathPoint.rescaleAndPositionAllPlayerPieces();
        }
        
        movePlayerPice = StartCoroutine(moveStep(pathPointToMoveOn));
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

    IEnumerator moveStep(PathPoint[] pathPointToMoveOn)
    {
        // Don't allow moving completed pieces
        if (isCompleted)
        {
            Debug.Log("Piece is already completed, cannot move: " + this.name);
            // Ensure the piece stays at the center path position
            if (currentPathPoint != null && currentPathPoint.name == "CenterPath")
            {
                transform.position = currentPathPoint.transform.position;
            }
            if (movePlayerPice != null)
            {
                StopCoroutine(movePlayerPice);
            }
            yield break;
        }
        
        GameManager.gm.transferDice = false;
        yield return new WaitForSeconds(0.25f);
        numberOfStepToMove = GameManager.gm.numberOfStepsToMove;
        int stepsToMove = GameManager.gm.numberOfStepsToMove;
        
        // Check if the move would exceed the path length (home position)
        if (numberOfStepToAlreadyMoved + numberOfStepToMove > pathPointToMoveOn.Length)
        {
            GameManager.gm.canPlayerMove = true;
            GameManager.gm.selfDice = true;
            GameManager.gm.transferDice = false;
            if (movePlayerPice != null)
            {
                StopCoroutine(movePlayerPice);
            }
            yield break;
        }
        
        // We don't normalize pieces during movement anymore, only after dice roll

        for (int i = 1; i <= stepsToMove; i++)
        {
            int nextIndex = numberOfStepToAlreadyMoved + i - 1;
            if (isPathPointAbleableToMove(stepsToMove, numberOfStepToAlreadyMoved, pathPointToMoveOn))
            {
                GameManager.gm.pieceMovingClip.Play();
                Vector3 nextPosition = pathPointToMoveOn[nextIndex].transform.position;
                
                // Get reference to the next path point
                PathPoint nextPathPoint = pathPointToMoveOn[nextIndex];
                
                // Use consistent movement animation for all players
                yield return StartCoroutine(MoveToPosition(transform, nextPosition, GameManager.gm.stepMoveDuration));
                
                // No need to restore scaling during movement
            }
        }
        
        if (isPathPointAbleableToMove(numberOfStepToMove, numberOfStepToAlreadyMoved, pathPointToMoveOn))
        {
            previusPathPoint.ApplySortingOrderBase();
            previusPathPoint.removePlayerPiece(this);
            GameManager.gm.removePathPoint(previusPathPoint);

            numberOfStepToAlreadyMoved += numberOfStepToMove;
            currentPathPoint = pathPointToMoveOn[numberOfStepToAlreadyMoved - 1];
            
            bool capturedOpponent = currentPathPoint.addPlayerPiece(this);
            currentPathPoint.ApplySortingOrderBase();

            // Check if piece reached home (end of path)
            if (numberOfStepToAlreadyMoved == pathPointToMoveOn.Length)
            {
                isCompleted = true;
                isReady = false;
                
                // Disable both Collider2D and Collider
                Collider2D collider2D = GetComponent<Collider2D>();
                if (collider2D != null)
                {
                    collider2D.enabled = false;
                }
                Collider collider3D = GetComponent<Collider>();
                if (collider3D != null)
                {
                    collider3D.enabled = false;
                }
                
                Debug.Log("Piece reached home in PlayerPieces.cs: " + this.name);
                
                // Track Reach Home Mission
                if (MissionProgressManager.Instance != null)
                {
                    MissionProgressManager.Instance.OnPawnReachedHome();
                }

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

            bool gotExtraTurn = capturedOpponent || isCompleted || (GameManager.gm.numberOfStepsToMove == 6);

            if (gotExtraTurn)
            {
                // Use the DelayedSelfDice coroutine from RollingDice to add a proper delay
                GameManager.gm.RollingDice.StartCoroutine(GameManager.gm.RollingDice.DelayedSelfDice());
                GameManager.gm.transferDice = false;
            }
            else
            {
                GameManager.gm.selfDice = false;
                GameManager.gm.transferDice = true;
            }
            
            GameManager.gm.addPathPoint(currentPathPoint);
            previusPathPoint = currentPathPoint;
        }
        
        GameManager.gm.numberOfStepsToMove = 0;

        GameManager.gm.canPlayerMove = true;
        GameManager.gm.rollingDiceManager();
        if (movePlayerPice != null)
        {
            StopCoroutine(movePlayerPice);
        }
        
        // After moving, if the destination has multiple pieces, rescale them according to the PathPoint's rescaling logic
        if (currentPathPoint != null && currentPathPoint.playerPiecesList.Count > 1)
        {
            // Use the PathPoint's built-in rescaling method
            currentPathPoint.rescaleAndPositionAllPlayerPieces();
        }
    }

    public bool isPathPointAbleableToMove(int numberOfStepToMove, int numberOfStepToAlreadyMove, PathPoint[] pathPointToMove)
    {
        if (numberOfStepToMove == 0)
        {
            return false;
        }
        int leftNumberOfPath = pathPointToMove.Length - numberOfStepToAlreadyMoved;

        return leftNumberOfPath >= numberOfStepToMove;
    }
}
