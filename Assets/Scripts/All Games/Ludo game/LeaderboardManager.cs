using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class LeaderboardTierData
{
    public string tierName;
    public int minTrophies;
    public int maxTrophies;
    public List<LeaderboardPlayerData> entries;
}

[System.Serializable]
public class LeaderboardRootData
{
    public List<LeaderboardTierData> tiers;
}

public class LeaderboardManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject leaderboardPanel;
    public Text tierTitleText;
    public Transform contentParent;
    public ScrollRect scrollRect;
    public LeaderboardRowUI rowPrefab;
    
    [Header("Settings")]
    public string jsonFileName = "LeaderboardData";
    public string userAvatar = "Player1";
    public float scrollDuration = 0.1f;
    
    private LeaderboardRootData allData;

    private void Awake()
    {
        LoadAllData();
        SetupTierRanges();
    }

    private void OnEnable()
    {
        RefreshLeaderboard();
    }

    private void SetupTierRanges()
    {
        if (allData == null || allData.tiers == null) return;

        // Manually define the ranges as per TIERS constant provided
        foreach (var tier in allData.tiers)
        {
            switch (tier.tierName)
            {
                case "Bronze": tier.minTrophies = 0; tier.maxTrophies = 200; break;
                case "Silver": tier.minTrophies = 200; tier.maxTrophies = 500; break;
                case "Gold": tier.minTrophies = 500; tier.maxTrophies = 1000; break;
                case "Platinum": tier.minTrophies = 1000; tier.maxTrophies = 2000; break;
                case "Diamond": tier.minTrophies = 2000; tier.maxTrophies = 4000; break;
                case "Master": tier.minTrophies = 4000; tier.maxTrophies = 7000; break;
                case "Grandmaster": tier.minTrophies = 7000; tier.maxTrophies = int.MaxValue; break;
            }
        }
    }

    private void LoadAllData()
    {
        TextAsset jsonAsset = Resources.Load<TextAsset>(jsonFileName);
        if (jsonAsset != null)
        {
            try 
            {
                allData = JsonUtility.FromJson<LeaderboardRootData>(jsonAsset.text);
                Debug.Log("Leaderboard data loaded successfully.");
            }
            catch (System.Exception e)
            {
                Debug.LogError("Error parsing leaderboard JSON: " + e.Message);
            }
        }
        else
        {
            Debug.LogError("Failed to load leaderboard JSON from Resources: " + jsonFileName);
        }
    }

    /// <summary>
    /// Refreshes the leaderboard display based on current trophies.
    /// </summary>
    public void RefreshLeaderboard()
    {
        int userTrophies = PlayerPrefs.GetInt("Trophies", 0);
        
        if (allData == null) LoadAllData();
        SetupTierRanges();

        LeaderboardTierData userTier = GetTierByTrophies(userTrophies);
        if (userTier != null)
        {
            PopulateLeaderboardWithUser(userTier);
        }
        else
        {
            Debug.LogWarning("No tier found for " + userTrophies + " trophies.");
        }
    }

    /// <summary>
    /// Opens the leaderboard panel (if reference set) and refreshes data.
    /// </summary>
    public void OpenLeaderboard()
    {
        if (leaderboardPanel != null) leaderboardPanel.SetActive(true);
        RefreshLeaderboard();
    }

    private LeaderboardTierData GetTierByTrophies(int trophies)
    {
        if (allData == null || allData.tiers == null) return null;
        
        return allData.tiers.Find(t => trophies >= t.minTrophies && trophies < t.maxTrophies);
    }

    private void PopulateLeaderboardWithUser(LeaderboardTierData tier)
    {
        if (tier == null)
        {
            Debug.LogError("LeaderboardManager: Cannot populate with null tier!");
            return;
        }

        if (tierTitleText != null) tierTitleText.text = tier.tierName;

        if (contentParent == null)
        {
            Debug.LogError("LeaderboardManager: contentParent is not assigned!");
            return;
        }

        // Fetch current user data from storage
        string currentUserName = PlayerPrefs.GetString("PlayerName", "You");
        int currentUserTrophies = PlayerPrefs.GetInt("Trophies", 0);

        // Clear existing rows
        foreach (Transform child in contentParent)
        {
            Destroy(child.gameObject);
        }

        // Create a temporary list including the user
        List<LeaderboardPlayerData> displayEntries = new List<LeaderboardPlayerData>();
        if (tier.entries != null) displayEntries.AddRange(tier.entries);
        
        // Add user data
        LeaderboardPlayerData userData = new LeaderboardPlayerData {
            name = currentUserName,
            trophies = currentUserTrophies,
            avatarName = userAvatar
        };
        displayEntries.Add(userData);

        // Sort all entries by trophies to determine rank
        displayEntries.Sort((a, b) => b.trophies.CompareTo(a.trophies));

        // Re-assign ranks based on sorted position
        for (int i = 0; i < displayEntries.Count; i++)
        {
            displayEntries[i].rank = i + 1;
        }

        Debug.Log("LeaderboardManager: Instantiating " + displayEntries.Count + " rows for tier " + tier.tierName);

        // Instantiate rows
        int userRowIndex = -1;
        if (rowPrefab != null)
        {
            for (int i = 0; i < displayEntries.Count; i++)
            {
                var entry = displayEntries[i];
                LeaderboardRowUI row = Instantiate(rowPrefab, contentParent);
                row.SetData(entry);
                
                // Highlight if it's the user
                bool isUser = (entry.name == currentUserName && entry.trophies == currentUserTrophies);
                row.SetHighlighted(isUser);
                
                if (isUser) userRowIndex = i;
            }
            
            // Auto-scroll to user's position
            if (userRowIndex != -1)
            {
                StartCoroutine(ScrollToUser(userRowIndex, displayEntries.Count));
            }
        }
        else
        {
            Debug.LogError("LeaderboardManager: rowPrefab is not assigned!");
        }
    }

    private IEnumerator ScrollToUser(int index, int totalCount)
    {
        if (scrollRect == null || totalCount <= 1) yield break;

        // Force the layout to rebuild immediately so we have correct heights
        Canvas.ForceUpdateCanvases();
        
        if (scrollRect.content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        }

        // Small delay to ensure everything is ready
        yield return new WaitForSecondsRealtime(0.05f);
        
        // Start from the top
        float startPos = 1f;
        scrollRect.verticalNormalizedPosition = startPos;
        
        // Calculate target normalized position (0 is bottom, 1 is top)
        float targetPos = 1f - ((float)index / (totalCount - 1));
        targetPos = Mathf.Clamp01(targetPos);

        // Smooth scroll over duration
        float elapsed = 0f;
        while (elapsed < scrollDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / scrollDuration;
            
            // Use an easing function for a smoother look (SmoothStep)
            t = t * t * (3f - 2f * t);
            
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(startPos, targetPos, t);
            yield return null;
        }

        // Final snap to target to ensure accuracy
        scrollRect.verticalNormalizedPosition = targetPos;
        
        Debug.Log($"[Leaderboard] Smoothly scrolled to user at index {index}/{totalCount}. Target: {targetPos}");
    }

    public void ShowTier(string tierName)
    {
        if (allData == null || allData.tiers == null) return;
        LeaderboardTierData tier = allData.tiers.Find(t => t.tierName.ToLower() == tierName.ToLower());
        if (tier != null) PopulateLeaderboardWithUser(tier);
    }
}
