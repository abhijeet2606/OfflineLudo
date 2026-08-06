using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Colour-agnostic move-selection and threat/capture analysis, shared by the AI bot
// (GameManager.AutomatedAIBotTurn) and the dice-bias logic (RollingDice.rolling).
//
// Distance between any two pieces - regardless of colour - is measured along
// PathMain.commonPath, the single 52-square shared ring every colour's path is a
// rotated slice of (see PathMain.bluePath/redPath/greenPath/yellowPath, which all
// reference the same PathPoint objects for their shared squares). A piece that has
// already turned off into its own private home stretch has no commonPath index and
// is therefore correctly treated as unreachable by opponents.
public static class LudoBotAI
{
    private const int CommonRingLength = 52;
    private const int MaxDiceValue = 6;

    // ── Difficulty ────────────────────────────────────────────────
    public enum BotDifficulty { Easy, Medium, Hard }

    public class BotMoveDecision
    {
        public PlayerPieces PieceToMove;
        public int ReleaseBaseIndex = -1; // index into ownPieces to bring out of base, or -1
    }

    // ---- Shared-ring position helpers ----------------------------------------------

    public static int GetCommonRingIndex(PathMain pathMain, PlayerPieces piece)
    {
        if (piece == null || !piece.isReady || piece.isCompleted) return -1;
        return GetCommonRingIndex(pathMain, piece.currentPathPoint);
    }

    public static int GetCommonRingIndex(PathMain pathMain, PathPoint point)
    {
        if (pathMain == null || pathMain.commonPath == null || point == null) return -1;
        for (int i = 0; i < pathMain.commonPath.Length; i++)
        {
            if (pathMain.commonPath[i] == point) return i;
        }
        return -1;
    }

    // Dice value `fromRingIndex` would need to land exactly on `toRingIndex`, or -1 if
    // that's not reachable with a single roll (out of 1-6 range, or either isn't on the ring).
    private static int GetStepsToReach(int fromRingIndex, int toRingIndex)
    {
        if (fromRingIndex < 0 || toRingIndex < 0) return -1;
        int diff = (toRingIndex - fromRingIndex + CommonRingLength) % CommonRingLength;
        return (diff >= 1 && diff <= MaxDiceValue) ? diff : -1;
    }

    public static List<PlayerPieces> GetOpponentPieces(GameManager gm, PlayerPieces[] ownPieces)
    {
        var result = new List<PlayerPieces>();
        PlayerPieces[][] allColours = { gm.bluePlayerPieces, gm.redPlayerPieces, gm.greenPlayerPieces, gm.yellowPlayerPieces };
        foreach (var colourPieces in allColours)
        {
            if (colourPieces == null || colourPieces == ownPieces) continue;
            foreach (var piece in colourPieces)
            {
                // Inactive colours (e.g. Red/Yellow in a 2-player game) never threaten anyone.
                if (piece != null && piece.gameObject.activeInHierarchy && piece.isReady && !piece.isCompleted)
                {
                    result.Add(piece);
                }
            }
        }
        return result;
    }

    // ---- Move selection (used by the bot after a roll) ------------------------------

    // Priority order: escape a piece under threat > capture an opponent > secure a piece
    // on a safe square > bring a new piece out of base on a 6 > otherwise advance whichever
    // movable piece has made the most progress.
    // Route by difficulty ─────────────────────────────────────────
    public static BotMoveDecision DecideMove(GameManager gm, PathMain pathMain,
        PlayerPieces[] ownPieces, PathPoint[] ownPath, int diceValue,
        BotDifficulty difficulty = BotDifficulty.Medium)
    {
        var decision = new BotMoveDecision();
        if (ownPieces == null || ownPath == null || diceValue <= 0) return decision;
        switch (difficulty)
        {
            case BotDifficulty.Easy: return DecideMoveEasy(gm, pathMain, ownPieces, ownPath, diceValue);
            case BotDifficulty.Hard: return DecideMoveHard(gm, pathMain, ownPieces, ownPath, diceValue);
            default:                 return DecideMoveMedium(gm, pathMain, ownPieces, ownPath, diceValue);
        }
    }

