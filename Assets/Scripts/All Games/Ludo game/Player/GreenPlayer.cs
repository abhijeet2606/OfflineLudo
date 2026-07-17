using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GreenPlayer : PlayerPieces
{
    public RollingDice greenRollingDice;

    void Start()
    {
        greenRollingDice = GetComponentInParent<GreenHome>().RollingDice;
    }

    private void OnMouseDown()
    {
        if (isCompleted)
        {
            return;
        }
        // Prevent user interaction with green pieces in practice mode
        if (GameManager.gm.practiceMode)
        {
            return; // Don't allow manual movement of green pieces in practice mode
        }
        
        if (GameManager.gm.RollingDice != null && GameManager.gm.canPlayerMove)
        {
            if (!isReady)
            {
                if (GameManager.gm.RollingDice == greenRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.greenOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.greenPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == greenRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.greenPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.greenPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.greenPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Green");
                }
            }
        }
    }

    public void selfClick()
    {
        if (isCompleted)
        {
            return;
        }
        if (GameManager.gm.RollingDice != null && GameManager.gm.canPlayerMove)
        {
            if (!isReady)
            {
                if (GameManager.gm.RollingDice == greenRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.greenOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.greenPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == greenRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.greenPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.greenPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.greenPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Green");
                }
            }
        }
    }

    void Update()
    {
        
    }
}