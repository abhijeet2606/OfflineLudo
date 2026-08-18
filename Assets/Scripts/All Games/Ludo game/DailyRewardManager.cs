using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach this to the Daily Login Panel (or any parent GameObject).
/// Drag all 7 Day GameObjects (that have DayRewardItem attached) into the
/// dayItems array in the Inspector.
///
/// Panel Priority Logic:
///  - If there is an UNCLAIMED reward today → show Daily Login Panel first,
///    hide Advertisement Panel until the player claims or closes.
///  - If already claimed today (or no reward available) → skip Daily Login
///    and show Advertisement Panel normally.
///
/// Streak Logic:
///  - Days before today's streak  → CLAIMED
///  - Today's day (unclaimed)     → CLAIM NOW
///  - Today's day (already claimed today) → CLAIMED
///  - Days after today's streak   → LOCKED
///  - After Day 7 is claimed, streak resets to Day 1 next day.
/// </summary>
public class DailyRewardManager : MonoBehaviour
{
    [Header("Day Items (Drag Day 1 to Day 7 here in order)")]
    public DayRewardItem[] dayItems;       // Assign all 7 in Inspector

    [Header("Panel References")]
    public GameObject dailyLoginPanel;     // This panel (Daily Login Panel)
    public GameObject advertisementPanel;  // The Ad panel that overlaps

    [Header("Status / Reward Panel")]
    public GameObject statusPanel;         // Panel shown after claiming (same as adsStatusPanel in SpinWheel)
    public Text       statusText;          // Text inside status panel e.g. "You got +50 coins!"
    public float      statusDisplayTime = 2.5f; // Seconds before auto-hide

    [Header("Optional - Coin Text to update on claim")]
    public Text totalCoinsText;            // Leave empty if not needed

    // PlayerPrefs keys
    private const string KEY_LAST_CLAIM_DATE  = "DailyReward_LastClaimDate";
    private const string KEY_CURRENT_DAY      = "DailyReward_CurrentDay";
    private const string KEY_CLAIMED_TODAY    = "DailyReward_ClaimedToday";
    private const string KEY_TOTAL_COINS      = "DailyReward_TotalCoins";

    [Header("Test Mode (Editor Only)")]
    public bool testMode    = false;  // Enable to bypass real date logic
    [Range(1, 7)]
    public int  testDay     = 1;      // Which day to simulate (1-7)
    public bool testClaimed = false;  // Simulate already claimed today?

    // -------------------------------------------------------
    private int  currentDay;      // 1-based (1 to 7)
    private bool claimedToday;    // has player already claimed today?
    private int  totalCoins;
    private Coroutine hideStatusCoroutine;

    // -------------------------------------------------------
    void Start()
    {
        if (testMode)
        {
            // Test mode: skip PlayerPrefs, use Inspector values directly
            ApplyTestMode();
        }
        else
        {
            LoadData();
            CheckDateAndUpdateStreak();
        }

        RefreshAllDays();
        UpdateCoinsDisplay();
        HandlePanelPriority();
    }

    void OnEnable()
    {
        // Skip OnEnable refresh if test mode — Start() handles it
        if (testMode) return;

        LoadData();
        CheckDateAndUpdateStreak();
        RefreshAllDays();
        UpdateCoinsDisplay();
    }

    // -------------------------------------------------------
    //  Apply test mode values directly (no PlayerPrefs read)
    // -------------------------------------------------------
    void ApplyTestMode()
    {
        currentDay   = Mathf.Clamp(testDay, 1, 7);
        claimedToday = testClaimed;
        totalCoins   = 0;  // Reset coins display in test
        Debug.Log("[DailyReward] TEST MODE — Day: " + currentDay + " | Claimed: " + claimedToday);
    }