    // EASY: passive, random fallback ─────────────────────────────
    private static BotMoveDecision DecideMoveEasy(GameManager gm, PathMain pathMain,
        PlayerPieces[] ownPieces, PathPoint[] ownPath, int diceValue)
    {
        var decision  = new BotMoveDecision();
        var opponents = GetOpponentPieces(gm, ownPieces);
        var movable   = BuildMovableList(gm, ownPieces, ownPath, diceValue);

        if (Random.value < 0.5f) // 50% chance to even try escaping
        {
            var escape = FindEscapeMove(pathMain, ownPath, movable, opponents, diceValue);
            if (escape != null) { decision.PieceToMove = escape; return decision; }
        }

        if (diceValue == 6 && Random.value < 0.6f) // 60% chance to release on 6
            for (int i = 0; i < ownPieces.Length; i++)
                if (ownPieces[i] != null && !ownPieces[i].isReady && !ownPieces[i].isCompleted)
                { decision.ReleaseBaseIndex = i; return decision; }

        if (movable.Count > 0)
            decision.PieceToMove = movable[Random.Range(0, movable.Count)]; // random fallback
        return decision;
    }

    // MEDIUM: original smart logic (unchanged) ───────────────────
    private static BotMoveDecision DecideMoveMedium(GameManager gm, PathMain pathMain,
        PlayerPieces[] ownPieces, PathPoint[] ownPath, int diceValue)
    {
        var decision  = new BotMoveDecision();
        var opponents = GetOpponentPieces(gm, ownPieces);
        var movable   = BuildMovableList(gm, ownPieces, ownPath, diceValue);

        var escape  = FindEscapeMove(pathMain, ownPath, movable, opponents, diceValue);
        if (escape  != null) { decision.PieceToMove = escape;  return decision; }

        var capture = FindCaptureMove(ownPath, movable, opponents, diceValue);
        if (capture != null) { decision.PieceToMove = capture; return decision; }

        var secure  = FindSecureMove(ownPath, movable, diceValue);
        if (secure  != null) { decision.PieceToMove = secure;  return decision; }

        if (diceValue == 6)
            for (int i = 0; i < ownPieces.Length; i++)
                if (ownPieces[i] != null && !ownPieces[i].isReady && !ownPieces[i].isCompleted)
                { decision.ReleaseBaseIndex = i; return decision; }

        if (movable.Count > 0)
        {
            movable.Sort((a, b) => b.numberOfStepToAlreadyMoved.CompareTo(a.numberOfStepToAlreadyMoved));
            decision.PieceToMove = movable[0];
        }
        return decision;
    }

    // HARD: kill-first, release on 6 to kill intruders ──────────
    private static BotMoveDecision DecideMoveHard(GameManager gm, PathMain pathMain,
        PlayerPieces[] ownPieces, PathPoint[] ownPath, int diceValue)
    {
        var decision  = new BotMoveDecision();
        var opponents = GetOpponentPieces(gm, ownPieces);
        var movable   = BuildMovableList(gm, ownPieces, ownPath, diceValue);

        // 1. Kill — 100% committed if any opponent is exactly reachable
        var capture = FindCaptureMove(ownPath, movable, opponents, diceValue);
        if (capture != null) { decision.PieceToMove = capture; return decision; }

        // 2. Always release on 6 to threaten intruders near base
        if (diceValue == 6)
            for (int i = 0; i < ownPieces.Length; i++)
                if (ownPieces[i] != null && !ownPieces[i].isReady && !ownPieces[i].isCompleted)
                { decision.ReleaseBaseIndex = i; return decision; }

        // 3. Escape only if 1 step from death
        var urgentEscape = FindUrgentEscape(pathMain, ownPath, movable, opponents, diceValue, maxOpponentSteps: 1);
        if (urgentEscape != null) { decision.PieceToMove = urgentEscape; return decision; }

        // 4. Secure on safe zone
        var secure = FindSecureMove(ownPath, movable, diceValue);
        if (secure != null) { decision.PieceToMove = secure; return decision; }

        // 5. Advance most-progressed piece
        if (movable.Count > 0)
        {
            movable.Sort((a, b) => b.numberOfStepToAlreadyMoved.CompareTo(a.numberOfStepToAlreadyMoved));
            decision.PieceToMove = movable[0];
        }
        return decision;
    }

    // Shared movable-list builder ────────────────────────────────
    private static List<PlayerPieces> BuildMovableList(GameManager gm,
        PlayerPieces[] ownPieces, PathPoint[] ownPath, int diceValue)
    {
        var list = new List<PlayerPieces>();
        foreach (var piece in ownPieces)
            if (piece != null && piece.isReady && !piece.isCompleted &&
                gm.isPathPointAbleToMove(diceValue, piece.numberOfStepToAlreadyMoved, ownPath) &&
                piece.numberOfStepToAlreadyMoved + diceValue <= ownPath.Length)
                list.Add(piece);
        return list;
    }

