using System;
using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.IO;

[DefaultExecutionOrder(-100)]
public class MissionUIManager : MonoBehaviour
{
    [Header("Panels")]
    public GameObject MissionPanel;
    public GameObject DailyPanel;
    public GameObject WeeklyPanel;
    public GameObject MonthlyPanel;
    public GameObject RoadmapHeader;

    [Header("Tab Buttons")]
    public Button DailyTabButton;
    public Button WeeklyTabButton;
    public Button MonthlyTabButton;

    [Header("Tab Visuals")]
    public Color ActiveTabColor = Color.green;
    public Color InactiveTabColor = Color.white;
    public Sprite ActiveTabSprite;
    public Sprite InactiveTabSprite;

    [Header("Daily Progress Roadmap")]
    public List<ProgressIconUI> ProgressIcons;

    [Header("Mission Prefabs & Containers")]
    public GameObject TaskPrefab;
    public Transform DailyTaskContainer;
    public Transform WeeklyTaskContainer;
    public Transform MonthlyTaskContainer;

    [Header("Daily Empty State")]
    public GameObject DailyAllCompletedMessage;
    public Text DailyAllCompletedText;
    public string DailyAllCompletedMessageText = "All tasks have been completed. Come back tomorrow for more tasks.";

    // Same physical card GameObject is reused for whichever tab (Daily/Weekly/Monthly)
    // is currently open - only its text/progress bar/reward values change to match
    // the active tab's totals, so there is a single shared reference here.
    [Header("Period Bonus (awarded once all tasks for the active tab are claimed)")]
    public MissionItemUI DailyBonusItem;
    public string DailyBonusTitle = "Task Completed";
    public int DailyBonusRewardCoins = 500;
    public string WeeklyBonusTitle = "Task Completed";
    public int WeeklyBonusRewardCoins = 1500;
    public string MonthlyBonusTitle = "Task Completed";
    public int MonthlyBonusRewardCoins = 2500;

    // The Daily panel's task list takes up more vertical space (roadmap + 3 tasks)
    // than Weekly/Monthly, so the shared bonus card needs a different Y position
    // per tab to sit right below the last task card instead of overlapping it.
    public float DailyBonusPositionY = -520f;
    public float WeeklyMonthlyBonusPositionY = -415f;

    private const string DailyBonusClaimedPrefix = "DailyBonusClaimed_";
    private const string WeeklyBonusClaimedKey = "WeeklyBonusClaimed";
    private const string MonthlyBonusClaimedKey = "MonthlyBonusClaimed";

    private const string MissionsCacheKey = "MissionsDataCache";
    private const string LastFetchTimeKey = "MissionsLastFetchTime";
    private const string MissionsCacheFileName = "missions_cache.json";
    private const string MissionsCacheEditorRelativePath = "Resources/Missions/missions_cache.json";

    private MissionsApiResponse currentResponse;
    private string lastLoadedMissionsCache;
    private List<ChallengeDTO> dailyQueue = new List<ChallengeDTO>();
    private List<ChallengeDTO> weeklyQueue = new List<ChallengeDTO>();
    private List<ChallengeDTO> monthlyQueue = new List<ChallengeDTO>();
    private DayChallengesDTO[] dailyDays;
    private int selectedDailyDay = 1;
    private int unlockedDailyDays;
    private int maxDailyDays;
    private DateTime dailyStartUtcDate;
    private DateTime dailyEndUtcDate;

    public static event Action OnMissionsCacheUpdated;

    // The scene has two independent MissionUIManager instances (the Play Now mini
    // panel and the full-screen Mission popup). Each keeps its own copy of the
    // mission queues, so claiming/skipping in one only reaches the other while
    // it's actively enabled and subscribed to OnAnyProgressChanged. If a panel is
    // hidden (SetActive(false)) when the other one claims a reward, it misses that
    // event entirely and shows stale data once it's shown again. We track whether
    // Start() has already run once so OnEnable can force a resync from the shared
    // PlayerPrefs progress/claim state every time this panel becomes visible again.
    private bool hasStarted = false;

    private void OnEnable()
    {
        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.OnAnyProgressChanged += HandleAnyMissionProgressChanged;
        }
        OnMissionsCacheUpdated += HandleMissionsCacheUpdated;

