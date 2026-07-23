using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-90)]
public class DailyMissionsCTADisplay : MonoBehaviour
{
    [Header("Task Prefab & Container")]
    public GameObject TaskPrefab;
    public Transform DailyTaskContainer;

    private List<ChallengeDTO> dailyQueue = new List<ChallengeDTO>();
    private bool hasStarted = false;

    private void OnEnable()
    {
        if (MissionProgressManager.Instance != null)
            MissionProgressManager.Instance.OnAnyProgressChanged += OnProgressChanged;

        MissionUIManager.OnMissionsCacheUpdated += OnCacheUpdated;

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

    private void OnProgressChanged() => RefreshDisplay();
    private void OnCacheUpdated()    => ReloadAndRefresh();

    private void ReloadAndRefresh()
    {
        LoadDailyMissionsFromCache();
        RefreshDisplay();
    }

    private void LoadDailyMissionsFromCache()
    {
        string json = MissionUIManager.ReadCachedMissionsJsonStatic();
        if (string.IsNullOrEmpty(json)) { dailyQueue.Clear(); return; }

        string sanitized = MissionUIManager.SanitizeMissionsJson(json);
        MissionsApiResponse response;
        try { response = JsonUtility.FromJson<MissionsApiResponse>(sanitized); }
        catch (Exception ex)
        {
            Debug.LogWarning($"[DailyMissionsCTA] JSON parse failed: {ex.Message}");
            dailyQueue.Clear();
            return;
        }

        if (response == null || !response.success) { dailyQueue.Clear(); return; }

        if (response.data == null && response.challenges != null && response.challenges.Length > 0)
            response.data = BuildDataFromFlatList(response.challenges);

        if (response.data == null || response.data.daily == null ||
            response.data.daily.days == null || response.data.daily.days.Length == 0)
        {
            dailyQueue.Clear();
            return;
        }

        int todayDay = GetTodayDayOfWeek();
        List<ChallengeDTO> found = null;

        for (int day = 1; day <= todayDay; day++)
        {
            var dayDto = response.data.daily.days.FirstOrDefault(d => d != null && d.day == day);
            if (dayDto == null || dayDto.challenges == null || dayDto.challenges.Length == 0) continue;

            // Active day = first day where not all challenges are claimed
            bool allClaimed = dayDto.challenges.All(c => IsMissionClaimed(c.challengeId));
            if (!allClaimed)
            {
                found = dayDto.challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
                break;
            }
        }

        if (found == null)
        {
            var lastDay = response.data.daily.days
                .Where(d => d != null && d.day <= todayDay && d.challenges != null && d.challenges.Length > 0)
                .OrderByDescending(d => d.day).FirstOrDefault();

            found = lastDay?.challenges != null
                ? lastDay.challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList()
                : new List<ChallengeDTO>();
        }

        dailyQueue = found;
    }

    private void RefreshDisplay()
    {
        if (DailyTaskContainer == null) { Debug.LogWarning("[DailyMissionsCTA] DailyTaskContainer not assigned!"); return; }
        if (TaskPrefab == null)         { Debug.LogWarning("[DailyMissionsCTA] TaskPrefab not assigned!"); return; }

        var unclaimed = dailyQueue.Where(c => !IsMissionClaimed(c.challengeId)).ToList();
        var claimed   = dailyQueue.Where(c =>  IsMissionClaimed(c.challengeId)).ToList();

        var toShow = new List<ChallengeDTO>();
        toShow.AddRange(unclaimed.Take(3));
        if (toShow.Count < 3) toShow.AddRange(claimed.Take(3 - toShow.Count));

        int slotCount = Mathf.Min(3, toShow.Count);

        var existingTaskGOs = new List<GameObject>();
        for (int i = 0; i < DailyTaskContainer.childCount; i++)
        {
            var child = DailyTaskContainer.GetChild(i).gameObject;
            if (child.GetComponent<MissionItemUI>() != null)
                existingTaskGOs.Add(child);
        }

        for (int i = existingTaskGOs.Count - 1; i >= slotCount; i--)
        {
            Destroy(existingTaskGOs[i]);
            existingTaskGOs.RemoveAt(i);
        }

        for (int i = 0; i < slotCount; i++)
        {
            ChallengeDTO challenge = toShow[i];
            GameObject taskGO = i < existingTaskGOs.Count
                ? existingTaskGOs[i]
                : Instantiate(TaskPrefab, DailyTaskContainer);

            taskGO.SetActive(true);

            MissionItemUI item = taskGO.GetComponent<MissionItemUI>();
            if (item == null) continue;

            int  progress  = GetProgress(challenge);
            bool isClaimed = IsMissionClaimed(challenge.challengeId);
            int  display   = isClaimed ? challenge.target : progress;

            item.SetData(challenge.title, display, challenge.target, challenge.rewardCoins, isClaimed);

            var capturedChallenge = challenge;
            item.OnClaimRequested  = isClaimed ? null : (Action)(() => OnClaimTask(capturedChallenge));
            item.OnSkipAdRequested = isClaimed ? null : (Action)(() => OnSkipTask(capturedChallenge));
        }
    }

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

        PlayerPrefs.SetInt("MissionClaimed_" + challenge.challengeId, 1);
        PlayerPrefs.Save();

        if (ProgressDataManager.Instance != null)
            ProgressDataManager.Instance.AddCoins(challenge.rewardCoins);
        else
            ProgressDataManager.EnsureInstance().AddCoins(challenge.rewardCoins);

        MissionProgressManager.Instance?.ResetProgressForChallenge(challenge);

        var uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null) uiManager.UpdateCurrencyUI();

        Debug.Log($"[DailyMissionsCTA] Claimed '{challenge.title}' (+{challenge.rewardCoins} coins).");
        RefreshDisplay();
    }

    private void OnSkipTask(ChallengeDTO challenge)
    {
        if (challenge == null) return;

        if (GoogleAdsManager.Instance == null)
        {
            Debug.LogWarning("[DailyMissionsCTA] GoogleAdsManager not found.");
            return;
        }

        GoogleAdsManager.Instance.ShowRewardedAd(success =>
        {
            if (!success) return;
            MissionProgressManager.Instance?.CompleteChallengeProgress(challenge);
            Debug.Log($"[DailyMissionsCTA] Skipped '{challenge.title}' via rewarded ad.");
            RefreshDisplay();
        }, false);
    }

    private static int GetTodayDayOfWeek()
    {
        int dow = (int)DateTime.UtcNow.DayOfWeek;
        return dow == 0 ? 7 : dow;
    }

    private static bool IsMissionClaimed(string challengeId) =>
        !string.IsNullOrEmpty(challengeId) && PlayerPrefs.HasKey("MissionClaimed_" + challengeId);

    private static int GetProgress(ChallengeDTO challenge)
    {
        if (challenge == null) return 0;
        if (MissionProgressManager.Instance != null)
            return MissionProgressManager.Instance.GetMissionProgress(challenge);
        return PlayerPrefs.GetInt("MissionProgressC_" + challenge.challengeId, 0);
    }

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
