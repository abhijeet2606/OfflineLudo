using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

public class MissionProgressManager : MonoBehaviour
{
    private static MissionProgressManager _instance;
    private const string ANY = "ANY";
    private const string ChallengeProgressPrefix = "MissionProgressC_";

    public static MissionProgressManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<MissionProgressManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("MissionProgressManager");
                    _instance = go.AddComponent<MissionProgressManager>();
                    DontDestroyOnLoad(go);
                    Debug.Log("[Mission] Auto-created MissionProgressManager instance.");
                }
            }
            return _instance;
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureMissionsLoaded();
        }
    }

    private void EnsureMissionsLoaded()
    {
        if (activeDailyMissions.Count > 0) return;

        // Try to load from cache or Resources using MissionUIManager's shared logic
        string cachedJson = MissionUIManager.ReadCachedMissionsJsonStatic();
        if (string.IsNullOrEmpty(cachedJson)) return;

        try
        {
            string sanitized = MissionUIManager.SanitizeMissionsJson(cachedJson);
            MissionsApiResponse response = JsonUtility.FromJson<MissionsApiResponse>(sanitized);
            if (response != null && response.data != null)
            {
                // To restrict progress to ONLY the active day, we need to know which day is active.
                // We'll use a simplified version of the logic in MissionUIManager.
                int activeDay = 1;
                
                // For a robust solution, we'll load missions for the current day of the week
                // but filter them based on completion status (simulated or checked).
                int unlockedDay = GetTodayUnlockedDay();
                List<ChallengeDTO> dailyToTrack = new List<ChallengeDTO>();
                
                if (response.data.daily != null && response.data.daily.days != null)
                {
                    // Find the first incomplete day up to today
                    foreach (var dayData in response.data.daily.days)
                    {
                        if (dayData.day <= unlockedDay && dayData.challenges != null)
                        {
                            bool allComp = true;
                            foreach(var c in dayData.challenges) {
                                if (GetChallengeProgress(c.challengeId) < c.target) {
                                    allComp = false;
                                    break;
                                }
                            }
                            if (!allComp) {
                                // Only track the top 3 incomplete missions for this day
                                dailyToTrack = dayData.challenges.Where(c => GetChallengeProgress(c.challengeId) < c.target).Take(3).ToList();
                                break;
                            }
                            // If all complete, keep checking next day until we hit unlockedDay
                            dailyToTrack = dayData.challenges.Where(c => GetChallengeProgress(c.challengeId) < c.target).Take(3).ToList(); 
                        }
                    }
                }
                
                List<ChallengeDTO> weekly = new List<ChallengeDTO>();
                if (response.data.weekly != null && response.data.weekly.days.Length > 0)
                {
                    weekly = response.data.weekly.days[0].challenges
                        .Where(c => GetChallengeProgress(c.challengeId) < c.target)
                        .Take(3).ToList();
                }

                List<ChallengeDTO> monthly = new List<ChallengeDTO>();
                if (response.data.monthly != null && response.data.monthly.days.Length > 0)
                {
                    monthly = response.data.monthly.days[0].challenges
                        .Where(c => GetChallengeProgress(c.challengeId) < c.target)
                        .Take(3).ToList();
                }

                SetActiveMissions(dailyToTrack, weekly, monthly);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Mission] Failed to auto-load missions in ProgressManager: " + ex.Message);
        }
    }

    private int GetTodayUnlockedDay()
    {
        int dow = (int)DateTime.UtcNow.DayOfWeek;
        if (dow == 0) dow = 7; 
        return dow;
    }

    public event Action OnAnyProgressChanged;

    private List<ChallengeDTO> activeDailyMissions = new List<ChallengeDTO>();
    private List<ChallengeDTO> activeWeeklyMissions = new List<ChallengeDTO>();
    private List<ChallengeDTO> activeMonthlyMissions = new List<ChallengeDTO>();

    public void ResetState()
    {
        Debug.LogWarning("[Mission] Resetting in-memory mission progress lists.");
        activeDailyMissions.Clear();
        activeWeeklyMissions.Clear();
        activeMonthlyMissions.Clear();
    }

    public void SetActiveMissions(List<ChallengeDTO> daily, List<ChallengeDTO> weekly, List<ChallengeDTO> monthly)
    {
        activeDailyMissions = daily ?? new List<ChallengeDTO>();
        activeWeeklyMissions = weekly ?? new List<ChallengeDTO>();
        activeMonthlyMissions = monthly ?? new List<ChallengeDTO>();
        
        // Initialize current progress from PlayerPrefs for all active missions
        InitializeProgressForMissions(activeDailyMissions);
        InitializeProgressForMissions(activeWeeklyMissions);
        InitializeProgressForMissions(activeMonthlyMissions);

        Debug.Log($"[Mission] Active missions set and progress initialized. Daily: {activeDailyMissions.Count}, Weekly: {activeWeeklyMissions.Count}, Monthly: {activeMonthlyMissions.Count}");
    }

    private void InitializeProgressForMissions(List<ChallengeDTO> missions)
    {
        foreach (var mission in missions)
        {
            mission.currentProgress = GetChallengeProgress(mission.challengeId);
        }
    }

    private int FetchProgressFromPrefs(ChallengeDTO challenge)
    {
        if (challenge == null) return 0;
        return GetChallengeProgress(challenge.challengeId);
    }

    private void UpdateActiveMissionsProgress(TaskType taskType, object entity, int delta)
    {
        EnsureMissionsLoaded();
        
        // Update Daily missions (limited to 3 rendered by UI)
        UpdateMissionList(activeDailyMissions, taskType, entity, delta);
        
        // Update Weekly missions (limited to 3 rendered by UI)
        UpdateMissionList(activeWeeklyMissions, taskType, entity, delta);
        
        // Update Monthly missions (limited to 3 rendered by UI)
        UpdateMissionList(activeMonthlyMissions, taskType, entity, delta);
    }

    private void UpdateMissionList(List<ChallengeDTO> missions, TaskType taskType, object entity, int delta)
    {
        foreach (var mission in missions)
        {
            bool match = false;
            if (mission.taskType == taskType)
            {
                match = true; // All Ludo tasks currently use ANY entity
            }

            if (match)
            {
                mission.currentProgress = Mathf.Max(0, mission.currentProgress + delta);
                SetChallengeProgress(mission.challengeId, mission.currentProgress);
            }
        }
    }

    public List<ChallengeDTO> GetActiveMissions(PeriodType period)
    {
        switch (period)
        {
            case PeriodType.DAILY: return activeDailyMissions;
            case PeriodType.WEEKLY: return activeWeeklyMissions;
            case PeriodType.MONTHLY: return activeMonthlyMissions;
            default: return new List<ChallengeDTO>();
        }
    }

    public void OnRollSix()
    { 
        UpdateActiveMissionsProgress(TaskType.ROLL_SIX, ANY, 1);
        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public void OnPawnCaptured()
    {
        UpdateActiveMissionsProgress(TaskType.KILL_PAWN, ANY, 1);
        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public void OnPawnReachedHome()
    {
        UpdateActiveMissionsProgress(TaskType.REACH_HOME, ANY, 1);
        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public void OnGamePlayed()
    {
        UpdateActiveMissionsProgress(TaskType.PLAY_GAME, ANY, 1);
        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public void OnGameWon()
    {
        UpdateActiveMissionsProgress(TaskType.WIN_GAME, ANY, 1);
        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public int GetMissionProgress(ChallengeDTO challenge)
    {
        if (challenge == null) return 0;

        // If we have active missions, they might already have the up-to-date progress
        var allActive = activeDailyMissions.Concat(activeWeeklyMissions).Concat(activeMonthlyMissions);
        var active = allActive.FirstOrDefault(m => m.challengeId == challenge.challengeId);
        if (active != null)
        {
            return active.currentProgress;
        }

        return FetchProgressFromPrefs(challenge);
    }

    public void CompleteChallengeProgress(ChallengeDTO challenge)
    {
        if (challenge == null) return;

        SetChallengeProgress(challenge.challengeId, challenge.target);

        var allActive = activeDailyMissions.Concat(activeWeeklyMissions).Concat(activeMonthlyMissions);
        var active = allActive.FirstOrDefault(m => m.challengeId == challenge.challengeId);
        if (active != null)
        {
            active.currentProgress = active.target;
        }

        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    public void ResetProgressForChallenge(ChallengeDTO challenge)
    {
        if (challenge == null) return;
        DeleteChallengeProgress(challenge.challengeId);

        // Also reset the in-memory progress for the active mission instance
        var allActive = activeDailyMissions.Concat(activeWeeklyMissions).Concat(activeMonthlyMissions);
        var active = allActive.FirstOrDefault(m => m.challengeId == challenge.challengeId);
        if (active != null)
        {
            active.currentProgress = 0;
        }

        PlayerPrefs.Save();
        OnAnyProgressChanged?.Invoke();
    }

    private int GetChallengeProgress(string challengeId)
    {
        if (string.IsNullOrEmpty(challengeId)) return 0;
        return PlayerPrefs.GetInt(ChallengeProgressPrefix + challengeId, 0);
    }

    private void SetChallengeProgress(string challengeId, int progress)
    {
        if (string.IsNullOrEmpty(challengeId)) return;
        PlayerPrefs.SetInt(ChallengeProgressPrefix + challengeId, Mathf.Max(0, progress));
    }

    private void DeleteChallengeProgress(string challengeId)
    {
        if (string.IsNullOrEmpty(challengeId)) return;
        PlayerPrefs.DeleteKey(ChallengeProgressPrefix + challengeId);
    }

    public bool HasUnclaimedMissions()
    {
        string cachedJson = MissionUIManager.ReadCachedMissionsJsonStatic();
        if (string.IsNullOrEmpty(cachedJson)) return false;

        try
        {
            string sanitized = MissionUIManager.SanitizeMissionsJson(cachedJson);
            MissionsApiResponse response = JsonUtility.FromJson<MissionsApiResponse>(sanitized);
            if (response == null || response.data == null) return false;

            // Check Daily
            if (response.data.daily != null && response.data.daily.days != null)
            {
                foreach (var day in response.data.daily.days)
                {
                    if (day.challenges == null) continue;
                    foreach (var ch in day.challenges)
                    {
                        if (IsUnclaimedAndCompleted(ch)) return true;
                    }
                }
            }

            // Check Weekly
            if (response.data.weekly != null && response.data.weekly.days != null)
            {
                foreach (var day in response.data.weekly.days)
                {
                    if (day.challenges == null) continue;
                    foreach (var ch in day.challenges)
                    {
                        if (IsUnclaimedAndCompleted(ch)) return true;
                    }
                }
            }

            // Check Monthly
            if (response.data.monthly != null && response.data.monthly.days != null)
            {
                foreach (var day in response.data.monthly.days)
                {
                    if (day.challenges == null) continue;
                    foreach (var ch in day.challenges)
                    {
                        if (IsUnclaimedAndCompleted(ch)) return true;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Mission] Error checking unclaimed missions: " + ex.Message);
        }

        return false;
    }

    private bool IsUnclaimedAndCompleted(ChallengeDTO challenge)
    {
        if (challenge == null || string.IsNullOrEmpty(challenge.challengeId)) return false;

        bool isClaimed = PlayerPrefs.HasKey("MissionClaimed_" + challenge.challengeId);
        if (isClaimed) return false;

        int progress = GetChallengeProgress(challenge.challengeId);
        return progress >= challenge.target;
    }
}