        if (hasStarted)
        {
            // Re-read the cache file itself, not just re-render whatever is already
            // sitting in memory - if mission data changed or got claimed elsewhere
            // while this panel was hidden, RefreshAllPanels() alone would just
            // redisplay the stale in-memory queues instead of picking up the change.
            ReloadMissionsAndRefresh();
        }
    }

    private void OnDisable()
    {
        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.OnAnyProgressChanged -= HandleAnyMissionProgressChanged;
        }
        OnMissionsCacheUpdated -= HandleMissionsCacheUpdated;
    }

    private void HandleMissionsCacheUpdated()
    {
        ReloadMissionsAndRefresh();
    }

    private void ReloadMissionsAndRefresh()
    {
        LoadMissionsFromCache();

        if (dailyDays != null && dailyDays.Length > 0)
            SelectDailyDay(GetDailyActiveDay(), true);
        else
            RefreshAllPanels();
    }

    private void HandleAnyMissionProgressChanged()
    {
        if (MissionPanel == null || !MissionPanel.activeInHierarchy)
        {
            RefreshAllPanels();
            return;
        }
        RefreshAllPanels();
    }

    private bool isFetchingMissions = false;

    private void Awake()
    {
#if UNITY_EDITOR
        // DEBUG ONLY: never runs in actual device builds.
        // In Unity Editor, go to Inspector and UNCHECK Debug_ResetMissionsOnStart
        // to avoid wiping progress every time you hit Play.
        if (Debug_ResetMissionsOnStart)
        {
            ForceResetAllMissionProgress();
            Debug.Log("[Mission] Forced reset complete. Triggering immediate background fetch.");
            StartCoroutine(FetchAndRefreshMissions());
        }
#endif
    }


    private void Start()
    {
        var _ = MissionProgressManager.Instance;
        ConfigureRoadmapButtons();
        LoadMissionsFromCache();
        CheckAndPerformMissionResets();
        
        if (dailyDays != null && dailyDays.Length > 0)
            SelectDailyDay(GetDailyActiveDay(), true);
        else
            RefreshAllPanels();

        ShowDailyTab();

        hasStarted = true;
    }

    private void CheckAndPerformMissionResets()
    {
        CheckAndPerformWeeklyReset();
        CheckAndPerformMonthlyReset();
    }

    private void CheckAndPerformWeeklyReset()
    {
        string lastResetStr = PlayerPrefs.GetString("LastWeeklyResetTime", "");
        DateTime now = DateTime.UtcNow;

        DateTime lastSundayMidnight = now.Date;
        while (lastSundayMidnight.DayOfWeek != DayOfWeek.Sunday)
        {
            lastSundayMidnight = lastSundayMidnight.AddDays(-1);
        }

        if (string.IsNullOrEmpty(lastResetStr))
        {
            // First launch: initialise the key so we don't reset on first open.
            PlayerPrefs.SetString("LastWeeklyResetTime", now.ToString("O"));
            PlayerPrefs.Save();
            return;
        }

        if (DateTime.TryParse(lastResetStr, out DateTime lastReset))
        {
            if (lastReset < lastSundayMidnight)
            {
                PerformWeeklyReset();
                PlayerPrefs.SetString("LastWeeklyResetTime", now.ToString("O"));
                PlayerPrefs.Save();
            }
        }
    }

    private void CheckAndPerformMonthlyReset()
    {
        string lastResetStr = PlayerPrefs.GetString("LastMonthlyResetTime", "");
        DateTime now = DateTime.UtcNow;

        DateTime firstOfCurrentMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        if (string.IsNullOrEmpty(lastResetStr))
        {
            // First launch: initialise the key so we don't reset on first open.
            PlayerPrefs.SetString("LastMonthlyResetTime", now.ToString("O"));
            PlayerPrefs.Save();
            return;
        }

        if (DateTime.TryParse(lastResetStr, out DateTime lastReset))
        {
            if (lastReset < firstOfCurrentMonth)
            {
                PerformMonthlyReset();
                PlayerPrefs.SetString("LastMonthlyResetTime", now.ToString("O"));
                PlayerPrefs.Save();
            }
        }
    }

    private void PerformWeeklyReset()
    {
        Debug.Log("[Mission] Performing weekly reset of missions (Sunday Midnight).");

        if (currentResponse != null && currentResponse.data != null)
        {
            if (currentResponse.data.daily != null && currentResponse.data.daily.days != null)
            {
                foreach (var day in currentResponse.data.daily.days)
                {
                    if (day.challenges != null)
                    {
                        foreach (var ch in day.challenges)
                        {
                            ResetChallengeProgress(ch.challengeId);
                        }
                    }
                }
            }

            if (currentResponse.data.weekly != null && currentResponse.data.weekly.days != null)
            {
                foreach (var day in currentResponse.data.weekly.days)
                {
                    if (day.challenges != null)
                    {
                        foreach (var ch in day.challenges)
                        {
                            ResetChallengeProgress(ch.challengeId);
                        }
                    }
                }
            }
        }

        for (int day = 1; day <= 7; day++)
        {
            PlayerPrefs.DeleteKey(DailyBonusClaimedPrefix + day);
        }
        PlayerPrefs.DeleteKey(WeeklyBonusClaimedKey);

        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.ResetState();
        }
    }

    private void PerformMonthlyReset()
    {
        Debug.Log("[Mission] Performing monthly reset of missions (1st of Month).");

        if (currentResponse != null && currentResponse.data != null)
        {
            if (currentResponse.data.monthly != null && currentResponse.data.monthly.days != null)
            {
                foreach (var day in currentResponse.data.monthly.days)
                {
                    if (day.challenges != null)
                    {
                        foreach (var ch in day.challenges)
                        {
                            ResetChallengeProgress(ch.challengeId);
                        }
                    }
                }
            }
        }

        PlayerPrefs.DeleteKey(MonthlyBonusClaimedKey);

        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.ResetState();
        }
    }

    private void ResetChallengeProgress(string challengeId)
    {
        if (string.IsNullOrEmpty(challengeId)) return;
        PlayerPrefs.DeleteKey("MissionProgressC_" + challengeId);
        PlayerPrefs.DeleteKey("MissionClaimed_" + challengeId);
    }

    private bool IsRefreshNeeded()
    {
        if (dailyEndUtcDate == default(DateTime)) return true;
        return DateTime.UtcNow >= dailyEndUtcDate;
    }

    private void LoadMissionsFromCache()
    {
        string cachedJson = ReadCachedMissionsJson();
        Debug.Log($"[Mission] LoadMissionsFromCache: hasCache={!string.IsNullOrEmpty(cachedJson)} length={(cachedJson != null ? cachedJson.Length : 0)}");
        if (string.IsNullOrEmpty(cachedJson)) return;
        TryProcessMissionsJsonSafe(SanitizeMissionsJson(cachedJson));
    }

    private void TryProcessMissionsJsonSafe(string json)
    {
        try
        {
            ProcessMissionsJson(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Mission] Missions JSON parse failed. err={ex.Message}");
        }
    }

    [Header("Debug")]
    public bool Debug_ResetMissionsOnStart = false;

    private void ProcessMissionsJson(string json)
    {
        lastLoadedMissionsCache = json;
        MissionsApiResponse parsed = null;
        try
        {
            parsed = JsonUtility.FromJson<MissionsApiResponse>(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Mission] Invalid missions JSON. len={(json != null ? json.Length : 0)} err={ex.Message}");
            return;
        }

        if (parsed == null || !parsed.success)
        {
            string head = json != null ? json.Substring(0, Mathf.Min(200, json.Length)) : "";
            Debug.LogWarning($"[Mission] Missions JSON not parsed or success=false. len={(json != null ? json.Length : 0)} head='{head}'");
            return;
        }

        currentResponse = parsed;

        CheckAndPerformMissionResets();

        if (currentResponse.data == null && currentResponse.challenges != null && currentResponse.challenges.Length > 0)
        {
            Debug.Log($"[Mission] Processing flat list of {currentResponse.challenges.Length} challenges.");
            
            currentResponse.data = new MissionsData();
            var allChallenges = currentResponse.challenges.ToList();
            
            // Reconstruct daily days (distribute challenges across 7 days)
            var days = new List<DayChallengesDTO>();
            int challengesPerDay = Mathf.Max(1, Mathf.CeilToInt(allChallenges.Count / 7.0f));
            
            for (int d = 1; d <= 7; d++)
            {
                var dayChallenges = allChallenges.Skip((d - 1) * challengesPerDay).Take(challengesPerDay).ToArray();
                if (dayChallenges.Length > 0)
                {
                    days.Add(new DayChallengesDTO { day = d, challenges = dayChallenges });
                }
            }

            currentResponse.data.daily = new MissionPeriodDTO
            {
                days = days.ToArray()
            };

            // Weekly and Monthly from the same pool or separate?
            // For now, keep them populated so UI isn't empty
            currentResponse.data.weekly = new MissionPeriodDTO
            {
                days = new DayChallengesDTO[] {
                    new DayChallengesDTO { day = 1, challenges = allChallenges.Take(6).ToArray() }
                }
            };
            currentResponse.data.monthly = new MissionPeriodDTO
            {
                days = new DayChallengesDTO[] {
                    new DayChallengesDTO { day = 1, challenges = allChallenges.Take(6).ToArray() }
                }
            };
        }

#if UNITY_EDITOR
        if (Debug_ResetMissionsOnStart)
        {
            ForceResetAllMissionProgress();
        }
#endif



        // --- EXISTING LOGIC: Process the (possibly reconstructed) data ---
        if (currentResponse.data != null && currentResponse.data.daily != null && currentResponse.data.daily.days != null && currentResponse.data.daily.days.Length > 0)
        {
            dailyEndUtcDate = ParseUtcDateOrDefault(currentResponse.data.daily.endDate).AddDays(1);
            dailyDays = EnsureDailyDays(dailyDays: currentResponse.data.daily.days, desiredCount: 7);
            maxDailyDays = 7;
            RecomputeDailyRoadmap();
            SelectDailyDay(GetDailyActiveDay(), true);
        }

        // Process Weekly
        if (currentResponse.data != null && currentResponse.data.weekly != null && currentResponse.data.weekly.days != null && currentResponse.data.weekly.days.Length > 0)
        {
            weeklyQueue = currentResponse.data.weekly.days[0].challenges != null
                ? currentResponse.data.weekly.days[0].challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList()
                : new List<ChallengeDTO>();
        }

        // Process Monthly
        if (currentResponse.data != null && currentResponse.data.monthly != null && currentResponse.data.monthly.days != null && currentResponse.data.monthly.days.Length > 0)
        {
            monthlyQueue = currentResponse.data.monthly.days[0].challenges != null
                ? currentResponse.data.monthly.days[0].challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList()
                : new List<ChallengeDTO>();
        }

        NormalizeQueue(weeklyQueue);
        NormalizeQueue(monthlyQueue);

#if UNITY_EDITOR
        if (Debug_ResetMissionsOnStart)
        {
            ForceResetAllMissionProgress();
        }
#else
        Debug_ResetMissionsOnStart = false;
#endif

        RefreshAllPanels();
    }

    private DayChallengesDTO[] EnsureDailyDays(DayChallengesDTO[] dailyDays, int desiredCount)
    {
        desiredCount = Mathf.Max(1, desiredCount);
        var result = new DayChallengesDTO[desiredCount];

        if (dailyDays != null)
        {
            for (int i = 0; i < dailyDays.Length; i++)
            {
                var d = dailyDays[i];
                if (d == null) continue;
                int dayIndex = d.day - 1;
                if (dayIndex < 0 || dayIndex >= desiredCount) continue;
                result[dayIndex] = d;
            }
        }

        for (int day = 1; day <= desiredCount; day++)
        {
            int idx = day - 1;
            if (result[idx] == null)
            {
                result[idx] = new DayChallengesDTO
                {
                    day = day,
                    challenges = Array.Empty<ChallengeDTO>()
                };
            }
            else if (result[idx].challenges == null)
            {
                result[idx].challenges = Array.Empty<ChallengeDTO>();
            }
        }

        return result;
    }

    public static string SanitizeMissionsJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return json;
        return Regex.Replace(json, "\"entity\"\\s*:\\s*null", "\"entity\":0");
    }

    public static bool IsWeeklyRefreshNeededStatic()
    {
        string cachedJson = ReadCachedMissionsJsonStatic();
        if (string.IsNullOrEmpty(cachedJson)) return true;

        var sanitized = SanitizeMissionsJson(cachedJson);
        MissionsApiResponse parsed;
        try
        {
            parsed = JsonUtility.FromJson<MissionsApiResponse>(sanitized);
        }
        catch
        {
            return true;
        }

        if (parsed == null || !parsed.success) return true;

        // If we have grouped data, check expiration
        if (parsed.data != null && parsed.data.daily != null)
        {
            DateTime endUtc = ParseUtcDateOrDefault(parsed.data.daily.endDate);
            if (endUtc == default(DateTime)) return true;
            return DateTime.UtcNow.Date > endUtc.Date;
        }

        // If we have flat list data, check if we have any challenges at all
        if (parsed.challenges != null && parsed.challenges.Length > 0)
        {
            // For flat list, we can check a "LastFetchTime" to see if it's been more than 24 hours
            string lastFetchStr = PlayerPrefs.GetString(LastFetchTimeKey, "");
            if (DateTime.TryParse(lastFetchStr, out DateTime lastFetch))
            {
                return (DateTime.UtcNow - lastFetch).TotalHours > 24;
            }
            return false; // We have data and it's not explicitly expired
        }

        return true;
    }

    public static IEnumerator BackgroundFetchAndCacheMissions()
    {
        Debug.Log("[Mission] BackgroundFetchAndCacheMissions (Offline Mode): Loading from Resources/MissionData");

        TextAsset resourceData = Resources.Load<TextAsset>("MissionData");
        if (resourceData == null)
        {
            Debug.LogError("[Mission] Failed to load MissionData from Resources.");
            yield break;
        }

        string jsonResponse = resourceData.text;
        string sanitized = SanitizeMissionsJson(jsonResponse);

        MissionsApiResponse parsed;
        try
        {
            parsed = JsonUtility.FromJson<MissionsApiResponse>(sanitized);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Mission] MissionData JSON is invalid. err={ex.Message}");
            yield break;
        }
        
        WriteCachedMissionsJsonStatic(sanitized);
        PlayerPrefs.SetString(LastFetchTimeKey, DateTime.UtcNow.ToString("O"));
        PlayerPrefs.Save();
        Debug.Log("[Mission] Cache updated successfully from local Resources.");
        OnMissionsCacheUpdated?.Invoke();
        yield break;
    }

    private string ReadCachedMissionsJson()
    {
        return ReadCachedMissionsJsonStatic();
    }

    public static string ReadCachedMissionsJsonStatic()
    {
        try
        {
            string path = Path.Combine(Application.persistentDataPath, MissionsCacheFileName);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }
        catch { }

        // Fallback to Resources if no persistent cache exists
        TextAsset resourceData = Resources.Load<TextAsset>("MissionData");
        if (resourceData != null)
        {
            return resourceData.text;
        }

        return PlayerPrefs.GetString(MissionsCacheKey, "");
    }

    /// <summary>
    /// Initializes mission tracking at app launch — no panel, no button, no instance needed.
    /// Replicates the EXACT same logic as Start() + RefreshAllPanels() + SetActiveMissions()
    /// but works as a pure static method by reading progress from PlayerPrefs directly.
    /// Called from MissionProgressManager.Awake() so tracking is always ready before any game event.
    /// </summary>
    public static void InitializeTracking()
    {
        try
        {
            // 1. Load JSON (same as LoadMissionsFromCache)
            string json = ReadCachedMissionsJsonStatic();

            // If persistent file fails, fall back to bundled Resources
            MissionsApiResponse response = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { response = JsonUtility.FromJson<MissionsApiResponse>(SanitizeMissionsJson(json)); }
                catch { response = null; }
            }
            if (response == null || (response.data == null && (response.challenges == null || response.challenges.Length == 0)))
            {
                TextAsset asset = Resources.Load<TextAsset>("MissionData");
                if (asset != null)
                    try { response = JsonUtility.FromJson<MissionsApiResponse>(SanitizeMissionsJson(asset.text)); }
                    catch { }
            }
            if (response == null) { Debug.LogWarning("[Mission] InitializeTracking: no JSON."); return; }

            // 2. Handle flat-list format (same as ProcessMissionsJson)
            if ((response.data == null || response.data.daily == null) &&
                response.challenges != null && response.challenges.Length > 0)
            {
                var all = response.challenges.ToList();
                int perDay = Mathf.Max(1, Mathf.CeilToInt(all.Count / 7f));
                var days = new System.Collections.Generic.List<DayChallengesDTO>();
                for (int d = 1; d <= 7; d++)
                {
                    var slice = all.Skip((d - 1) * perDay).Take(perDay).ToArray();
                    if (slice.Length > 0) days.Add(new DayChallengesDTO { day = d, challenges = slice });
                }
                response.data = new MissionsData
                {
                    daily   = new MissionPeriodDTO { days = days.ToArray() },
                    weekly  = new MissionPeriodDTO { days = new[] { new DayChallengesDTO { day = 1, challenges = response.challenges.Take(6).ToArray() } } },
                    monthly = new MissionPeriodDTO { days = new[] { new DayChallengesDTO { day = 1, challenges = response.challenges.Take(6).ToArray() } } }
                };
            }
            if (response.data == null) { Debug.LogWarning("[Mission] InitializeTracking: data null."); return; }

            // 3. Build daily queue — find first day where not all challenges are done
            //    (same as GetDailyActiveDay + SelectDailyDay logic)
            var dailyQ = new System.Collections.Generic.List<ChallengeDTO>();
            if (response.data.daily?.days != null)
            {
                foreach (var dayDto in response.data.daily.days.OrderBy(d => d != null ? d.day : int.MaxValue))
                {
                    if (dayDto?.challenges == null || dayDto.challenges.Length == 0) continue;
                    bool allDone = dayDto.challenges.All(c =>
                        PlayerPrefs.GetInt("MissionProgressC_" + c.challengeId, 0) >= c.target);
                    if (!allDone)
                    {
                        dailyQ = dayDto.challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
                        break;
                    }
                }
            }

            // 4. Weekly queue
            var weeklyQ = new System.Collections.Generic.List<ChallengeDTO>();
            if (response.data.weekly?.days?.Length > 0 && response.data.weekly.days[0]?.challenges != null)
                weeklyQ = response.data.weekly.days[0].challenges
                    .OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();

            // 5. Monthly queue
            var monthlyQ = new System.Collections.Generic.List<ChallengeDTO>();
            if (response.data.monthly?.days?.Length > 0 && response.data.monthly.days[0]?.challenges != null)
                monthlyQ = response.data.monthly.days[0].challenges
                    .OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();

            // 6. GetVisibleMissions equivalent: first 3 unclaimed (same as GetVisibleMissions)
            System.Func<ChallengeDTO, bool> notDone = c =>
                PlayerPrefs.GetInt("MissionProgressC_" + c.challengeId, 0) < c.target;

            var activeDailyToTrack   = dailyQ.Where(notDone).Take(3).ToList();
            var activeWeeklyToTrack  = weeklyQ.Where(notDone).Take(3).ToList();
            var activeMonthlyToTrack = monthlyQ.Where(notDone).Take(3).ToList();

            // 7. SetActiveMissions — same call as RefreshAllPanels makes
            MissionProgressManager.Instance.SetActiveMissions(
                activeDailyToTrack, activeWeeklyToTrack, activeMonthlyToTrack);

            Debug.Log($"[Mission] InitializeTracking OK: " +
                      $"daily={activeDailyToTrack.Count} " +
                      $"weekly={activeWeeklyToTrack.Count} " +
                      $"monthly={activeMonthlyToTrack.Count}");
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Mission] InitializeTracking error: " + ex.Message + "\n" + ex.StackTrace);
        }
    }


    private static void WriteCachedMissionsJsonStatic(string json)
    {
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            string path = Path.Combine(Application.persistentDataPath, MissionsCacheFileName);
            File.WriteAllText(path, json);
        }
        catch { }

        PlayerPrefs.SetString(MissionsCacheKey, json);