    // Hard-only: escape only when an opponent is within maxOpponentSteps
    private static PlayerPieces FindUrgentEscape(PathMain pathMain, PathPoint[] ownPath,
        List<PlayerPieces> movable, List<PlayerPieces> opponents, int diceValue, int maxOpponentSteps)
    {
        if (opponents.Count == 0) return null;
        foreach (var piece in movable)
        {
            int myRing = GetCommonRingIndex(pathMain, piece);
            if (myRing < 0) continue;
            bool danger = opponents.Any(opp => {
                int s = GetStepsToReach(GetCommonRingIndex(pathMain, opp), myRing);
                return s > 0 && s <= maxOpponentSteps;
            });
            if (!danger) continue;
            int destIndex = piece.numberOfStepToAlreadyMoved + diceValue - 1;
            if (destIndex < 0 || destIndex >= ownPath.Length) continue;
            PathPoint dest = ownPath[destIndex];
            bool safe = dest.IsSafeZone();
            if (!safe) { int dr = GetCommonRingIndex(pathMain, dest); safe = dr >= 0 && opponents.All(o => GetStepsToReach(GetCommonRingIndex(pathMain, o), dr) < 0); }
            if (safe) return piece;
        }
        return null;
    }

    // A movable piece is "under threat" if some opponent piece is within a single roll
    // (1-6) of it on the shared ring. Among threatened pieces, prefer escaping whichever
    // is most urgently threatened (opponent needs the fewest steps), and only count it as
    // an escape if this roll actually lands it on a safe square or otherwise out of every
    // current threat's range.
    private static PlayerPieces FindEscapeMove(PathMain pathMain, PathPoint[] ownPath, List<PlayerPieces> movable, List<PlayerPieces> opponents, int diceValue)
    {
        if (opponents.Count == 0) return null;

        PlayerPieces best = null;
        int bestUrgency = int.MaxValue;

        foreach (var piece in movable)
        {
            int myRing = GetCommonRingIndex(pathMain, piece);
            if (myRing < 0) continue;

            int urgency = int.MaxValue;
            foreach (var opp in opponents)
            {
                int steps = GetStepsToReach(GetCommonRingIndex(pathMain, opp), myRing);
                if (steps > 0 && steps < urgency) urgency = steps;
            }
            if (urgency == int.MaxValue) continue; // not currently threatened

            int destIndex = piece.numberOfStepToAlreadyMoved + diceValue - 1;
            if (destIndex < 0 || destIndex >= ownPath.Length) continue;
            PathPoint destPoint = ownPath[destIndex];

            bool safeAfterMove = destPoint.IsSafeZone();
            if (!safeAfterMove)
            {
                int destRing = GetCommonRingIndex(pathMain, destPoint);
                safeAfterMove = destRing >= 0 && opponents.All(opp => GetStepsToReach(GetCommonRingIndex(pathMain, opp), destRing) < 0);
            }

            if (safeAfterMove && urgency < bestUrgency)
            {
                bestUrgency = urgency;
                best = piece;
            }
        }

        return best;
    }

    // Among movable pieces whose roll lands exactly on a single opponent piece (capture
    // is impossible on a safe square or a stacked square), prefer capturing whichever
    // opponent piece has advanced the furthest.
    private static PlayerPieces FindCaptureMove(PathPoint[] ownPath, List<PlayerPieces> movable, List<PlayerPieces> opponents, int diceValue)
    {
        PlayerPieces best = null;
        int bestOpponentProgress = -1;

        foreach (var piece in movable)
        {
            int destIndex = piece.numberOfStepToAlreadyMoved + diceValue - 1;
            if (destIndex < 0 || destIndex >= ownPath.Length) continue;

            PathPoint destPoint = ownPath[destIndex];
            if (destPoint.IsSafeZone() || destPoint.playerPiecesList.Count != 1) continue;

            var occupant = destPoint.playerPiecesList[0];
            if (occupant == null || !opponents.Contains(occupant)) continue;

            if (occupant.numberOfStepToAlreadyMoved > bestOpponentProgress)
            {
                bestOpponentProgress = occupant.numberOfStepToAlreadyMoved;
                best = piece;
            }
        }

        return best;
    }

