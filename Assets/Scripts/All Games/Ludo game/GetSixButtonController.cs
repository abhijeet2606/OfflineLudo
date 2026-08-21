using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the GET 6 rewarded ad button logic.
/// </summary>
public class GetSixButtonController : MonoBehaviour
{
    [Header("Player Settings")]
    public int playerIndex = 0;

    public int rollsRequired = 5;

    [Header("References")]
    public SpriteRenderer buttonSprite;
    public TextMesh counterText;

    [Header("Visual States")]
    public Color readyColor    = Color.white;
    public Color chargingColor = new Color(1f, 1f, 1f, 0.40f);

    private int  rollsMade = 0;
    private bool isReady   => rollsMade >= rollsRequired;
    private bool isWaitingForAd = false;
    private bool isVisible = false;
    private bool lastAdAvailable = true; // tracks previous ad state to avoid redundant UpdateVisuals calls

    private static readonly GetSixButtonController[] s_registry = new GetSixButtonController[4];

    private void OnEnable()
    {
        if (playerIndex >= 0 && playerIndex < s_registry.Length)
            s_registry[playerIndex] = this;
        UpdateVisuals();
    }

    private void OnDisable()
    {
        if (playerIndex >= 0 && playerIndex < s_registry.Length
            && s_registry[playerIndex] == this)
            s_registry[playerIndex] = null;
    }

    /// <summary>Called after a dice roll.</summary>
    public static void ReportDiceRolled(int forPlayer)
    {
        if (forPlayer >= 0 && forPlayer < s_registry.Length)
            s_registry[forPlayer]?.OnDiceRolled();
    }

    /// <summary>Reset a single player's counter.</summary>
    public static void ResetCounter(int forPlayer)
    {
        if (forPlayer >= 0 && forPlayer < s_registry.Length)
            s_registry[forPlayer]?.DoReset();
    }

    /// <summary>Reset ALL players' counters.</summary>
    public static void ResetAllCounters()
    {
        for (int i = 0; i < s_registry.Length; i++)
            s_registry[i]?.DoReset();
    }

    /// <summary>
    /// Refresh visibility of all GET 6 buttons based on active pieces.
    /// </summary>
    public static void RefreshAll()
    {
        for (int i = 0; i < s_registry.Length; i++)
        {
            var ctrl = s_registry[i];
            if (ctrl == null) continue;
            ctrl.RefreshVisibility();
        }
    }

    // ── Internal logic ────────────────────────────────────────────────────

    private void OnDiceRolled()
    {
        if (rollsMade < rollsRequired)
        {
            rollsMade++;
            UpdateVisuals();
        }
    }

    private void DoReset()
    {
        rollsMade      = 0;
        isWaitingForAd = false;
        UpdateVisuals();
    }

    /// <summary>Check piece activity and show/hide this button accordingly.</summary>
    private void RefreshVisibility()
    {
        // In practice mode only Blue (human, index 0) gets the button — bots don't
        if (GameManager.gm != null && GameManager.gm.practiceMode && playerIndex != 0)
        {
            SetVisible(false);
            DoReset();
            return;
        }

        bool shouldShow = ArePiecesActive();
        SetVisible(shouldShow);
        if (!shouldShow) DoReset();
    }

    /// <summary>Returns true if this player's pieces are active in the scene.</summary>
    private bool ArePiecesActive()
    {
        if (GameManager.gm == null) return false;

        PlayerPieces[] pieces = playerIndex switch
        {
            0 => GameManager.gm.bluePlayerPieces,
            1 => GameManager.gm.redPlayerPieces,
            2 => GameManager.gm.greenPlayerPieces,
            3 => GameManager.gm.yellowPlayerPieces,
            _ => null
        };

        // Active = at least the first piece exists and is active in the hierarchy
        return pieces != null && pieces.Length > 0
               && pieces[0] != null
               && pieces[0].gameObject.activeInHierarchy;
    }

    /// <summary>Show or hide visuals without touching GameObject.SetActive,
    /// so this instance stays in s_registry across game mode switches.</summary>
    private void SetVisible(bool visible)
    {
        isVisible = visible;
        UpdateVisuals();
    }

    // ── Click detection ───────────────────────────────────────────────────
    // OnMouseDown works for both 3D Collider and Collider2D in Unity.
    // Make sure the GameObject has at least one of these attached.

    private void OnMouseDown()
    {
        TryActivate();
    }

