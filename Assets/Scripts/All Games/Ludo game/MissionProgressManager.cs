using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

public class MissionProgressManager : MonoBehaviour
{
    private static MissionProgressManager _instance;
    private const string ProgressPrefix = "MissionProgressC_";
    private const string ClaimedPrefix  = "MissionClaimed_";

    public static MissionProgressManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<MissionProgressManager>();
                if (_instance == null)
                {
                    var go = new GameObject("[MissionProgressManager]");
                    _instance = go.AddComponent<MissionProgressManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    private readonly Dictionary<TaskType, List<string>> _dailyMap   = new Dictionary<TaskType, List<string>>();
    private readonly Dictionary<TaskType, List<string>> _weeklyMap  = new Dictionary<TaskType, List<string>>();
    private readonly Dictionary<TaskType, List<string>> _monthlyMap = new Dictionary<TaskType, List<string>>();

    private List<ChallengeDTO> _activeDailyMissions   = new List<ChallengeDTO>();
    private List<ChallengeDTO> _activeWeeklyMissions  = new List<ChallengeDTO>();
    private List<ChallengeDTO> _activeMonthlyMissions = new List<ChallengeDTO>();

    public event Action OnAnyProgressChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() { var _ = Instance; }

    public static void EnsureInstance() { var _ = Instance; }

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        MissionUIManager.OnMissionsCacheUpdated += Reload;
        LoadTrackingData();
    }

    private void OnDestroy() => MissionUIManager.OnMissionsCacheUpdated -= Reload;
    private void Reload() => LoadTrackingData();

    private void LoadTrackingData()
    {
        _dailyMap.Clear();
        _weeklyMap.Clear();
        _monthlyMap.Clear();

        MissionsApiResponse resp = ParseMissionsJson();
        if (resp?.data == null) return;

        int todayDay = TodayDayOfWeek();

        if (resp.data.daily?.days != null)
        {
            DayChallengesDTO activeDay = null;

            for (int d = 1; d <= todayDay; d++)
            {
                var dto = resp.data.daily.days.FirstOrDefault(x => x != null && x.day == d);
                if (dto?.challenges == null || dto.challenges.Length == 0) continue;
                bool allClaimed = dto.challenges.All(c => IsClaimed(c.challengeId));
                if (!allClaimed) { activeDay = dto; break; }
            }

            if (activeDay == null)
                activeDay = resp.data.daily.days
                    .Where(d => d != null && d.day <= todayDay && d.challenges != null)
                    .OrderByDescending(d => d.day).FirstOrDefault();

            if (activeDay?.challenges != null)
            {
                _activeDailyMissions = activeDay.challenges
                    .OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
                foreach (var c in _activeDailyMissions)
                    MapAdd(_dailyMap, c.taskType, c.challengeId);
            }
        }

        if (resp.data.weekly?.days?.Length > 0 && resp.data.weekly.days[0]?.challenges != null)
        {
            _activeWeeklyMissions = resp.data.weekly.days[0].challenges
                .OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
            foreach (var c in _activeWeeklyMissions)
                MapAdd(_weeklyMap, c.taskType, c.challengeId);
        }

        if (resp.data.monthly?.days?.Length > 0 && resp.data.monthly.days[0]?.challenges != null)
        {
            _activeMonthlyMissions = resp.data.monthly.days[0].challenges
                .OrderBy(c => c.slot).ThenBy(c => (int)c.difficulty).ToList();
            foreach (var c in _activeMonthlyMissions)
                MapAdd(_monthlyMap, c.taskType, c.challengeId);
        }
    }

