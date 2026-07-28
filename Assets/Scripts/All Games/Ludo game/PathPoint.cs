using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PathPoint : MonoBehaviour
{
    public PathMain pathMain;
    public List<PlayerPieces> playerPiecesList = new List<PlayerPieces>();
    public PathPoint[] pathPointToMoveOn;
    
    void Start()
    {
        pathMain = GetComponentInParent<PathMain>();
    }

    public bool addPlayerPiece(PlayerPieces playerPiece)
    {
        if(this.name == "CenterPath") { 
            // First remove from previous path point if any
            if (playerPiece.previusPathPoint != null) {
                playerPiece.previusPathPoint.removePlayerPiece(playerPiece);
            }
            
            // Mark as completed
            playerPiece.isCompleted = true;
            
            // Store the current position as the final position for this piece
            playerPiece.transform.position = this.transform.position;
            
            // Add to the list to ensure it stays in this position
            if (!playerPiecesList.Contains(playerPiece)) {
                playerPiecesList.Add(playerPiece);
            }
            
            // Update path references
            playerPiece.previusPathPoint = null;
            playerPiece.currentPathPoint = this;
            
            return false; 
        }
        
        bool capturedOpponent = false;
        
        if (!IsSafeZone() && playerPiecesList.Count == 1)
        {
            string prevPlayerPieceName = playerPiecesList[0].name;
            string currentPlayerPieceName = playerPiece.name;
            currentPlayerPieceName = currentPlayerPieceName.Substring(0, currentPlayerPieceName.Length - 4);
            
            if (!prevPlayerPieceName.Contains(currentPlayerPieceName))
            {
                PlayerPieces pieceToRevert = playerPiecesList[0];
                pieceToRevert.isReady = false;
                pieceToRevert.isCompleted = false;

                PathPoint[] pathForRevert = null;
                if (pieceToRevert.name.Contains("Blue")) { pathForRevert = pathMain.bluePath; }
                else if (pieceToRevert.name.Contains("Red")) { pathForRevert = pathMain.redPath; }
                else if (pieceToRevert.name.Contains("Green")) { pathForRevert = pathMain.greenPath; }
                else if (pieceToRevert.name.Contains("Yellow")) { pathForRevert = pathMain.yellowPath; }

                StartCoroutine(revertOnStart(pieceToRevert, pathForRevert));

                pieceToRevert.numberOfStepToAlreadyMoved = 0;
                removePlayerPiece(pieceToRevert);
                capturedOpponent = true;
                
                // Track Pawn Captured Mission
                if (MissionProgressManager.Instance != null)
                {
                    MissionProgressManager.Instance.OnPawnCaptured();
                }

                // Analytics: Track token kill
                if (GameAnalyticsManager.Instance != null)
                {
                    string killerColor = "unknown";
                    if (playerPiece.name.Contains("Blue")) killerColor = "blue";
                    else if (playerPiece.name.Contains("Red")) killerColor = "red";
                    else if (playerPiece.name.Contains("Green")) killerColor = "green";
                    else if (playerPiece.name.Contains("Yellow")) killerColor = "yellow";
                    bool isBot = !playerPiece.name.Contains("Blue"); // Blue is human player
                    GameAnalyticsManager.Instance.TrackLudoAction("token_kill", killerColor, 0, isBot);
                }

                // Play capturing sound
                GameManager.gm.capturingClip.Play();
            }
        }

        addPlayer(playerPiece);
        ApplySortingOrderBase();
        
        if (IsSafeZone())
        {
            GameManager.gm.safezoneClip.Play();

            // Analytics: Track safe zone reached
            if (GameAnalyticsManager.Instance != null)
            {
                string color = "unknown";
                if (playerPiece.name.Contains("Blue")) color = "blue";
                else if (playerPiece.name.Contains("Red")) color = "red";
                else if (playerPiece.name.Contains("Green")) color = "green";
                else if (playerPiece.name.Contains("Yellow")) color = "yellow";
                bool isBot = !playerPiece.name.Contains("Blue");
                GameAnalyticsManager.Instance.TrackLudoAction("safe_zone", color, 0, isBot);
            }
        }
        
        return capturedOpponent;
    }

    public bool IsSafeZone()
    {
        return this.CompareTag("SafeZone") || 
               this.name == "PathPoint" || this.name == "PathPoint (8)" || this.name == "PathPoint (13)" ||
               this.name == "PathPoint (21)" || this.name == "PathPoint (26)" || this.name == "PathPoint (34)" ||
               this.name == "PathPoint (39)" || this.name == "PathPoint (47)";
    }

    public void addPlayer(PlayerPieces playerPiece)
    {
        playerPiecesList.Add(playerPiece);
        rescaleAndPositionAllPlayerPieces();
    }

    public void removePlayerPiece(PlayerPieces playerPiece)
    {
        if(playerPiecesList.Contains(playerPiece))
        {
            playerPiecesList.Remove(playerPiece);
            rescaleAndPositionAllPlayerPieces();
            ApplySortingOrderBase();
        }
    }

    public void rescaleAndPositionAllPlayerPieces()
    {
        int piecesCount = playerPiecesList.Count;
        bool isOdd = (piecesCount % 2) != 0;

        int extent = piecesCount / 2;
        int counter = 0;
        
        // Shuffle pieces based on current player's turn
        // Move current player's pieces to the end of the list so they appear on top
        if (GameManager.gm != null && piecesCount > 1)
        {
            string currentPlayerColor = "";
            if (GameManager.gm.selfDice)
            {
                // Determine current player color based on GameManager's current player index
                switch (GameManager.gm.currentPlayerIndex)
                {
                    case 0: currentPlayerColor = "Blue"; break;
                    case 1: currentPlayerColor = "Red"; break;
                    case 2: currentPlayerColor = "Green"; break;
                    case 3: currentPlayerColor = "Yellow"; break;
                }
                
                if (!string.IsNullOrEmpty(currentPlayerColor))
                {
                    // Sort the list to bring current player's pieces to the end (top)
                    playerPiecesList.Sort((a, b) => {
                        bool aIsCurrentPlayer = a.name.Contains(currentPlayerColor);
                        bool bIsCurrentPlayer = b.name.Contains(currentPlayerColor);
                        
                        if (aIsCurrentPlayer && !bIsCurrentPlayer) return 1; // a is current player, move to end
                        if (!aIsCurrentPlayer && bIsCurrentPlayer) return -1; // b is current player, move to end
                        return 0; // keep original order
                    });
                }
            }
        }

        if(isOdd)
        {
            for(int i = -extent; i <= extent; i++)
            {
                playerPiecesList[counter].transform.localScale = new Vector3(pathMain.scale[piecesCount - 1], pathMain.scale[piecesCount - 1], 1f);
                playerPiecesList[counter].transform.position = new Vector3(transform.position.x + (i * pathMain.positionDiffrence[piecesCount - 1]), transform.position.y, transform.position.z);
                playerPiecesList[counter].transform.position = new Vector3(transform.position.x, transform.position.y , transform.position.z + (i * pathMain.positionDiffrence[piecesCount - 1]));
                counter++;
            }
        }
        else
        {
            for (int i = -extent; i < extent; i++)
            {
                playerPiecesList[counter].transform.localScale = new Vector3(pathMain.scale[piecesCount - 1], pathMain.scale[piecesCount - 1], 1f);
                playerPiecesList[counter].transform.position = new Vector3(transform.position.x + (i * pathMain.positionDiffrence[piecesCount - 1]), transform.position.y, transform.position.z);
                playerPiecesList[counter].transform.position = new Vector3(transform.position.x , transform.position.y , transform.position.z + (i * pathMain.positionDiffrence[piecesCount - 1]));
                counter++;
            }
        }
        
        for (int i = 0; i < playerPiecesList.Count; i++)
        {
            var tr = playerPiecesList[i].transform;
            if (tr.childCount > 0)
            {
                var child0 = tr.GetChild(0);
                var srs = child0.GetComponentsInChildren<SpriteRenderer>(true);
                for (int j = 0; j < srs.Length; j++)
                {
                    srs[j].sortingOrder = 1 + i;
                }
            }
            if (tr.childCount > 1)
            {
                var child1 = tr.GetChild(1);
                var srs1 = child1.GetComponentsInChildren<SpriteRenderer>(true);
                for (int j = 0; j < srs1.Length; j++)
                {
                    srs1[j].sortingOrder = 0;
                }
            }
        }
    }

    public void ApplySortingOrderBase()
    {
        if (playerPiecesList.Count == 0) return;
        for (int i = 0; i < playerPiecesList.Count; i++)
        {
            var tr = playerPiecesList[i].transform;
            if (tr.childCount > 1)
            {
                var child1 = tr.GetChild(1);
                var srs1 = child1.GetComponentsInChildren<SpriteRenderer>(true);
                for (int j = 0; j < srs1.Length; j++)
                {
                    srs1[j].sortingOrder = 0;
                }
            }
        }
    }

    IEnumerator revertOnStart(PlayerPieces playerPiece, PathPoint[] pathToRevertOn)
    {
        // Reset completion status when reverting to base
        playerPiece.isCompleted = false;
        
        if (playerPiece.name.Contains("Blue")) { GameManager.gm.blueOutPlayer -= 1; }
        else if (playerPiece.name.Contains("Red")) { GameManager.gm.redOutPlayer -= 1; }
        else if (playerPiece.name.Contains("Green")) { GameManager.gm.greenOutPlayer -= 1; }
        else if (playerPiece.name.Contains("Yellow")) { GameManager.gm.yellowOutPlayer -= 1; }

        if (pathToRevertOn == null || pathToRevertOn.Length == 0)
        {
            int fallback = basePointPosition(playerPiece.name);
            if (pathMain != null && pathMain.BasePath != null && fallback >= 0 && fallback < pathMain.BasePath.Length)
            {
                playerPiece.transform.position = pathMain.BasePath[fallback].transform.position;
                playerPiece.numberOfStepToAlreadyMoved = 0;
                playerPiece.previusPathPoint = null;
                playerPiece.currentPathPoint = null;
            }
            yield break;
        }

        int startIndex = playerPiece.numberOfStepToAlreadyMoved;
        if (startIndex >= pathToRevertOn.Length) startIndex = pathToRevertOn.Length - 1;
        if (startIndex < 0) startIndex = 0;

        for (int i = startIndex; i >= 0; i--)
        {
            playerPiece.transform.position = pathToRevertOn[i].transform.position;
            yield return new WaitForSeconds(0.02f);
        }

        bool placedByAllPlayerBase = false;
        if (playerPiece.startPointIndex >= 0 && GameManager.gm != null && GameManager.gm.allPlayerBasePositions != null)
        {
            if (playerPiece.startPointIndex < GameManager.gm.allPlayerBasePositions.Length)
            {
                PathPoint bp = GameManager.gm.allPlayerBasePositions[playerPiece.startPointIndex];
                if (bp != null)
                {
                    playerPiece.transform.position = bp.transform.position;
                    playerPiece.transform.rotation = bp.transform.rotation;
                    placedByAllPlayerBase = true;
                }
            }
        }

        if (!placedByAllPlayerBase)
        {
            int finalBaseIdx = -1;
            if (playerPiece.baseIndex >= 0 && playerPiece.colorIndex >= 0 && pathMain != null && pathMain.BasePath != null)
            {
                int candidate = playerPiece.colorIndex * 4 + playerPiece.baseIndex;
                if (candidate >= 0 && candidate < pathMain.BasePath.Length)
                {
                    finalBaseIdx = candidate;
                }
            }

            if (finalBaseIdx == -1)
            {
                int byName = basePointPosition(playerPiece.name);
                if (pathMain != null && pathMain.BasePath != null && byName >= 0 && byName < pathMain.BasePath.Length)
                {
                    finalBaseIdx = byName;
                }
                else
                {
                    string colorStr = "";
                    if (playerPiece.name.Contains("Blue")) colorStr = "Blue";
                    else if (playerPiece.name.Contains("Red")) colorStr = "Red";
                    else if (playerPiece.name.Contains("Green")) colorStr = "Green";
                    else if (playerPiece.name.Contains("Yellow")) colorStr = "Yellow";

                    if (!string.IsNullOrEmpty(colorStr) && pathMain != null && pathMain.BasePath != null)
                    {
                        for (int j = 0; j < pathMain.BasePath.Length; j++)
                        {
                            if (pathMain.BasePath[j].name.Contains(colorStr))
                            {
                                finalBaseIdx = j;
                                break;
                            }
                        }
                    }
                }
            }

            if (pathMain != null && pathMain.BasePath != null && pathMain.BasePath.Length > 0)
            {
                if (finalBaseIdx >= 0 && finalBaseIdx < pathMain.BasePath.Length)
                {
                    playerPiece.transform.position = pathMain.BasePath[finalBaseIdx].transform.position;
                }
                else
                {
                    playerPiece.transform.position = pathMain.BasePath[0].transform.position;
                }
            }
        }

        playerPiece.numberOfStepToAlreadyMoved = 0;
        playerPiece.previusPathPoint = null;
        playerPiece.currentPathPoint = null;
    }

    int basePointPosition(string name)
    {
        for (int i = 0; i < pathMain.BasePath.Length; i++)
        {
            if (pathMain.BasePath[i].name.Contains(name.Substring(0, name.Length - 4)))
            {
                return i;
            }
        }
        return -1;
    }

    void completed(PlayerPieces playerPiece)
    {
        // Mark the piece as completed
        playerPiece.isCompleted = true;
        
        // Set the current path point for the piece
        playerPiece.currentPathPoint = this;
        
        // Update game manager counters
        if (playerPiece.name.Contains("Blue")) { GameManager.gm.blueCompletePlayer += 1; GameManager.gm.blueOutPlayer -= 1; if (GameManager.gm.blueCompletePlayer == 4) { showCelebration(); } }
        else if (playerPiece.name.Contains("Red")) { GameManager.gm.redCompletePlayer += 1; GameManager.gm.redOutPlayer -= 1; if (GameManager.gm.redCompletePlayer == 4) { showCelebration();} }
        else if (playerPiece.name.Contains("Green")) { GameManager.gm.greenCompletePlayer += 1; GameManager.gm.greenOutPlayer -= 1; if (GameManager.gm.greenCompletePlayer == 4) { showCelebration();} }
        else if (playerPiece.name.Contains("Yellow")) { GameManager.gm.yellowCompletePlayer += 1; GameManager.gm.yellowOutPlayer -= 1; if (GameManager.gm.yellowCompletePlayer == 4) { showCelebration();} }
        
        Debug.Log("Piece completed: " + playerPiece.name);
    }

    void showCelebration()
    {

    }
}