    // Fallback for mobile touch (in case OnMouseDown is blocked)
    private void Update()
    {
        // Re-evaluate ad availability when button is charged so the visual updates
        // automatically once an ad finishes loading (only calls UpdateVisuals on change).
        if (isVisible && isReady && !isWaitingForAd)
        {
            bool adNowAvailable = GoogleAdsManager.Instance != null &&
                                  GoogleAdsManager.Instance.IsRewardedAdAvailable();
            if (adNowAvailable != lastAdAvailable)
            {
                lastAdAvailable = adNowAvailable;
                UpdateVisuals();
            }
        }

#if UNITY_ANDROID || UNITY_IOS
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            // Raycast from touch position
            Ray ray = Camera.main.ScreenPointToRay(Input.GetTouch(0).position);
            RaycastHit2D hit2D = Physics2D.Raycast(ray.origin, ray.direction);
            if (hit2D.collider != null && hit2D.collider.gameObject == gameObject)
            {
                TryActivate();
                return;
            }

            // 3D collider fallback
            if (Physics.Raycast(ray, out RaycastHit hit3D))
            {
                if (hit3D.collider.gameObject == gameObject)
                    TryActivate();
            }
        }
#endif
    }

    // ── Core activate logic ───────────────────────────────────────────────

    private void TryActivate()
    {
        // Guard checks
        if (GameManager.gm == null)              return;
        if (!isReady)                            return;
        if (isWaitingForAd)                      return;

        // Only on this player's turn
        if (GameManager.gm.currentPlayerIndex != playerIndex) return;

        // Must still be waiting to roll
        if (!GameManager.gm.canDiceRoll)         return;

        // In practice mode bots (index != 0) must not use this
        if (GameManager.gm.practiceMode && playerIndex != 0) return;

        if (GoogleAdsManager.Instance == null)
        {
            Debug.LogWarning("[GetSix] GoogleAdsManager not found in scene.");
            return;
        }

        if (!GoogleAdsManager.Instance.IsRewardedAdAvailable())
        {
            Debug.LogWarning("[GetSix] No rewarded ad available right now.");
            return;
        }

        isWaitingForAd = true;
        SetColliderEnabled(false); // prevent double tap while ad loads

        GoogleAdsManager.Instance.ShowRewardedAd(success =>
        {
            isWaitingForAd = false;

            if (success)
            {
                GameManager.gm.forceSixOnNextRoll = true;
                RecordRewardedSixAnalytics();
                DoReset();                          // counter back to 0/5
                Debug.Log($"[GetSix] Ad completed — next roll for player {playerIndex} ({GetPlayerColorName()}) will be 6!");
            }
            else
            {
                SetColliderEnabled(true);           // re-enable so they can retry
                Debug.Log("[GetSix] Ad skipped — counter preserved.");
            }
        });
    }

    // ── Analytics ─────────────────────────────────────────────────────────

    public string GetPlayerColorName()
    {
        return playerIndex switch
        {
            0 => "blue",
            1 => "red",
            2 => "green",
            3 => "yellow",
            _ => "unknown"
        };
    }

    private void RecordRewardedSixAnalytics()
    {
        string color = GetPlayerColorName();
        string keyColor = $"RewardedSixCount_{color}";
        string keyTotal = "RewardedSixCount_total";

        int colorCount = PlayerPrefs.GetInt(keyColor, 0) + 1;
        int totalCount = PlayerPrefs.GetInt(keyTotal, 0) + 1;

        PlayerPrefs.SetInt(keyColor, colorCount);
        PlayerPrefs.SetInt(keyTotal, totalCount);
        PlayerPrefs.Save();

        Debug.Log($"[GetSix Analytics] Player '{color}' received 6 via ad! Count for {color}: {colorCount} | Total across all colors: {totalCount}");

        if (GameAnalyticsManager.Instance != null)
        {
            GameAnalyticsManager.Instance.TrackRewardedSix(color, colorCount, totalCount);
        }
    }

    /// <summary>
    /// Returns how many times a specific player color has obtained a 6 via rewarded ads.
    /// </summary>
    public static int GetRewardedSixCount(int forPlayerIndex)
    {
        string color = forPlayerIndex switch
        {
            0 => "blue",
            1 => "red",
            2 => "green",
            3 => "yellow",
            _ => "unknown"
        };
        return PlayerPrefs.GetInt($"RewardedSixCount_{color}", 0);
    }

    /// <summary>
    /// Returns total times across all player colors a 6 was obtained via rewarded ads.
    /// </summary>
    public static int GetTotalRewardedSixCount()
    {
        return PlayerPrefs.GetInt("RewardedSixCount_total", 0);
    }

    // ── Visuals ───────────────────────────────────────────────────────────

    private void UpdateVisuals()
    {
        // Counter text
        if (counterText != null)
        {
            counterText.gameObject.SetActive(isVisible);
            counterText.text = $"{Mathf.Min(rollsMade, rollsRequired)}/{rollsRequired}";
        }

        // Check if ads are available (only matters once button is charged)
        bool adsAvailable = GoogleAdsManager.Instance != null &&
                            GoogleAdsManager.Instance.IsRewardedAdAvailable();
        lastAdAvailable = adsAvailable;

        // Button sprite
        if (buttonSprite != null)
        {
            buttonSprite.enabled = isVisible;
            if (isVisible)
            {
                if (isReady)
                    // Charged + ads available → full brightness; charged + no ads → same dim as charging
                    buttonSprite.color = adsAvailable ? readyColor : chargingColor;
                else
                    buttonSprite.color = chargingColor;
            }
        }

        // Collider active only when visible, charged, AND ads available
        SetColliderEnabled(isVisible && isReady && adsAvailable);
    }

    private void SetColliderEnabled(bool enabled)
    {
        // Try 2D collider first
        var col2D = GetComponent<Collider2D>();
        if (col2D != null) { col2D.enabled = enabled; return; }

        // Fall back to 3D collider
        var col3D = GetComponent<Collider>();
        if (col3D != null) col3D.enabled = enabled;
    }

    // ── Editor helpers ────────────────────────────────────────────────────

    [ContextMenu("Simulate 5 Rolls (Test Ready State)")]
    private void DebugFill()
    {
        rollsMade = rollsRequired;
        UpdateVisuals();
    }

    [ContextMenu("Reset Counter")]
    private void DebugReset() => DoReset();
}
