using System.Collections;
using UnityEngine;

/// <summary>
/// Attach to the GET 6 SpriteRenderer prefab (child of DiceHolder).
///
/// COUNTER  : charges after 5 dice rolls by this player.
/// CLICK    : works via OnMouseDown (needs a Collider or Collider2D on the root).
/// REWARD   : shows a rewarded ad → on success, next dice roll is forced to 6.
///
/// PREFAB STRUCTURE:
///   GetSixButton (root)
///     ├── SpriteRenderer        ← your button graphic
///     ├── BoxCollider2D         ← OR a 3D BoxCollider, either works
///     └── CountText (child)
///           └── TextMesh        ← shows "0/5" → "5/5"
/// </summary>
public class GetSixButtonController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────

    [Header("Player Settings")]
    [Tooltip("0=Blue(Human), 1=Red, 2=Green, 3=Yellow")]
    public int playerIndex = 0;

    [Tooltip("How many dice rolls to charge the button")]
    public int rollsRequired = 5;

    [Header("References")]
    public SpriteRenderer buttonSprite;
    [Tooltip("TextMesh child that shows '3/5' etc.")]
    public TextMesh counterText;

    [Header("Visual States")]
    public Color readyColor    = Color.white;
    public Color chargingColor = new Color(1f, 1f, 1f, 0.40f);

    // ── Runtime ───────────────────────────────────────────────────────────

    private int  rollsMade = 0;
    private bool isReady   => rollsMade >= rollsRequired;
    private bool isWaitingForAd = false; // prevent double-tap

    // ── Static registry — keyed by playerIndex ────────────────────────────

    private static readonly GetSixButtonController[] s_registry =
        new GetSixButtonController[4];

    // ── Lifecycle ─────────────────────────────────────────────────────────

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

    // ── Static entry points ───────────────────────────────────────────────

    /// <summary>Call from RollingDice after every dice roll.</summary>
    public static void ReportDiceRolled(int forPlayer)
    {
        if (forPlayer >= 0 && forPlayer < s_registry.Length)
            s_registry[forPlayer]?.OnDiceRolled();
    }

    /// <summary>Call ReportMoveMade if you still want to keep old hook (no-op now).</summary>
    public static void ReportMoveMade(int forPlayer) { /* replaced by ReportDiceRolled */ }

    /// <summary>Reset a player's counter (e.g. at game start).</summary>
    public static void ResetCounter(int forPlayer)
    {
        if (forPlayer >= 0 && forPlayer < s_registry.Length)
            s_registry[forPlayer]?.DoReset();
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

        isWaitingForAd = true;
        SetColliderEnabled(false); // prevent double tap while ad loads

        GoogleAdsManager.Instance.ShowRewardedAd(success =>
        {
            isWaitingForAd = false;

            if (success)
            {
                GameManager.gm.forceSixOnNextRoll = true;
                DoReset();                          // counter back to 0/5
                Debug.Log("[GetSix] Ad completed — next roll will be 6!");
            }
            else
            {
                SetColliderEnabled(true);           // re-enable so they can retry
                Debug.Log("[GetSix] Ad skipped — counter preserved.");
            }
        });
    }

    // ── Visuals ───────────────────────────────────────────────────────────

    private void UpdateVisuals()
    {
        if (counterText != null)
            counterText.text = $"{Mathf.Min(rollsMade, rollsRequired)}/{rollsRequired}";

        if (buttonSprite != null)
            buttonSprite.color = isReady ? readyColor : chargingColor;

        SetColliderEnabled(isReady);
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
