using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight daily-missions display for the in-game "Play Now" panel.
/// It reads the same cache / PlayerPrefs data that MissionUIManager writes,
/// so the two panels are always in sync without sharing any scene references.
///
/// HOW TO WIRE IT UP IN THE INSPECTOR (Mission Panel (1)):
///   - Remove (or disable) the existing MissionUIManager component on Mission Panel (1).
///   - Add this DailyMissionsCTADisplay component to the same GameObject.
///   - TaskPrefab       -> same TaskPrefab prefab used by the full Mission Panel
///   - DailyTaskContainer -> the "Daily Panels" child inside Mission Panel (1)
///                          (the Transform that will hold the 3 spawned task cards)
/// No other references are needed.
/// </summary>
[DefaultExecutionOrder(-90)]
public class DailyMissionsCTADisplay : MonoBehaviour
{
    [Header("Task Prefab & Container")]
    [Tooltip("Same MissionItemUI prefab used by the full Mission panel.")]
    public GameObject TaskPrefab;

    [Tooltip("The Transform inside Mission Panel (1) where the 3 task cards will be spawned.")]
    public Transform DailyTaskContainer;

    // ---------------------------------------------------------------
    // Internal state
    // ---------------------------------------------------------------
    private List<ChallengeDTO> dailyQueue = new List<ChallengeDTO>();
    private bool hasStarted = false;

    // ---------------------------------------------------------------
    // Unity lifecycle
    // ---------------------------------------------------------------
    private void OnEnable()
    {
        if (MissionProgressManager.Instance != null)
            MissionProgressManager.Instance.OnAnyProgressChanged += OnProgressChanged;

        MissionUIManager.OnMissionsCacheUpdated += OnCacheUpdated;

        // Re-sync every time this panel becomes visible.
        if (hasStarted)
            ReloadAndRefresh();
    }

    private void OnDisable()
    {
        if (MissionProgressManager.Instance != null)
            MissionProgressManager.Instance.OnAnyProgressChanged -= OnProgressChanged;

        MissionUIManager.OnMissionsCacheUpdated -= OnCacheUpdated;
    }

    private void Start()
    {
        ReloadAndRefresh();
        hasStarted = true;
    }

    // ---------------------------------------------------------------
    // Event handlers
    // ---------------------------------------------------------------
    private void OnProgressChanged() => RefreshDisplay();
    private void OnCacheUpdated()    => ReloadAndRefresh();

    // ---------------------------------------------------------------
    // Core logic
    // ---------------------------------------------------------------

    /// <summary>Reads the missions cache and rebuilds the task list, then refreshes the UI.</summary>
    private void ReloadAndRefresh()
    {
        LoadDailyMissionsFromCache();
        RefreshDisplay();
    }

    private void LoadDailyMissionsFromCache()
    {
        string json = MissionUIManager.ReadCachedMissionsJsonStatic();
        if (string.IsNullOrEmpty(json))
        {
            dailyQueue.Clear();
            return;
        }

        string sanitized = MissionUIManager.SanitizeMissionsJson(json);
        MissionsApiResponse response;
        try
        {
            response = JsonUtility.FromJson<MissionsApiResponse>(sanitized);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[DailyMissionsCTA] JSON parse failed: {ex.Message}");
            dailyQueue.Clear();
            return;
        }

        if (response == null || !response.success)
        {
            dailyQueue.Clear();
            return;
        }

        // Support both the nested data format and the flat challenges array.
        if (response.data == null && response.challenges != null && response.challenges.Length > 0)
        {
            response.data = BuildDataFromFlatList(response.challenges);
        }

        if (response.data == null || response.data.daily == null ||
            response.data.daily.days == null || response.data.daily.days.Length == 0)
        {
            dailyQueue.Clear();
            return;
        }

        // Find the active day: first incomplete day up to today.
        int todayDay = GetTodayDayOfWeek();
        List<ChallengeDTO> found = null;

        for (int day = 1; day <= todayDay; day++)
        {
            var dayDto = response.data.daily.days.FirstOrDefault(d => d != null && d.day == day);
            if (dayDto == null || dayDto.challenges == null || dayDto.challenges.Length == 0)
                continue;

            bool allClaimed = dayDto.challenges.All(c => IsMissionClaimed(c.challengeId));
            if (!allClaimed)
            {
                found = dayDto.challenges
                    .OrderBy(c => c.slot)
                    .ThenBy(c => (int)c.difficulty)
                    .ToList();
                break;
            }
        }

        // Fall back to the latest unlocked day if all days so far are claimed.
        if (found == null)
        {
            var lastDay = response.data.daily.days
                .Where(d => d != null && d.day <= todayDay && d.challenges != null && d.challenges.Length > 0)
                .OrderByDescending(d => d.day)
                .FirstOrDefault();

            found = lastDay != null && lastDay.challenges != null
                ? lastDay.challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList()
                : new List<ChallengeDTO>();
        }

        dailyQueue = found;
    }

