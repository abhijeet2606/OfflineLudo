using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class LeaderboardPlayerData
{
    public string name;
    public int rank;
    public int trophies;
    public string avatarName; // Optional: if you want to change avatars
}

public class LeaderboardRowUI : MonoBehaviour
{
    public Image BackgroundImage;
    public GameObject NormalBackgroundObject;
    public GameObject HighlightBackgroundObject;
    public Text RankText;
    public Image RankIcon;
    public Image AvatarImage;
    public Text FullNameText;
    public Text TrophiesText;
    public Image TrophyIcon;
    public Sprite HighlightBackgroundSprite;
    public Sprite[] availableAvatars; // Assign your 10 images here in the prefab Inspector

    private Sprite defaultBackgroundSprite;
    private bool defaultNormalObjectActive;
    private bool defaultHighlightObjectActive;

    private void Awake()
    {
        if (BackgroundImage == null) BackgroundImage = GetComponent<Image>();
        if (BackgroundImage == null)
        {
            var images = GetComponentsInChildren<Image>(true);
            float bestArea = -1f;
            Image best = null;
            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img == null) continue;
                if (img == RankIcon || img == AvatarImage || img == TrophyIcon) continue;
                var rt = img.rectTransform;
                if (rt == null) continue;
                var rect = rt.rect;
                float area = rect.width * rect.height;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = img;
                }
            }
            BackgroundImage = best;
        }
        if (BackgroundImage != null) defaultBackgroundSprite = BackgroundImage.sprite;
        if (NormalBackgroundObject != null) defaultNormalObjectActive = NormalBackgroundObject.activeSelf;
        if (HighlightBackgroundObject != null) defaultHighlightObjectActive = HighlightBackgroundObject.activeSelf;
    }

    public void SetData(LeaderboardPlayerData data, string avatarFolderPath = "UI Sprites/Home Screen")
    {
        if (data == null) return;
        
        if (RankText != null) RankText.text = data.rank.ToString();
        if (FullNameText != null) FullNameText.text = string.IsNullOrEmpty(data.name) ? "-" : data.name;
        if (TrophiesText != null) TrophiesText.text = data.trophies >= 0 ? data.trophies.ToString() : "0";
        
        if (AvatarImage != null && !string.IsNullOrEmpty(data.avatarName))
        {
            // First check if it's assigned in the prefab array (more efficient)
            if (availableAvatars != null && availableAvatars.Length > 0)
            {
                // Try to find by name match or by index if the name ends with a number
                Sprite matched = null;
                foreach (var s in availableAvatars)
                {
                    if (s != null && s.name == data.avatarName)
                    {
                        matched = s;
                        break;
                    }
                }

                if (matched != null)
                {
                    AvatarImage.sprite = matched;
                    return;
                }
                
                // If not found by name, try parsing as an index (e.g., "Avatar5" -> index 4)
                string numOnly = System.Text.RegularExpressions.Regex.Replace(data.avatarName, "[^0-9]", "");
                if (int.TryParse(numOnly, out int index))
                {
                    // Adjust if it's 1-based index like Avatar1 -> index 0
                    if (data.avatarName.Contains("Avatar")) index -= 1; 

                    if (index >= 0 && index < availableAvatars.Length)
                    {
                        AvatarImage.sprite = availableAvatars[index];
                        return;
                    }
                }
            }

            // Fallback: Load from Resources if not in array
            string fullPath = avatarFolderPath + "/" + data.avatarName;
            Sprite avatarSprite = Resources.Load<Sprite>(fullPath);
            if (avatarSprite != null) AvatarImage.sprite = avatarSprite;
        }
    }

    public void SetData(int rank, string fullName, int trophies)
    {
        if (RankText != null) RankText.text = rank.ToString();
        if (FullNameText != null) FullNameText.text = string.IsNullOrEmpty(fullName) ? "-" : fullName;
        if (TrophiesText != null) TrophiesText.text = trophies >= 0 ? trophies.ToString() : "0";
    }

    public void SetHighlighted(bool highlighted)
    {
        if (NormalBackgroundObject != null && HighlightBackgroundObject != null)
        {
            NormalBackgroundObject.SetActive(highlighted ? false : defaultNormalObjectActive);
            HighlightBackgroundObject.SetActive(highlighted ? true : defaultHighlightObjectActive);
            return;
        }

        if (BackgroundImage == null) return;
        if (highlighted)
        {
            if (HighlightBackgroundSprite != null) BackgroundImage.sprite = HighlightBackgroundSprite;
        }
        else
        {
            if (defaultBackgroundSprite != null) BackgroundImage.sprite = defaultBackgroundSprite;
        }
    }
}
