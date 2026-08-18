using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach this to each Day GameObject.
/// Holds all UI references for one day card and
/// exposes SetState() which the manager calls.
/// </summary>
public class DayRewardItem : MonoBehaviour
{
    [Header("Day Info")]
    public int dayNumber;           // 1 to 7  — set in Inspector
    public int coinReward;          // coins for this day — set in Inspector

    [Header("Background")]
    public Image bgImage;           // Image on the Day root GameObject

    [Header("Sprites - Background")]
    public Sprite bgClaimed;        // gray background
    public Sprite bgClaimNow;       // green glowing background
    public Sprite bgLocked;         // dark blue background

    [Header("Coin")]
    public Image coinImage;         // Coin Image child
    public Sprite coinNormal;       // colored coin stack sprite
    public Sprite coinGray;         // gray coin stack sprite (claimed state)

    [Header("Text")]
    public Text dayText;            // DayText (Legacy)
    public Text coinsText;          // Coins Text (Legacy)

    [Header("Icons")]
    public GameObject lockedIcon;   // Locked Icon child — toggle active
    public GameObject tickIcon;     // Tick Icon child   — toggle active

    [Header("Button")]
    public Button claimButton;      // Claimed Button component
    public Image  claimButtonImage; // Image on Claimed Button

    [Header("Sprites - Button")]
    public Sprite btnClaimed;       // gray  "CLAIMED"   button sprite
    public Sprite btnClaimNow;      // green "CLAIM NOW" button sprite
    public Sprite btnLocked;        // blue  "LOCKED"    button sprite

    // ----------------------------------------------------------
    //  State Enum
    // ----------------------------------------------------------
    public enum DayState { Locked, ClaimNow, Claimed }

    // ----------------------------------------------------------
    //  Called by DailyRewardManager on Start
    // ----------------------------------------------------------
    public void Initialize()
    {
        dayText.text   = "DAY " + dayNumber;
        coinsText.text = coinReward.ToString();
    }

    // ----------------------------------------------------------
    //  Switch the visual state of this day card
    // ----------------------------------------------------------
    public void SetState(DayState state, System.Action onClaimClicked)
    {
        // Clear previous listeners every time state is set
        claimButton.onClick.RemoveAllListeners();

        switch (state)
        {
            // -------- CLAIMED --------
            case DayState.Claimed:
                bgImage.sprite           = bgClaimed;
                coinImage.sprite         = coinGray;
                claimButtonImage.sprite  = btnClaimed;
                claimButton.interactable = false;
                lockedIcon.SetActive(false);
                tickIcon.SetActive(true);
                coinsText.color          = new Color(0x5C / 255f, 0x4B / 255f, 0x4B / 255f); // #5C4B4B
                dayText.color            = new Color(0x5C / 255f, 0x4B / 255f, 0x4B / 255f); // #5C4B4B
                break;

            // -------- CLAIM NOW --------
            case DayState.ClaimNow:
                bgImage.sprite           = bgClaimNow;
                coinImage.sprite         = coinNormal;
                claimButtonImage.sprite  = btnClaimNow;
                claimButton.interactable = true;
                lockedIcon.SetActive(false);
                tickIcon.SetActive(false);
                coinsText.color          = Color.black;
                dayText.color            = Color.black;
                claimButton.onClick.AddListener(() => onClaimClicked?.Invoke());
                break;

            // -------- LOCKED --------
            case DayState.Locked:
                bgImage.sprite           = bgLocked;
                coinImage.sprite         = coinNormal;
                claimButtonImage.sprite  = btnLocked;
                claimButton.interactable = false;
                lockedIcon.SetActive(true);
                tickIcon.SetActive(false);
                coinsText.color          = Color.white;
                dayText.color            = Color.white;
                break;
        }
    }
}