    /// <summary>
    /// Spawns or updates up to 3 MissionItemUI cards inside DailyTaskContainer.
    /// Non-MissionItemUI children (e.g. a header Text) are left completely untouched.
    /// </summary>
    private void RefreshDisplay()
    {
        if (DailyTaskContainer == null)
        {
            Debug.LogWarning("[DailyMissionsCTA] DailyTaskContainer is not assigned!");
            return;
        }

        if (TaskPrefab == null)
        {
            Debug.LogWarning("[DailyMissionsCTA] TaskPrefab is not assigned!");
            return;
        }

        // Prefer unclaimed missions; fill remaining slots with claimed ones.
        var unclaimed = dailyQueue.Where(c => !IsMissionClaimed(c.challengeId)).ToList();
        var claimed   = dailyQueue.Where(c =>  IsMissionClaimed(c.challengeId)).ToList();

        var toShow = new List<ChallengeDTO>();
        toShow.AddRange(unclaimed.Take(3));
        if (toShow.Count < 3)
            toShow.AddRange(claimed.Take(3 - toShow.Count));

        int slotCount = Mathf.Min(3, toShow.Count);

        // Collect only the children that already carry a MissionItemUI component.
        // This leaves any header Text (Legacy) or other non-task children untouched.
        var existingTaskGOs = new List<GameObject>();
        for (int i = 0; i < DailyTaskContainer.childCount; i++)
        {
            var child = DailyTaskContainer.GetChild(i).gameObject;
            if (child.GetComponent<MissionItemUI>() != null)
                existingTaskGOs.Add(child);
        }

        // Destroy surplus MissionItemUI children (more than we need).
        for (int i = existingTaskGOs.Count - 1; i >= slotCount; i--)
        {
            Destroy(existingTaskGOs[i]);
            existingTaskGOs.RemoveAt(i);
        }

        // Create or update exactly slotCount MissionItemUI children.
        for (int i = 0; i < slotCount; i++)
        {
            ChallengeDTO challenge = toShow[i];

            GameObject taskGO;
            if (i < existingTaskGOs.Count)
                taskGO = existingTaskGOs[i];
            else
                taskGO = Instantiate(TaskPrefab, DailyTaskContainer);

            taskGO.SetActive(true);

            MissionItemUI item = taskGO.GetComponent<MissionItemUI>();
            if (item == null) continue;

            int  progress  = GetProgress(challenge);
            bool isClaimed = IsMissionClaimed(challenge.challengeId);
            int  display   = isClaimed ? challenge.target : progress;

            item.SetData(challenge.title, display, challenge.target, challenge.rewardCoins, isClaimed);

            var capturedChallenge = challenge; // capture for lambda

            item.OnClaimRequested  = isClaimed ? null : (Action)(() => OnClaimTask(capturedChallenge));
            item.OnSkipAdRequested = isClaimed ? null : (Action)(() => OnSkipTask(capturedChallenge));
        }

        Debug.Log($"[DailyMissionsCTA] Refreshed: showing {slotCount} task(s) in '{DailyTaskContainer.name}'.");
    }

