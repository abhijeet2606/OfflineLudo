using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class ProgressDataManager : MonoBehaviour
{
    public static ProgressDataManager Instance;
    private const string TrophiesKey = "Trophies";

    [Serializable]
    public class ProgressSnapshot
    {
        public int level = 1;
        public int coins = 1000;
        public int winStreak = 0;
    }

    [Serializable]
    private class Bundle
    {
        public ProgressSnapshot snapshot;
        public long lastSavedUtc;
        public string schema = "progress_bundle_v2_ludo";
    }

    public bool Log = true;

    public event Action<ProgressSnapshot> OnSnapshotChanged;

    private readonly object gate = new object();
    private Bundle bundle;

    public static ProgressDataManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("ProgressDataManager");
        Instance = go.AddComponent<ProgressDataManager>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    // Fires automatically before the very first scene loads — no dependency on any
    // button, panel, or gameplay script touching these singletons first.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapAtLaunch()
    {
        EnsureInstance();
        MissionProgressManager.EnsureInstance();
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        LoadOrCreate();
        PublishAll();
    }


    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus) return;
        SaveBundle();
    }

    private void OnApplicationQuit()
    {
        SaveBundle();
    }

    public ProgressSnapshot GetSnapshotCopy()
    {
        lock (gate)
        {
            return CloneSnapshot(bundle.snapshot);
        }
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;

        lock (gate)
        {
            if (bundle == null) LoadOrCreate();
            if (bundle.snapshot == null) bundle.snapshot = new ProgressSnapshot();

            int oldCoins = bundle.snapshot.coins;
            bundle.snapshot.coins = SafeAdd(oldCoins, amount);
            
            SaveBundleLocked();
        }

        PublishAll();
        if (Log) Debug.Log($"[Progress] Coins added local. amount={amount} coinsBefore={bundle.snapshot.coins - amount} coinsNow={bundle.snapshot.coins}");

        // Analytics: Track economy earn event
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackEconomy("earn", amount, "game", bundle.snapshot.coins);
    }

    public void AddTrophies(int amount)
    {
        lock (gate)
        {
            int currentTrophies = PlayerPrefs.GetInt(TrophiesKey, 0);
            int newTrophies = Math.Max(0, currentTrophies + amount);
            PlayerPrefs.SetInt(TrophiesKey, newTrophies);
            
            SaveBundleLocked();
        }

        PublishAll();
        if (Log) Debug.Log($"[Progress] Trophies updated. delta={amount} totalNow={PlayerPrefs.GetInt(TrophiesKey, 0)}");
    }

    public void ApplyLevelCompleted(int completedLevel, int coinsEarned, int newWinStreak, int trophiesEarned)
    {
        if (completedLevel <= 0) completedLevel = 1;
        if (coinsEarned < 0) coinsEarned = 0;
        if (newWinStreak < 0) newWinStreak = 0;

        lock (gate)
        {
            bundle.snapshot.level = Math.Max(bundle.snapshot.level, completedLevel + 1);
            bundle.snapshot.coins = SafeAdd(bundle.snapshot.coins, coinsEarned);
            bundle.snapshot.winStreak = newWinStreak;
            
            int currentTrophies = PlayerPrefs.GetInt(TrophiesKey, 0);
            PlayerPrefs.SetInt(TrophiesKey, Math.Max(0, currentTrophies + trophiesEarned));

            SaveBundleLocked();
        }

        if (MissionProgressManager.Instance != null)
        {
            MissionProgressManager.Instance.OnGameWon();
        }

        PublishAll();
        if (Log) Debug.Log($"[Progress] LevelComplete local. completedLevel={completedLevel} coinsEarned={coinsEarned} trophiesDelta={trophiesEarned}");
    }

    public void ApplyLevelFailed(int level, int trophiesDelta)
    {
        lock (gate)
        {
            int currentTrophies = PlayerPrefs.GetInt(TrophiesKey, 0);
            PlayerPrefs.SetInt(TrophiesKey, Math.Max(0, currentTrophies + trophiesDelta));

            SaveBundleLocked();
        }

        PublishAll();
        if (Log) Debug.Log($"[Progress] LevelFailed local. level={level} trophiesDelta={trophiesDelta}");
    }

    public bool TrySpendCoins(int amount, out string error)
    {
        error = null;
        if (amount <= 0)
        {
            error = "invalid amount";
            return false;
        }

        lock (gate)
        {
            if (bundle == null || bundle.snapshot == null)
            {
                error = "progress not ready";
                return false;
            }

            int current = bundle.snapshot.coins;
            if (current < amount)
            {
                error = "insufficient coins";
                return false;
            }

            bundle.snapshot.coins = current - amount;
            SaveBundleLocked();
        }

        PublishAll();

        // Analytics: Track economy spend event
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackEconomy("spend", amount, "game", bundle.snapshot.coins);

        return true;
    }

    /// <summary>
    /// Directly updates the local coin count.
    /// </summary>
    public void UpdateCoins(int totalCoins)
    {
        lock (gate)
        {
            if (bundle == null) LoadOrCreate();
            if (bundle.snapshot == null) bundle.snapshot = new ProgressSnapshot();
            
            int oldCoins = bundle.snapshot.coins;
            bundle.snapshot.coins = totalCoins;
            
            SaveBundleLocked();
            
            if (Log) Debug.Log($"[Progress] UpdateCoins: {oldCoins} -> {totalCoins}");
        }
        PublishAll();
    }

    private void PublishAll()
    {
        ProgressSnapshot snap;
        lock (gate)
        {
            snap = CloneSnapshot(bundle.snapshot);
            WriteSnapshotToPlayerPrefsLocked(bundle.snapshot);
        }

        OnSnapshotChanged?.Invoke(snap);
    }

    private void LoadOrCreate()
    {
        lock (gate)
        {
            if (bundle != null) return;

            bundle = LoadBundleLocked();
            if (bundle == null)
            {
                // First time initialization
                bundle = new Bundle
                {
                    snapshot = new ProgressSnapshot(),
                    lastSavedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                };
                
                // Explicitly set 1000 coins as starting amount for new users
                bundle.snapshot.coins = 1000;
                
                // Also set PlayerPrefs so UIManager sees it immediately
                PlayerPrefs.SetInt("TotalCoins", 1000);
                PlayerPrefs.Save();
                
                SaveBundleLocked();
            }
            else
            {
                if (PlayerPrefs.HasKey("TotalCoins"))
                {
                    bundle.snapshot.coins = PlayerPrefs.GetInt("TotalCoins", 1000);
                }
            }
        }
    }

    private void SaveBundle()
    {
        lock (gate)
        {
            SaveBundleLocked();
        }
    }

    private void SaveBundleLocked()
    {
        if (bundle == null) return;
        if (bundle.snapshot == null) bundle.snapshot = new ProgressSnapshot();

        bundle.lastSavedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        string json = JsonUtility.ToJson(bundle);
        string path = GetBundlePath();
        string tmp = path + ".tmp";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(tmp, json);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
        catch (Exception ex)
        {
            if (Log) Debug.LogError($"[Progress] Save failed. path={path} err={ex.GetType().Name}:{ex.Message}");
        }

        WriteSnapshotToPlayerPrefsLocked(bundle.snapshot);
        PlayerPrefs.Save();
    }

    private Bundle LoadBundleLocked()
    {
        string path = GetBundlePath();
        if (!File.Exists(path)) return null;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrEmpty(json)) return null;
            var loaded = JsonUtility.FromJson<Bundle>(json);
            if (loaded == null || loaded.snapshot == null) return null;
            return loaded;
        }
        catch (Exception ex)
        {
            if (Log) Debug.LogError($"[Progress] Load failed. path={path} err={ex.GetType().Name}:{ex.Message}");
            return null;
        }
    }

    private static ProgressSnapshot CloneSnapshot(ProgressSnapshot s)
    {
        if (s == null) return new ProgressSnapshot();
        return new ProgressSnapshot
        {
            level = s.level,
            coins = s.coins,
            winStreak = s.winStreak
        };
    }

    private static int SafeAdd(int a, int b)
    {
        long v = (long)a + b;
        if (v > int.MaxValue) return int.MaxValue;
        if (v < int.MinValue) return int.MinValue;
        return (int)v;
    }

    private static string GetBundlePath()
    {
        return Path.Combine(Application.persistentDataPath, "progress_bundle.json");
    }

    private static ProgressSnapshot ReadSnapshotFromPlayerPrefsLocked()
    {
        return new ProgressSnapshot
        {
            level = PlayerPrefs.GetInt("CurrentLevel", 1),
            coins = PlayerPrefs.GetInt("TotalCoins", 1000),
            winStreak = PlayerPrefs.GetInt("WinStreak", 0)
        };
    }

    private static void WriteSnapshotToPlayerPrefsLocked(ProgressSnapshot s)
    {
        if (s == null) return;
        PlayerPrefs.SetInt("CurrentLevel", Math.Max(1, s.level));
        PlayerPrefs.SetInt("TotalCoins", Math.Max(0, s.coins));
        PlayerPrefs.SetInt("WinStreak", Math.Max(0, s.winStreak));
    }
}
