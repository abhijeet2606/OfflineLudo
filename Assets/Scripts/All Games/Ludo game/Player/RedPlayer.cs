using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RedPlayer : PlayerPieces
{
    public RollingDice redRollingDice;

    void Start()
    {
        redRollingDice = GetComponentInParent<RedHome>().RollingDice;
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
                if (GameManager.gm.RollingDice == redRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.redOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.redPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == redRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.redPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.redPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.redPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Red");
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
                if (GameManager.gm.RollingDice == redRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.redOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.redPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == redRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.redPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.redPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.redPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Red");
                }
            }
        }
    }

    void Update()
    {
        
    }
}