    // ---------------------------------------------------------------
    // Claim & Skip
    // ---------------------------------------------------------------

    private void OnClaimTask(ChallengeDTO challenge)
    {
        if (challenge == null) return;

        int progress = GetProgress(challenge);
        if (progress < challenge.target)
        {
            Debug.Log($"[DailyMissionsCTA] Cannot claim '{challenge.title}': {progress}/{challenge.target}");
            return;
        }

        if (IsMissionClaimed(challenge.challengeId))
        {
            Debug.Log($"[DailyMissionsCTA] '{challenge.title}' already claimed.");
            return;
        }

        // Mark as claimed and award coins.
        PlayerPrefs.SetInt("MissionClaimed_" + challenge.challengeId, 1);
        PlayerPrefs.Save();

        if (ProgressDataManager.Instance != null)
            ProgressDataManager.Instance.AddCoins(challenge.rewardCoins);
        else
            ProgressDataManager.EnsureInstance().AddCoins(challenge.rewardCoins);

        // Reset in-memory progress so the slot can advance to the next task.
        MissionProgressManager.Instance?.ResetProgressForChallenge(challenge);

        // Refresh coin display.
        var uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
            uiManager.UpdateCurrencyUI();

        Debug.Log($"[DailyMissionsCTA] Claimed '{challenge.title}' (+{challenge.rewardCoins} coins).");
        RefreshDisplay();
    }

    private void OnSkipTask(ChallengeDTO challenge)
    {
        if (challenge == null) return;

        if (GoogleAdsManager.Instance == null)
        {
            Debug.LogWarning("[DailyMissionsCTA] GoogleAdsManager not found; cannot show rewarded ad.");
            return;
        }

        GoogleAdsManager.Instance.ShowRewardedAd(success =>
        {
            if (!success)
            {
                Debug.Log($"[DailyMissionsCTA] Rewarded ad not completed; '{challenge.title}' not skipped.");
                return;
            }

            MissionProgressManager.Instance?.CompleteChallengeProgress(challenge);
            Debug.Log($"[DailyMissionsCTA] Skipped '{challenge.title}' via rewarded ad.");
            RefreshDisplay();
        }, false);
    }

    // ---------------------------------------------------------------
    // Static helpers
    // ---------------------------------------------------------------

    private static int GetTodayDayOfWeek()
    {
        int dow = (int)DateTime.UtcNow.DayOfWeek;
        return dow == 0 ? 7 : dow; // Sunday=7, Mon=1, ..., Sat=6
    }

    private static bool IsMissionClaimed(string challengeId)
    {
        return !string.IsNullOrEmpty(challengeId) &&
               PlayerPrefs.HasKey("MissionClaimed_" + challengeId);
    }

    private static int GetProgress(ChallengeDTO challenge)
    {
        if (challenge == null) return 0;
        if (MissionProgressManager.Instance != null)
            return MissionProgressManager.Instance.GetMissionProgress(challenge);
        return PlayerPrefs.GetInt("MissionProgressC_" + challenge.challengeId, 0);
    }

    /// <summary>
    /// Converts the legacy flat-list API format into the nested data structure
    /// so the same loading logic handles both formats.
    /// </summary>
    private static MissionsData BuildDataFromFlatList(ChallengeDTO[] challenges)
    {
        var list   = challenges.ToList();
        int perDay = Mathf.Max(1, Mathf.CeilToInt(list.Count / 7f));
        var days   = new List<DayChallengesDTO>();

        for (int d = 1; d <= 7; d++)
        {
            var slice = list.Skip((d - 1) * perDay).Take(perDay).ToArray();
            if (slice.Length > 0)
                days.Add(new DayChallengesDTO { day = d, challenges = slice });
        }

        return new MissionsData
        {
            daily   = new MissionPeriodDTO { days = days.ToArray() },
            weekly  = new MissionPeriodDTO { days = new DayChallengesDTO[0] },
            monthly = new MissionPeriodDTO { days = new DayChallengesDTO[0] }
        };
    }
}
