using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class YellowPlayer : PlayerPieces
{
    public RollingDice yellowRollingDice;

    void Start()
    {
        yellowRollingDice = GetComponentInParent<YellowHome>().RollingDice;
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
                if (GameManager.gm.RollingDice == yellowRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.yellowOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.yellowPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == yellowRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.yellowPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.yellowPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.yellowPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Yellow"); // Comment out until correct method is confirmed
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
                if (GameManager.gm.RollingDice == yellowRollingDice && GameManager.gm.numberOfStepsToMove == 6)
                {
                    GameManager.gm.yellowOutPlayer += 1;
                    makePlayerReadyToMove(pathMain.yellowPath);
                    GameManager.gm.numberOfStepsToMove = 0;
                    return;
                }
            }
            if (GameManager.gm.RollingDice == yellowRollingDice && isReady)
            {
                if (!isPathPointAbleableToMove(GameManager.gm.numberOfStepsToMove, numberOfStepToAlreadyMoved, pathMain.yellowPath))
                {
                    return;
                }
                GameManager.gm.canPlayerMove = false;
                moveSteps(pathMain.yellowPath);
                if (GameManager.gm.ludoOnline.multiplayerMode)
                {
                    GameManager.gm.ludoOnline.yellowPlayer.pieces = gameObject.name;
                    // Backend.self.sendPice("Yellow"); // Comment out until correct method is confirmed
                }
            }
        }
    }

    void Update()
    {
        
    }
}