    // -------------------------------------------------------
    //  Show Daily Login first if reward is unclaimed,
    //  otherwise go straight to Advertisement Panel
    // -------------------------------------------------------
    void HandlePanelPriority()
    {
        bool hasUnclaimedReward = !claimedToday;

        if (hasUnclaimedReward)
        {
            // Player has not claimed today — show Daily Login first
            if (dailyLoginPanel    != null) dailyLoginPanel.SetActive(true);
            if (advertisementPanel != null) advertisementPanel.SetActive(false);

            Debug.Log("[DailyReward] Unclaimed reward — showing Daily Login Panel first.");
        }
        else
        {
            // Already claimed today — hide Daily Login, show Ads normally
            if (dailyLoginPanel    != null) dailyLoginPanel.SetActive(false);
            if (advertisementPanel != null) advertisementPanel.SetActive(true);

            Debug.Log("[DailyReward] Already claimed today — showing Advertisement Panel.");
        }
    }

    // -------------------------------------------------------
    //  Load saved data from PlayerPrefs
    // -------------------------------------------------------
    void LoadData()
    {
        currentDay   = PlayerPrefs.GetInt(KEY_CURRENT_DAY, 1);
        claimedToday = PlayerPrefs.GetInt(KEY_CLAIMED_TODAY, 0) == 1;
        totalCoins   = PlayerPrefs.GetInt(KEY_TOTAL_COINS, 0);

        // Clamp just in case
        if (currentDay < 1) currentDay = 1;
        if (currentDay > 7) currentDay = 7;
    }

    // -------------------------------------------------------
    //  Check if a new day has passed since last claim
    // -------------------------------------------------------
    void CheckDateAndUpdateStreak()
    {
        string lastClaimDateStr = PlayerPrefs.GetString(KEY_LAST_CLAIM_DATE, "");

        if (string.IsNullOrEmpty(lastClaimDateStr))
        {
            // First time ever — Day 1, not claimed
            currentDay   = 1;
            claimedToday = false;
            return;
        }

        DateTime lastClaimDate = DateTime.Parse(lastClaimDateStr);
        DateTime today         = DateTime.Today;
        int daysDiff           = (today - lastClaimDate.Date).Days;

        if (daysDiff == 0)
        {
            // Same day — keep claimedToday as loaded
        }
        else if (daysDiff == 1)
        {
            // Next day — advance streak, reset claimed flag
            claimedToday = false;

            if (currentDay >= 7)
                currentDay = 1;   // Reset after day 7
            else
                currentDay++;
        }
        else if (daysDiff > 1)
        {
            // Missed a day — streak resets
            currentDay   = 1;
            claimedToday = false;
        }

        SaveData();
    }

    // -------------------------------------------------------
    //  Set the visual state of all 7 day cards
    // -------------------------------------------------------
    void RefreshAllDays()
    {
        for (int i = 0; i < dayItems.Length; i++)
        {
            DayRewardItem item    = dayItems[i];
            int           itemDay = i + 1;   // dayItems[0] = Day 1, etc.

            item.Initialize();

            if (itemDay < currentDay)
            {
                // Past day — always claimed
                item.SetState(DayRewardItem.DayState.Claimed, null);
            }
            else if (itemDay == currentDay)
            {
                if (claimedToday)
                    item.SetState(DayRewardItem.DayState.Claimed, null);
                else
                    item.SetState(DayRewardItem.DayState.ClaimNow, () => OnClaimClicked(item));
            }
            else
            {
                // Future day — locked
                item.SetState(DayRewardItem.DayState.Locked, null);
            }
        }
    }

    // -------------------------------------------------------
    //  Called when player clicks CLAIM NOW
    // -------------------------------------------------------
    void OnClaimClicked(DayRewardItem item)
    {
        if (claimedToday) return;

        int reward   = item.coinReward;
        claimedToday = true;
        totalCoins  += reward;

        // Always award coins — real mode and test mode
        AwardCoins(reward);

        if (!testMode)
        {
            // Save streak data to PlayerPrefs only in real mode
            PlayerPrefs.SetString(KEY_LAST_CLAIM_DATE, DateTime.Today.ToString("yyyy-MM-dd"));
            SaveData();
        }
        else
        {
            Debug.Log("[DailyReward] TEST MODE — streak not saved, but coins still awarded.");
        }

        // Update visuals
        item.SetState(DayRewardItem.DayState.Claimed, null);
        UpdateCoinsDisplay();

        // Show status panel: "+50 Coins Collected!"
        ShowRewardStatus("+" + reward + " Coins Collected!");

        Debug.Log("[DailyReward] Day " + currentDay + " claimed! +" + reward + " coins.");

        // Switch panels AFTER status panel has been visible (delayed)
        StartCoroutine(DelayedSwitchPanels());
    }

