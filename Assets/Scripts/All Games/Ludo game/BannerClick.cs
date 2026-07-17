using UnityEngine;

public class BannerClick : MonoBehaviour
{
    public string gameURL;

    public void OnBannerClick()
    {
        Application.OpenURL(gameURL);
    }
}