#if UNITY_EDITOR
        try
        {
            string editorPath = Path.Combine(Application.dataPath, MissionsCacheEditorRelativePath);
            string dir = Path.GetDirectoryName(editorPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(editorPath, json);
        }
        catch { }
#endif
    }

    private void ConfigureRoadmapButtons()
    {
        if (ProgressIcons == null || ProgressIcons.Count == 0)
        {
            ProgressIcons = GetComponentsInChildren<ProgressIconUI>(true).OrderBy(x => x.transform.GetSiblingIndex()).Take(7).ToList();
        }

        for (int i = 0; i < ProgressIcons.Count; i++)
        {
            int day = i + 1;
            var icon = ProgressIcons[i];
            if (icon != null) icon.SetDayNumber(day);
            var btn = icon != null ? icon.GetComponent<Button>() : null;
            if (btn == null) continue;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => SelectDailyDay(day, false));
        }
    }

    private int GetTodayUnlockedDay()
    {
        int dow = (int)DateTime.UtcNow.DayOfWeek;
        if (dow == 0) dow = 7;
        return dow;
    }

    // A day only counts as complete once every one of its tasks has been claimed
    // AND the day's bonus reward has also been claimed. This is what gates
    // auto-advancing the roadmap to the next day and marking it "done" visually.
    private bool IsDailyDayComplete(int dayNumber)
    {
        if (dailyDays == null) return false;
        var dayDto = dailyDays.FirstOrDefault(d => d != null && d.day == dayNumber);
        if (dayDto == null || dayDto.challenges == null || dayDto.challenges.Length == 0) return false;
        for (int i = 0; i < dayDto.challenges.Length; i++)
        {
            var ch = dayDto.challenges[i];
            if (ch == null) return false;
            if (!IsMissionComplete(ch)) return false;
        }
        return IsDailyBonusClaimed(dayNumber);
    }

    private bool AreAllDailyTasksClaimed(int dayNumber)
    {
        if (dailyDays == null) return false;
        var dayDto = dailyDays.FirstOrDefault(d => d != null && d.day == dayNumber);
        if (dayDto == null || dayDto.challenges == null || dayDto.challenges.Length == 0) return false;
        return dayDto.challenges.All(ch => ch != null && IsMissionComplete(ch));
    }

    private bool IsDailyBonusClaimed(int dayNumber)
    {
        return PlayerPrefs.HasKey(DailyBonusClaimedPrefix + dayNumber);
    }

    private void MarkDailyBonusClaimed(int dayNumber)
    {
        PlayerPrefs.SetInt(DailyBonusClaimedPrefix + dayNumber, 1);
        PlayerPrefs.Save();
    }

    private void RecomputeDailyRoadmap()
    {
        if (dailyDays == null || dailyDays.Length == 0)
        {
            unlockedDailyDays = 1;
            maxDailyDays = 0;
            return;
        }

        maxDailyDays = Mathf.Min(7, dailyDays.Length);
        unlockedDailyDays = GetTodayUnlockedDay();

        int activeDay = GetDailyActiveDay();
        selectedDailyDay = Mathf.Clamp(selectedDailyDay, 1, unlockedDailyDays);

        if (IsDailyDayComplete(selectedDailyDay))
        {
            selectedDailyDay = activeDay;
        }

        if (!HasDailyChallenges(selectedDailyDay))
        {
            selectedDailyDay = FindFallbackDailyDay(Mathf.Min(activeDay, unlockedDailyDays));
        }

        PlayerPrefs.SetInt("DailySelectedDay", selectedDailyDay);
        PlayerPrefs.Save();

        var dayDto = dailyDays.FirstOrDefault(d => d != null && d.day == selectedDailyDay);
        if (dayDto == null || dayDto.challenges == null) dailyQueue = new List<ChallengeDTO>();
        else dailyQueue = dayDto.challenges.OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
        NormalizeQueue(dailyQueue);

        UpdateDailyRoadmapUI();

#if UNITY_EDITOR
        Debug.Log($"[Mission] Roadmap recompute: unlockedDailyDays={unlockedDailyDays} selectedDailyDay={selectedDailyDay} maxDailyDays={maxDailyDays}");
#endif
    }

    private bool HasDailyChallenges(int dayNumber)
    {
        if (dailyDays == null) return false;
        var dayDto = dailyDays.FirstOrDefault(d => d != null && d.day == dayNumber);
        return dayDto != null && dayDto.challenges != null && dayDto.challenges.Length > 0;
    }

    private int FindFallbackDailyDay(int preferredDay)
    {
        int upper = Mathf.Clamp(preferredDay, 1, Mathf.Max(1, Mathf.Min(maxDailyDays, unlockedDailyDays)));
        for (int day = upper; day >= 1; day--)
        {
            if (HasDailyChallenges(day)) return day;
        }
        return 1;
    }

    private int GetDailyActiveDay()
    {
        if (maxDailyDays <= 0) return 1;
        
        for (int day = 1; day <= unlockedDailyDays; day++)
        {
            if (!IsDailyDayComplete(day))
            {
                return day;
            }
        }
        
        return Mathf.Clamp(unlockedDailyDays, 1, maxDailyDays);
    }

    private void UpdateDailyRoadmapUI()
    {
        if (ProgressIcons == null) return;
        int activeDay = GetDailyActiveDay();

        for (int i = 0; i < ProgressIcons.Count; i++)
        {
            int day = i + 1;
            bool isCompleted = IsDailyDayComplete(day);
            bool isUnlocked = day <= unlockedDailyDays;
            bool isSelectable = isUnlocked && !isCompleted && day == activeDay;
            bool isActive = day == selectedDailyDay;

            var icon = ProgressIcons[i];
            if (icon != null)
            {
                icon.SetState(isCompleted, isActive && !isCompleted, isUnlocked);
            }

            var btn = icon != null ? icon.GetComponent<Button>() : null;
            if (btn != null)
            {
                btn.enabled = isSelectable;
            }
        }
    }

    private void SelectDailyDay(int day, bool force)
    {
        if (dailyDays == null || dailyDays.Length == 0)
        {
            dailyQueue.Clear();
            RefreshAllPanels();
            return;
        }

        if (!force)
        {
            if (day != GetDailyActiveDay())
            {
                Debug.Log($"[Mission] Rejected click on day {day} because active day is {GetDailyActiveDay()}.");
                return;
            }
        }

        selectedDailyDay = Mathf.Clamp(day, 1, unlockedDailyDays);
        PlayerPrefs.SetInt("DailySelectedDay", selectedDailyDay);
        PlayerPrefs.Save();

        RecomputeDailyRoadmap();
        RefreshAllPanels();
    }

    private void NormalizeQueue(List<ChallengeDTO> queue)
    {
        if (queue == null) return;
        foreach (var challenge in queue)
        {
            NormalizeChallenge(challenge);
        }
    }

    private void NormalizeChallenge(ChallengeDTO challenge)
    {
    }

    public void ForceResetAllMissionProgress()
    {
        Debug.LogWarning("--- DEBUG: Forcing a full reset of all mission caches and progress! ---");

        PlayerPrefs.DeleteKey("MissionsDataCache");
        PlayerPrefs.DeleteKey("MissionsLastFetchTime");
        PlayerPrefs.DeleteKey("DailySelectedDay");

        try
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "missions_cache.json");
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
                Debug.Log($"[Mission] Deleted cache file at: {path}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Mission] Failed to delete cache file: {ex.Message}");
        }

        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.ResetState();
        }

        PlayerPrefs.Save();
        Debug.Log("[Mission] Finished resetting mission PlayerPrefs and cache file.");

        Debug_ResetMissionsOnStart = false;
    }

    private void RefreshAllPanels()
    {
        RecomputeDailyRoadmap();

        var activeDailyToTrack = GetVisibleMissions(dailyQueue);
        var activeWeeklyToTrack = GetVisibleMissions(weeklyQueue);
        var activeMonthlyToTrack = GetVisibleMissions(monthlyQueue);

        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.SetActiveMissions(activeDailyToTrack, activeWeeklyToTrack, activeMonthlyToTrack);
        }

        bool isDailyTab = DailyPanel != null && DailyPanel.activeInHierarchy;
        bool isWeeklyTab = WeeklyPanel != null && WeeklyPanel.activeInHierarchy;
        bool isMonthlyTab = MonthlyPanel != null && MonthlyPanel.activeInHierarchy;

        bool showDailyDone = isDailyTab && ShouldShowDailyAllCompletedMessage();
        bool showWeeklyDone = isWeeklyTab && (weeklyQueue == null || weeklyQueue.Count == 0 || weeklyQueue.All(c => IsMissionComplete(c)));
        bool showMonthlyDone = isMonthlyTab && (monthlyQueue == null || monthlyQueue.Count == 0 || monthlyQueue.All(c => IsMissionComplete(c)));

        bool showMessage = showDailyDone || showWeeklyDone || showMonthlyDone;
        SetDailyAllCompletedMessage(showMessage);

        if (showMessage)
        {
            if (DailyAllCompletedText != null)
            {
                if (showDailyDone) DailyAllCompletedText.text = DailyAllCompletedMessageText;
                else if (showWeeklyDone) DailyAllCompletedText.text = "All weekly tasks have been completed. Come back next week for more tasks.";
                else if (showMonthlyDone) DailyAllCompletedText.text = "All monthly tasks have been completed. Come back next month for more tasks.";
            }

            bool hasMessageUI = DailyAllCompletedMessage != null || DailyAllCompletedText != null;
            if (hasMessageUI)
            {
                if (showDailyDone) HideAllChildren(DailyTaskContainer);
                else if (showWeeklyDone) HideAllChildren(WeeklyTaskContainer);
                else if (showMonthlyDone) HideAllChildren(MonthlyTaskContainer);
            }
        }

        RefreshPanel(DailyTaskContainer, dailyQueue, !showDailyDone);
        RefreshPanel(WeeklyTaskContainer, weeklyQueue, !showWeeklyDone);
        RefreshPanel(MonthlyTaskContainer, monthlyQueue, !showMonthlyDone);

        // The bonus card is a single shared GameObject - only whichever tab is
        // currently open drives its text/progress/reward values.
        if (isWeeklyTab) RefreshWeeklyBonusCard(showWeeklyDone);
        else if (isMonthlyTab) RefreshMonthlyBonusCard(showMonthlyDone);
        else RefreshDailyBonusCard(showDailyDone);
    }

    // Shows progress toward claiming every task for the selected day (e.g. "2/3")
    // and, once all of them are claimed, lets the player claim an extra bonus
    // reward. Claiming the bonus is what actually advances the roadmap to the
    // next day - claiming the last individual task alone does not.
    private void RefreshDailyBonusCard(bool hideForAllCompletedMessage)
    {
        if (DailyBonusItem == null) return;

        SetBonusItemPositionY(DailyBonusPositionY);

        var dayDto = dailyDays != null ? dailyDays.FirstOrDefault(d => d != null && d.day == selectedDailyDay) : null;
        if (hideForAllCompletedMessage || dayDto == null || dayDto.challenges == null || dayDto.challenges.Length == 0)
        {
            DailyBonusItem.gameObject.SetActive(false);
            return;
        }

        int total = dayDto.challenges.Length;
        int completed = dayDto.challenges.Count(ch => ch != null && IsMissionComplete(ch));
        bool bonusClaimed = IsDailyBonusClaimed(selectedDailyDay);

        DailyBonusItem.gameObject.SetActive(true);
        DailyBonusItem.SetData(DailyBonusTitle, completed, total, DailyBonusRewardCoins, bonusClaimed);

        int dayForClaim = selectedDailyDay;
        DailyBonusItem.OnClaimRequested = bonusClaimed ? null : () => OnDailyBonusClaimed(dayForClaim);
    }

    private void OnDailyBonusClaimed(int day)
    {
        if (!AreAllDailyTasksClaimed(day))
        {
            Debug.Log($"[Mission] Daily bonus for day {day} isn't claimable yet - not all tasks are claimed.");
            return;
        }

        if (IsDailyBonusClaimed(day))
        {
            Debug.Log($"[Mission] Daily bonus for day {day} was already claimed.");
            return;
        }

        Debug.Log($"[Mission] Claiming daily bonus for day {day}: +{DailyBonusRewardCoins} coins.");
        MarkDailyBonusClaimed(day);
        AwardBonusCoins(DailyBonusRewardCoins);

        // The day now counts as fully complete, so advance the roadmap.
        SelectDailyDay(GetDailyActiveDay(), true);
    }

    private bool IsWeeklyBonusClaimed() => PlayerPrefs.HasKey(WeeklyBonusClaimedKey);
    private bool IsMonthlyBonusClaimed() => PlayerPrefs.HasKey(MonthlyBonusClaimedKey);

    private void RefreshWeeklyBonusCard(bool hideForAllCompletedMessage)
    {
        if (DailyBonusItem == null) return;

        SetBonusItemPositionY(WeeklyMonthlyBonusPositionY);

        if (hideForAllCompletedMessage || weeklyQueue == null || weeklyQueue.Count == 0)
        {
            DailyBonusItem.gameObject.SetActive(false);
            return;
        }

        int total = weeklyQueue.Count;
        int completed = weeklyQueue.Count(c => IsMissionComplete(c));
        bool bonusClaimed = IsWeeklyBonusClaimed();

        DailyBonusItem.gameObject.SetActive(true);
        DailyBonusItem.SetData(WeeklyBonusTitle, completed, total, WeeklyBonusRewardCoins, bonusClaimed);
        DailyBonusItem.OnClaimRequested = bonusClaimed ? null : () => OnWeeklyBonusClaimed();
    }

    private void RefreshMonthlyBonusCard(bool hideForAllCompletedMessage)
    {
        if (DailyBonusItem == null) return;

        SetBonusItemPositionY(WeeklyMonthlyBonusPositionY);

        if (hideForAllCompletedMessage || monthlyQueue == null || monthlyQueue.Count == 0)
        {
            DailyBonusItem.gameObject.SetActive(false);
            return;
        }

        int total = monthlyQueue.Count;
        int completed = monthlyQueue.Count(c => IsMissionComplete(c));
        bool bonusClaimed = IsMonthlyBonusClaimed();

        DailyBonusItem.gameObject.SetActive(true);
        DailyBonusItem.SetData(MonthlyBonusTitle, completed, total, MonthlyBonusRewardCoins, bonusClaimed);
        DailyBonusItem.OnClaimRequested = bonusClaimed ? null : () => OnMonthlyBonusClaimed();
    }

    private void OnWeeklyBonusClaimed()
    {
        if (weeklyQueue == null || weeklyQueue.Count == 0 || weeklyQueue.Any(c => !IsMissionComplete(c)))
        {
            Debug.Log("[Mission] Weekly bonus isn't claimable yet - not all weekly tasks are claimed.");
            return;
        }

        if (IsWeeklyBonusClaimed())
        {
            Debug.Log("[Mission] Weekly bonus was already claimed.");
            return;
        }

        Debug.Log($"[Mission] Claiming weekly bonus: +{WeeklyBonusRewardCoins} coins.");
        PlayerPrefs.SetInt(WeeklyBonusClaimedKey, 1);
        PlayerPrefs.Save();
        AwardBonusCoins(WeeklyBonusRewardCoins);
        RefreshAllPanels();
    }

    private void OnMonthlyBonusClaimed()
    {
        if (monthlyQueue == null || monthlyQueue.Count == 0 || monthlyQueue.Any(c => !IsMissionComplete(c)))
        {
            Debug.Log("[Mission] Monthly bonus isn't claimable yet - not all monthly tasks are claimed.");
            return;
        }

        if (IsMonthlyBonusClaimed())
        {
            Debug.Log("[Mission] Monthly bonus was already claimed.");
            return;
        }

        Debug.Log($"[Mission] Claiming monthly bonus: +{MonthlyBonusRewardCoins} coins.");
        PlayerPrefs.SetInt(MonthlyBonusClaimedKey, 1);
        PlayerPrefs.Save();
        AwardBonusCoins(MonthlyBonusRewardCoins);
        RefreshAllPanels();
    }

    private void AwardBonusCoins(int amount)
    {
        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(amount);
        }
        else
        {
            ProgressDataManager.EnsureInstance().AddCoins(amount);
        }

        var uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            uiManager.UpdateCurrencyUI();
        }
    }

    private void SetBonusItemPositionY(float y)
    {
        if (DailyBonusItem == null) return;

        RectTransform rectTransform = DailyBonusItem.transform as RectTransform;
        if (rectTransform == null) return;

        Vector2 anchoredPosition = rectTransform.anchoredPosition;
        anchoredPosition.y = y;
        rectTransform.anchoredPosition = anchoredPosition;
    }

    private List<ChallengeDTO> GetVisibleMissions(List<ChallengeDTO> queue)
    {
        if (queue == null) return new List<ChallengeDTO>();
        return queue.Where(c => !IsMissionComplete(c)).Take(3).ToList();
    }

    private void RefreshPanel(Transform container, List<ChallengeDTO> queue, bool includeClaimedFallback)
    {
        if (container == null) return;

        int totalInQueue = queue != null ? queue.Count : 0;
        int slotCount = Mathf.Min(3, totalInQueue);
        
        Debug.Log($"[Mission] RefreshPanel for {container.name}: queueCount={totalInQueue} slotCount={slotCount} includeFallback={includeClaimedFallback}");

        if (slotCount <= 0)
        {
            for (int i = container.childCount - 1; i >= 0; i--) Destroy(container.GetChild(i).gameObject);
            return;
        }

        var active = queue.Where(c => !IsMissionComplete(c)).ToList();
        var claimed = queue.Where(c => IsMissionComplete(c)).ToList();

        var visibleMissions = new List<ChallengeDTO>();
        visibleMissions.AddRange(active.Take(slotCount));

        if (includeClaimedFallback && visibleMissions.Count < slotCount && claimed.Count > 0)
        {
            int need = slotCount - visibleMissions.Count;
            var tailClaimed = claimed.Skip(Mathf.Max(0, claimed.Count - need)).Take(need);
            visibleMissions.AddRange(tailClaimed);
        }

        // Ensure we have enough children in the container
        int currentChildCount = container.childCount;
        int neededCount = slotCount;

        // Destroy excess children if any
        for (int i = currentChildCount - 1; i >= neededCount; i--)
        {
            Destroy(container.GetChild(i).gameObject);
        }

        // Update or Create children
        for (int i = 0; i < neededCount; i++)
        {
            var challenge = i < visibleMissions.Count ? visibleMissions[i] : null;
            GameObject taskGO;
            
            if (i < currentChildCount)
            {
                taskGO = container.GetChild(i).gameObject;
            }
            else
            {
                taskGO = Instantiate(TaskPrefab, container);
            }

            taskGO.SetActive(challenge != null);
            if (challenge == null) continue;
            MissionItemUI missionItem = taskGO.GetComponent<MissionItemUI>();

            int playerProgress = 0;
            if (MissionProgressManager.Instance != null)
            {
                playerProgress = MissionProgressManager.Instance.GetMissionProgress(challenge);
            }

            Sprite entityIcon = GetEntityIcon(challenge.entityType, challenge.entity);
            bool claimedMission = IsMissionComplete(challenge);
            int displayProgress = claimedMission ? challenge.target : playerProgress;
            missionItem.SetData(challenge.title, displayProgress, challenge.target, challenge.rewardCoins, claimedMission, entityIcon);
            
            // Link the claim requested delegate to our manager logic
            // Use a local variable to capture the specific challenge for this UI item
            var currentChallenge = challenge;
            missionItem.OnClaimRequested = claimedMission ? null : () => OnMissionClaimed(currentChallenge, container, queue);
            missionItem.OnSkipAdRequested = claimedMission ? null : () => OnSkipTaskWithAd(currentChallenge);
        }
    }

    private void OnSkipTaskWithAd(ChallengeDTO challenge)
    {
        if (challenge == null || MissionProgressManager.Instance == null) return;

        if (GoogleAdsManager.Instance == null)
        {
            Debug.LogWarning("[Mission] GoogleAdsManager not found; cannot show rewarded ad to skip task.");
            return;
        }

        GoogleAdsManager.Instance.ShowRewardedAd2(success =>
        {
            if (!success)
            {
                Debug.Log($"[Mission] Rewarded ad not completed; task '{challenge.title}' was not skipped.");
                return;
            }

            Debug.Log($"[Mission] Rewarded ad completed. Marking task '{challenge.title}' progress as complete.");
            MissionProgressManager.Instance.CompleteChallengeProgress(challenge);
            RefreshAllPanels();
        }, false);
    }

    private bool ShouldShowDailyAllCompletedMessage()
    {
        if (dailyQueue == null || dailyQueue.Count == 0) return false;
        if (dailyQueue.Any(c => !IsMissionComplete(c))) return false;
        
        // Show if all unlocked days are complete
        for (int day = 1; day <= unlockedDailyDays; day++)
        {
            if (!IsDailyDayComplete(day)) return false;
        }
        
        return true;
    }

    private void SetDailyAllCompletedMessage(bool show)
    {
        if (DailyAllCompletedMessage != null) DailyAllCompletedMessage.SetActive(show);
    }

    private void HideAllChildren(Transform container)
    {
        if (container == null) return;
        for (int i = 0; i < container.childCount; i++)
        {
            var child = container.GetChild(i);
            if (child != null) child.gameObject.SetActive(false);
        }
    }

    private static DateTime ParseUtcDateOrDefault(string dateString)
    {
        if (string.IsNullOrEmpty(dateString)) return default(DateTime);

        DateTime dt;
        if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out dt))
            return dt.Date;

        return default(DateTime);
    }

    public void OnMissionClaimed(ChallengeDTO challenge, Transform container, List<ChallengeDTO> queue)
    {
        if (MissionProgressManager.Instance == null) return;

        int currentProgress = MissionProgressManager.Instance.GetMissionProgress(challenge);
        Debug.Log($"[Mission] OnMissionClaimed: challenge='{challenge.title}', progress={currentProgress}, target={challenge.target}");

        if (currentProgress < challenge.target)
        {
            Debug.Log($"[Mission] Cannot claim mission '{challenge.title}': Progress {currentProgress}/{challenge.target}");
            return;
        }

        Debug.Log($"[Mission] Marking mission '{challenge.challengeId}' as complete and adding reward {challenge.rewardCoins}");
        MarkMissionAsComplete(challenge.challengeId);
        
        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(challenge.rewardCoins);
        }
        else
        {
            ProgressDataManager.EnsureInstance().AddCoins(challenge.rewardCoins);
        }

        // Play coin sound when reward is claimed
        if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
            GameManager.gm.coinSoundClip.Play();

        // Force a UI refresh in case events were missed
        var uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            uiManager.UpdateCurrencyUI();
        }

        // When a mission is claimed, we should reset its progress in the manager 
        // so it doesn't stay at 'completed' for the next time it appears.
        MissionProgressManager.Instance.ResetProgressForChallenge(challenge);

        // If it's a Weekly or Monthly mission, check if we need to reset progress
        // because the user claimed the last task.
        if (queue == weeklyQueue || queue == monthlyQueue)
        {
            // If all 6 missions are complete, they will naturally be refreshed by the backend
            // or we can force a refresh check here.
            StartCoroutine(FetchAndRefreshMissions());
        }

        // Claiming the last individual task does NOT advance the day by itself -
        // IsDailyDayComplete now also requires the daily bonus to be claimed, so
        // this just refreshes the view and lets RefreshDailyBonusCard() show the
        // bonus as claimable. The actual day advance happens in OnDailyBonusClaimed.
        if (IsDailyDayComplete(selectedDailyDay))
        {
            Debug.Log($"[Mission] Day {selectedDailyDay} is now complete. Auto-advancing to the next day.");
            SelectDailyDay(GetDailyActiveDay(), true);
        }
        else
        {
            RefreshAllPanels();
        }
    }

    // --- Placeholder Functions for Progress Tracking ---

    private int GetPlayerProgress(string challengeId)
    {
        // In a real game, you would fetch this from a save file or a progress manager
        // For testing, we can return a mock value.
        if (challengeId == "69a3ede367eea95a80ab96e9") return 5; // Example: "Use OVEN 5 times" is complete
        return 0;
    }

    private bool IsMissionComplete(ChallengeDTO challenge)
    {
        if (challenge == null || string.IsNullOrEmpty(challenge.challengeId)) return false;
        
        // Check against a list of claimed mission IDs
        return PlayerPrefs.HasKey("MissionClaimed_" + challenge.challengeId);
    }

    private void MarkMissionAsComplete(string challengeId)
    {
        PlayerPrefs.SetInt("MissionClaimed_" + challengeId, 1);
        PlayerPrefs.Save();
    }

    private Sprite GetEntityIcon(MissionEntityType entityType, int entityCode)
    {
        return null;
    }

    private string GetSampleJsonResponse()
    {
        return @"{
            ""success"": true,
            ""data"": {
                ""daily"": {
                    ""_id"": ""daily_period_id"",
                    ""days"": [
                        {
                            ""day"": 1,
                            ""challenges"": [
                                { ""challengeId"": ""d1_1"", ""title"": ""Roll 5 Sixes"", ""slot"": 1, ""taskType"": 8010, ""target"": 5, ""rewardCoins"": 50, ""difficulty"": 8100 }
                            ]
                        }
                    ]
                }
            }
        }";
    }

    public void UpdateRoadmap(int completedDays) { }

    public void OpenMissionPanel()
    {
        if (MissionPanel != null) MissionPanel.SetActive(true);
        ShowDailyTab();

        // Always load from cache first. This populates currentResponse if cache exists.
        LoadMissionsFromCache();

        // If the cache was empty or is expired, trigger a background fetch.
        // The OnMissionsCacheUpdated event will handle the refresh when data arrives.
        if (currentResponse == null || IsRefreshNeeded())
        {
            StartCoroutine(FetchAndRefreshMissions());
        }

        // Only select if we already have daily data.
        // If not, HandleMissionsCacheUpdated will take care of it when data arrives.
        if (dailyDays != null && dailyDays.Length > 0)
        {
            SelectDailyDay(GetDailyActiveDay(), true);
        }
        
        // Refresh panels to show latest progress data when opening mission panel!
        RefreshAllPanels();
    }

    private IEnumerator FetchAndRefreshMissions()
    {
        if (isFetchingMissions)
        {
            Debug.LogWarning("[Mission] FetchAndRefreshMissions called while a fetch was already in progress. Ignoring.");
            yield break;
        }

        isFetchingMissions = true;
        try
        {
            yield return BackgroundFetchAndCacheMissions();
        }
        finally
        {
            isFetchingMissions = false;
        }
    }

    public void CloseMissionPanel()
    {
        if (MissionPanel != null) MissionPanel.SetActive(false);
    }

    public void ShowDailyTab()
    {
        SetPanelActive(DailyPanel, true);
        SetPanelActive(WeeklyPanel, false);
        SetPanelActive(MonthlyPanel, false);
        SetPanelActive(RoadmapHeader, true); // Show roadmap for daily missions
        
        UpdateTabVisuals(DailyTabButton, true);
        UpdateTabVisuals(WeeklyTabButton, false);
        UpdateTabVisuals(MonthlyTabButton, false);

        RefreshAllPanels(); // Ensure the completion message is correctly toggled for this tab
    }

    public void ShowWeeklyTab()
    {
        SetPanelActive(DailyPanel, false);
        SetPanelActive(WeeklyPanel, true);
        SetPanelActive(MonthlyPanel, false);
        SetPanelActive(RoadmapHeader, false); // Hide roadmap for weekly missions

        UpdateTabVisuals(DailyTabButton, false);
        UpdateTabVisuals(WeeklyTabButton, true);
        UpdateTabVisuals(MonthlyTabButton, false);

        RefreshAllPanels(); // Ensure the completion message is correctly toggled for this tab
    }

    public void ShowMonthlyTab()
    {
        SetPanelActive(DailyPanel, false);
        SetPanelActive(WeeklyPanel, false);
        SetPanelActive(MonthlyPanel, true);
        SetPanelActive(RoadmapHeader, false); 

        UpdateTabVisuals(DailyTabButton, false);
        UpdateTabVisuals(WeeklyTabButton, false);
        UpdateTabVisuals(MonthlyTabButton, true);

        RefreshAllPanels(); // Ensure the completion message is correctly toggled for this tab
    }

    private void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }

    private void UpdateTabVisuals(Button tabButton, bool active)
    {
        if (tabButton == null) return;
        
        Image img = tabButton.GetComponent<Image>();
        if (img != null)
        {
            if (active && ActiveTabSprite != null) img.sprite = ActiveTabSprite;
            else if (!active && InactiveTabSprite != null) img.sprite = InactiveTabSprite;
            
            img.color = active ? ActiveTabColor : InactiveTabColor;
        }

        // Optional: Scale effect or different font weight
        tabButton.transform.localScale = active ? Vector3.one * 1.05f : Vector3.one;
    }
}