    // -------------------------------------------------------
    //  Add coins — same pattern as MissionUIManager.AwardBonusCoins
    // -------------------------------------------------------
    void AwardCoins(int amount)
    {
        Debug.Log("[DailyReward] Awarding " + amount + " coins...");

        int newTotal = 0;

        // Primary: use ProgressDataManager (Instance or EnsureInstance fallback)
        if (ProgressDataManager.Instance != null)
        {
            ProgressDataManager.Instance.AddCoins(amount);
            newTotal = ProgressDataManager.Instance.GetSnapshotCopy().coins;
            Debug.Log("[DailyReward] Coins added via ProgressDataManager.Instance. New total: " + newTotal);
        }
        else
        {
            ProgressDataManager mgr = ProgressDataManager.EnsureInstance();
            if (mgr != null)
            {
                mgr.AddCoins(amount);
                newTotal = mgr.GetSnapshotCopy().coins;
                Debug.Log("[DailyReward] Coins added via EnsureInstance(). New total: " + newTotal);
            }
            else
            {
                newTotal = PlayerPrefs.GetInt("TotalCoins", 0) + amount;
                Debug.Log("[DailyReward] Using PlayerPrefs fallback. New total: " + newTotal);
            }
        }

        // Always sync PlayerPrefs "TotalCoins" so UIManager reads the right value
        // (UIManager.UpdateCurrencyUI reads PlayerPrefs when useInspectorData is true)
        PlayerPrefs.SetInt("TotalCoins", newTotal);
        PlayerPrefs.Save();

        // Refresh the HUD coin counter
        LudoGame.UIManager uiManager = FindObjectOfType<LudoGame.UIManager>();
        if (uiManager != null)
        {
            if (uiManager.useInspectorData)
                uiManager.testCoins = newTotal;  // feed the correct value
            uiManager.UpdateCurrencyUI();
            Debug.Log("[DailyReward] UIManager.UpdateCurrencyUI() called. testCoins = " + newTotal);
        }
        else
        {
            Debug.LogWarning("[DailyReward] UIManager not found — coin HUD not updated.");
        }

        // Play coin sound
        if (GameManager.gm != null && GameManager.gm.coinSoundClip != null)
            GameManager.gm.coinSoundClip.Play();
    }

    // -------------------------------------------------------
    //  Show status panel with coin amount, auto-hide after delay
    // -------------------------------------------------------
    void ShowRewardStatus(string message)
    {
        if (statusPanel != null) statusPanel.SetActive(true);
        if (statusText  != null) statusText.text = message;

        if (hideStatusCoroutine != null)
            StopCoroutine(hideStatusCoroutine);

        hideStatusCoroutine = StartCoroutine(HideStatusPanelAfterDelay());
    }

    private IEnumerator HideStatusPanelAfterDelay()
    {
        yield return new WaitForSeconds(statusDisplayTime);
        if (statusPanel != null) statusPanel.SetActive(false);
    }

    // -------------------------------------------------------
    //  Wait for status panel to finish, THEN switch panels
    // -------------------------------------------------------
    private IEnumerator DelayedSwitchPanels()
    {
        // Wait for status display time + small buffer so player sees it
        yield return new WaitForSeconds(statusDisplayTime + 0.3f);
        AfterClaimSwitchPanels();
    }

    // -------------------------------------------------------
    //  Switch to Ad Panel after reward is claimed
    // -------------------------------------------------------
    void AfterClaimSwitchPanels()
    {
        if (dailyLoginPanel    != null) dailyLoginPanel.SetActive(false);
        if (advertisementPanel != null) advertisementPanel.SetActive(true);

        Debug.Log("[DailyReward] Reward claimed — switching to Advertisement Panel.");
    }

    // -------------------------------------------------------
    //  Call this from a Close Button on the Daily Login Panel
    //  if user closes without claiming (reward stays for next open)
    // -------------------------------------------------------
    public void OnCloseDailyLoginPanel()
    {
        if (dailyLoginPanel    != null) dailyLoginPanel.SetActive(false);
        if (advertisementPanel != null) advertisementPanel.SetActive(true);

        Debug.Log("[DailyReward] Daily Login closed without claiming.");
    }