    private static MissionsApiResponse ParseMissionsJson()
    {
        string json = MissionUIManager.ReadCachedMissionsJsonStatic();
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var r = JsonUtility.FromJson<MissionsApiResponse>(MissionUIManager.SanitizeMissionsJson(json));
                if (r != null) { NormalizeFlatList(r); if (r.data != null) return r; }
            }
            catch { }
        }

        TextAsset asset = Resources.Load<TextAsset>("MissionData");
        if (asset != null)
        {
            try
            {
                var r = JsonUtility.FromJson<MissionsApiResponse>(MissionUIManager.SanitizeMissionsJson(asset.text));
                if (r != null) { NormalizeFlatList(r); return r; }
            }
            catch { }
        }

        return null;
    }

    private static void NormalizeFlatList(MissionsApiResponse r)
    {
        if (r.data != null && r.data.daily != null) return;
        if (r.challenges == null || r.challenges.Length == 0) return;

        var all = r.challenges.ToList();
        int perDay = Mathf.Max(1, Mathf.CeilToInt(all.Count / 7f));
        var days = new List<DayChallengesDTO>();
        for (int d = 1; d <= 7; d++)
        {
            var slice = all.Skip((d - 1) * perDay).Take(perDay).ToArray();
            if (slice.Length > 0) days.Add(new DayChallengesDTO { day = d, challenges = slice });
        }
        r.data = new MissionsData
        {
            daily   = new MissionPeriodDTO { days = days.ToArray() },
            weekly  = new MissionPeriodDTO { days = new[] { new DayChallengesDTO { day = 1, challenges = r.challenges.Take(6).ToArray() } } },
            monthly = new MissionPeriodDTO { days = new[] { new DayChallengesDTO { day = 1, challenges = r.challenges.Take(6).ToArray() } } }
        };
    }

    private void Track(TaskType type, int delta)
    {
        if (_dailyMap.Count == 0 && _weeklyMap.Count == 0 && _monthlyMap.Count == 0)
            LoadTrackingData();

        bool changed = false;
        changed |= ApplyDelta(_dailyMap,   type, delta);
        changed |= ApplyDelta(_weeklyMap,  type, delta);
        changed |= ApplyDelta(_monthlyMap, type, delta);

        SyncMirror(_activeDailyMissions,   type, delta);
        SyncMirror(_activeWeeklyMissions,  type, delta);
        SyncMirror(_activeMonthlyMissions, type, delta);

        if (changed) PlayerPrefs.Save();
    }

    private bool ApplyDelta(Dictionary<TaskType, List<string>> map, TaskType type, int delta)
    {
        if (!map.TryGetValue(type, out var ids)) return false;
        foreach (var id in ids)
            PlayerPrefs.SetInt(ProgressPrefix + id, Mathf.Max(0, PlayerPrefs.GetInt(ProgressPrefix + id, 0) + delta));
        return ids.Count > 0;
    }

    private static void SyncMirror(List<ChallengeDTO> list, TaskType type, int delta)
    {
        foreach (var m in list)
            if (m.taskType == type)
                m.currentProgress = Mathf.Max(0, m.currentProgress + delta);
    }

    private static void MapAdd(Dictionary<TaskType, List<string>> map, TaskType type, string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!map.TryGetValue(type, out var list)) { list = new List<string>(); map[type] = list; }
        if (!list.Contains(id)) list.Add(id);
    }

    public void OnRollSix()        { Track(TaskType.ROLL_SIX,   1); OnAnyProgressChanged?.Invoke(); }
    public void OnPawnCaptured()   { Track(TaskType.KILL_PAWN,  1); OnAnyProgressChanged?.Invoke(); }
    public void OnPawnReachedHome(){ Track(TaskType.REACH_HOME, 1); OnAnyProgressChanged?.Invoke(); }
    public void OnGamePlayed()     { Track(TaskType.PLAY_GAME,  1); OnAnyProgressChanged?.Invoke(); }
    public void OnGameWon()        { Track(TaskType.WIN_GAME,   1); OnAnyProgressChanged?.Invoke(); }

    public void SetActiveMissions(List<ChallengeDTO> daily, List<ChallengeDTO> weekly, List<ChallengeDTO> monthly)
    {
        _activeDailyMissions   = daily   ?? new List<ChallengeDTO>();
        _activeWeeklyMissions  = weekly  ?? new List<ChallengeDTO>();
        _activeMonthlyMissions = monthly ?? new List<ChallengeDTO>();

        foreach (var m in _activeDailyMissions)   m.currentProgress = GetProgress(m.challengeId);
        foreach (var m in _activeWeeklyMissions)  m.currentProgress = GetProgress(m.challengeId);
        foreach (var m in _activeMonthlyMissions) m.currentProgress = GetProgress(m.challengeId);

        _dailyMap.Clear(); _weeklyMap.Clear(); _monthlyMap.Clear();
        foreach (var m in _activeDailyMissions)   MapAdd(_dailyMap,   m.taskType, m.challengeId);
        foreach (var m in _activeWeeklyMissions)  MapAdd(_weeklyMap,  m.taskType, m.challengeId);
        foreach (var m in _activeMonthlyMissions) MapAdd(_monthlyMap, m.taskType, m.challengeId);
    }

    public int GetMissionProgress(ChallengeDTO challenge)
    {
        if (challenge == null) return 0;
        return GetProgress(challenge.challengeId);
    }

    public List<ChallengeDTO> GetActiveMissions(PeriodType period)
    {
        return period switch
        {
            PeriodType.DAILY   => _activeDailyMissions,
            PeriodType.WEEKLY  => _activeWeeklyMissions,
            PeriodType.MONTHLY => _activeMonthlyMissions,
            _                  => new List<ChallengeDTO>()
        };
    }

    public void CompleteChallengeProgress(ChallengeDTO c)
    {
        if (c == null) return;
        PlayerPrefs.SetInt(ProgressPrefix + c.challengeId, c.target);
        PlayerPrefs.Save();
        c.currentProgress = c.target;
        OnAnyProgressChanged?.Invoke();
    }

    public void ResetProgressForChallenge(ChallengeDTO c)
    {
        if (c == null) return;
        PlayerPrefs.DeleteKey(ProgressPrefix + c.challengeId);
        PlayerPrefs.Save();
        c.currentProgress = 0;
        OnAnyProgressChanged?.Invoke();
    }

    public void ResetState()
    {
        _activeDailyMissions.Clear();
        _activeWeeklyMissions.Clear();
        _activeMonthlyMissions.Clear();
        _dailyMap.Clear();
        _weeklyMap.Clear();
        _monthlyMap.Clear();
        LoadTrackingData();
    }

    public bool HasUnclaimedMissions()
    {
        MissionsApiResponse resp = ParseMissionsJson();
        if (resp?.data == null) return false;
        foreach (var period in new[] { resp.data.daily, resp.data.weekly, resp.data.monthly })
        {
            if (period?.days == null) continue;
            foreach (var day in period.days)
                if (day?.challenges != null)
                    foreach (var c in day.challenges)
                        if (!IsClaimed(c.challengeId) && GetProgress(c.challengeId) >= c.target)
                            return true;
        }
        return false;
    }

    private static int  GetProgress(string id) => PlayerPrefs.GetInt(ProgressPrefix + id, 0);
    private static bool IsClaimed(string id)   => PlayerPrefs.HasKey(ClaimedPrefix + id);

    private static int TodayDayOfWeek()
    {
        int d = (int)DateTime.UtcNow.DayOfWeek;
        return d == 0 ? 7 : d;
    }
}