    private static PlayerPieces FindSecureMove(PathPoint[] ownPath, List<PlayerPieces> movable, int diceValue)
    {
        foreach (var piece in movable)
        {
            int destIndex = piece.numberOfStepToAlreadyMoved + diceValue - 1;
            if (destIndex < 0 || destIndex >= ownPath.Length) continue;
            if (ownPath[destIndex].IsSafeZone()) return piece;
        }
        return null;
    }

    // ---- Dice bias (used before a roll is generated) --------------------------------

    // The dice value that, if rolled, would let the current player either escape a
    // threatened piece or capture an opponent piece this turn - the "needed" number the
    // caller should bias toward. Returns -1 if no such number exists. Escape need always
    // outranks capture need, matching DecideMove's own priority order.
    public static int GetPreferredDiceValue(GameManager gm, PathMain pathMain,
        PlayerPieces[] ownPieces, PathPoint[] ownPath,
        BotDifficulty difficulty = BotDifficulty.Medium)
    {
        if (ownPieces == null || ownPath == null) return -1;

        // Easy: no dice bias at all
        if (difficulty == BotDifficulty.Easy) return -1;

        var opponents = GetOpponentPieces(gm, ownPieces);
        if (opponents.Count == 0) return -1;

        // Hard: bias 6 when opponent is near bot's base and bot has pieces in base
        if (difficulty == BotDifficulty.Hard)
        {
            bool botHasPiecesInBase = ownPieces.Any(p => p != null && !p.isReady && !p.isCompleted);
            if (botHasPiecesInBase)
            {
                foreach (var opp in opponents)
                {
                    int oppRing = GetCommonRingIndex(pathMain, opp);
                    if (oppRing < 0) continue;
                    for (int step = 0; step < Mathf.Min(6, ownPath.Length); step++)
                    {
                        int pr = GetCommonRingIndex(pathMain, ownPath[step]);
                        if (pr >= 0 && GetStepsToReach(oppRing, pr) > 0) return 6;
                    }
                }
            }
            // Hard: then try capture roll before escape
            foreach (var piece in ownPieces)
            {
                if (piece == null || !piece.isReady || piece.isCompleted) continue;
                int myRing = GetCommonRingIndex(pathMain, piece);
                if (myRing < 0) continue;
                foreach (var opp in opponents)
                {
                    int steps = GetStepsToReach(myRing, GetCommonRingIndex(pathMain, opp));
                    if (steps <= 0) continue;
                    int di = piece.numberOfStepToAlreadyMoved + steps - 1;
                    if (di < 0 || di >= ownPath.Length || ownPath[di].IsSafeZone()) continue;
                    return steps;
                }
            }
        }


        int bestEscapeRoll = -1;
        int bestEscapeUrgency = int.MaxValue;

        foreach (var piece in ownPieces)
        {
            if (piece == null || !piece.isReady || piece.isCompleted) continue;
            int myRing = GetCommonRingIndex(pathMain, piece);
            if (myRing < 0) continue;

            int urgency = int.MaxValue;
            foreach (var opp in opponents)
            {
                int steps = GetStepsToReach(GetCommonRingIndex(pathMain, opp), myRing);
                if (steps > 0 && steps < urgency) urgency = steps;
            }
            if (urgency == int.MaxValue || urgency >= bestEscapeUrgency) continue;

            for (int roll = 1; roll <= MaxDiceValue; roll++)
            {
                int destIndex = piece.numberOfStepToAlreadyMoved + roll - 1;
                if (destIndex < 0 || destIndex >= ownPath.Length) continue;
                if (ownPath[destIndex].IsSafeZone())
                {
                    bestEscapeUrgency = urgency;
                    bestEscapeRoll = roll;
                    break;
                }
            }
        }

        if (bestEscapeRoll > 0) return bestEscapeRoll;

        foreach (var piece in ownPieces)
        {
            if (piece == null || !piece.isReady || piece.isCompleted) continue;
            int myRing = GetCommonRingIndex(pathMain, piece);
            if (myRing < 0) continue;

            foreach (var opp in opponents)
            {
                int steps = GetStepsToReach(myRing, GetCommonRingIndex(pathMain, opp));
                if (steps <= 0) continue;

                int destIndex = piece.numberOfStepToAlreadyMoved + steps - 1;
                if (destIndex < 0 || destIndex >= ownPath.Length) continue;
                if (ownPath[destIndex].IsSafeZone()) continue;

                return steps;
            }
        }

        return -1;
    }
}