    // -------------------------------------------------------
    //  Save current data to PlayerPrefs
    // -------------------------------------------------------
    void SaveData()
    {
        PlayerPrefs.SetInt(KEY_CURRENT_DAY,   currentDay);
        PlayerPrefs.SetInt(KEY_CLAIMED_TODAY, claimedToday ? 1 : 0);
        PlayerPrefs.SetInt(KEY_TOTAL_COINS,   totalCoins);
        PlayerPrefs.Save();
    }

    // -------------------------------------------------------
    //  Update optional coins display text
    // -------------------------------------------------------
    void UpdateCoinsDisplay()
    {
        if (totalCoinsText != null)
            totalCoinsText.text = totalCoins.ToString();
    }

    // -------------------------------------------------------
    //  ContextMenu Testing Shortcuts (Right-click component)
    // -------------------------------------------------------

    [ContextMenu("[TEST] Reset All Data")]
    public void ResetForTesting()
    {
        PlayerPrefs.DeleteKey(KEY_LAST_CLAIM_DATE);
        PlayerPrefs.DeleteKey(KEY_CURRENT_DAY);
        PlayerPrefs.DeleteKey(KEY_CLAIMED_TODAY);
        PlayerPrefs.DeleteKey(KEY_TOTAL_COINS);
        PlayerPrefs.Save();
        Debug.Log("[DailyReward] All data reset. Press Play to test from Day 1.");
    }

    [ContextMenu("[TEST] Jump to Day 1 (Unclaimed)")]
    public void TestDay1() { SetTestDay(1); }

    [ContextMenu("[TEST] Jump to Day 2 (Unclaimed)")]
    public void TestDay2() { SetTestDay(2); }

    [ContextMenu("[TEST] Jump to Day 3 (Unclaimed)")]
    public void TestDay3() { SetTestDay(3); }

    [ContextMenu("[TEST] Jump to Day 4 (Unclaimed)")]
    public void TestDay4() { SetTestDay(4); }

    [ContextMenu("[TEST] Jump to Day 5 (Unclaimed)")]
    public void TestDay5() { SetTestDay(5); }

    [ContextMenu("[TEST] Jump to Day 6 (Unclaimed)")]
    public void TestDay6() { SetTestDay(6); }

    [ContextMenu("[TEST] Jump to Day 7 (Unclaimed)")]
    public void TestDay7() { SetTestDay(7); }

    [ContextMenu("[TEST] Simulate Already Claimed Today")]
    public void TestAlreadyClaimed()
    {
        // Save claimed=true with today's date so it thinks player already claimed
        PlayerPrefs.SetString(KEY_LAST_CLAIM_DATE, DateTime.Today.ToString("yyyy-MM-dd"));
        PlayerPrefs.SetInt(KEY_CLAIMED_TODAY, 1);
        PlayerPrefs.SetInt(KEY_CURRENT_DAY, testDay);
        PlayerPrefs.Save();
        Debug.Log("[DailyReward] Simulated 'already claimed today' for Day " + testDay + ". Press Play.");
    }

    /// <summary>
    /// Sets PlayerPrefs to a specific day unclaimed, so next Play simulates that day.
    /// </summary>
    void SetTestDay(int day)
    {
        day = Mathf.Clamp(day, 1, 7);
        // Set date to yesterday so streak logic thinks it's a new day
        string yesterday = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
        PlayerPrefs.SetString(KEY_LAST_CLAIM_DATE, yesterday);
        PlayerPrefs.SetInt(KEY_CURRENT_DAY, day - 1 < 1 ? 7 : day - 1); // day before target
        PlayerPrefs.SetInt(KEY_CLAIMED_TODAY, 1);  // yesterday was claimed
        PlayerPrefs.SetInt(KEY_TOTAL_COINS, 0);
        PlayerPrefs.Save();
        Debug.Log("[DailyReward] Test data written — press Play to see Day " + day + " as CLAIM NOW.");
    }
}
