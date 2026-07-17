using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BluePlayer : PlayerPieces
{
    public RollingDice blueRollingDice;

    void Start()
    {
        blueRollingDice = GetComponentInParent<BlueHome>().RollingDice;
    }

    private void OnMouseDown()
    {
        if (isCompleted)
        {
            return;
        }
        if (GameManager.gm.RollingDice != null && GameManager.gm.canPlayerMove)
        {
            if (!isReady)
            {
                if (GameManager.gm.RollingDice == blueRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.blueOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.bluePath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == blueRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.bluePath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.bluePath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.bluePlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Blue");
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
                if (GameManager.gm.RollingDice == blueRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.blueOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.bluePath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == blueRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.bluePath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.bluePath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.bluePlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Blue");
                }
            }
        }
    }

    void Update()
    {
        
    }
}