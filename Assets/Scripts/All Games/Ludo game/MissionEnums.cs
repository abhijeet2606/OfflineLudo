using System;

public enum TaskType
{
    // Ludo Specific
    ROLL_SIX = 8010,
    KILL_PAWN = 8011,
    REACH_HOME = 8012,
    PLAY_GAME = 8013,
    WIN_GAME = 8014,
}

public enum MissionDifficulty
{
    EASY = 8100,
    MEDIUM = 8101,
    HARD = 8102,
}

public enum MissionEntityType
{
    NONE = 8302,
}

public enum PeriodType
{
    DAILY = 8500,
    WEEKLY = 8501,
    MONTHLY = 8502,
}
