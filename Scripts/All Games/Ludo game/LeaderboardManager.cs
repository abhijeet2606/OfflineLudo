using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class LeaderboardTierData
{
    public string tierName;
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
    public Text tierTitleText;
    public Transform contentParent;
    public LeaderboardRowUI rowPrefab;
    
    [Header("Settings")]
    public string jsonFileName = "LeaderboardData";
    
    private LeaderboardRootData allData;

    private void Start()
    {
        LoadAllData();
        // Load default tier
        ShowTier("Bronze");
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
    /// Call this from a button click or tier selector to switch between tiers.
    /// </summary>
    public void ShowTier(string tierName)
    {
        if (allData == null || allData.tiers == null) 
        {
            Debug.LogError("No leaderboard data loaded.");
            return;
        }

        LeaderboardTierData tier = allData.tiers.Find(t => t.tierName.ToLower() == tierName.ToLower());
        if (tier != null)
        {
            PopulateLeaderboard(tier);
        }
        else
        {
            Debug.LogWarning("Tier not found: " + tierName);
        }
    }

    private void PopulateLeaderboard(LeaderboardTierData tier)
    {
        if (tierTitleText != null) tierTitleText.text = tier.tierName;

        // Clear existing rows
        foreach (Transform child in contentParent)
        {
            Destroy(child.gameObject);
        }

        // Instantiate new rows
        if (rowPrefab != null && contentParent != null)
        {
            for (int i = 0; i < tier.entries.Count; i++)
            {
                LeaderboardRowUI row = Instantiate(rowPrefab, contentParent);
                row.SetData(tier.entries[i]);
                
                // Highlight the first player (top rank)
                row.SetHighlighted(i == 0); 
            }
        }
        else
        {
            Debug.LogError("LeaderboardManager: rowPrefab or contentParent is not assigned!");
        }
    }
}
