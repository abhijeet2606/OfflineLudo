using UnityEngine;
using DG.Tweening;

public class ClickOutsideToClose : MonoBehaviour
{
    [Header("Popup Content")]
    public RectTransform popupPanel;

    [Header("Animation Settings")]
    public float fadeDuration = 0.25f;
    public float scaleDuration = 0.3f;

    private CanvasGroup canvasGroup;
    private bool isClosing = false;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        PlayOpenAnimation();
    }

    void Update()
    {
        if (isClosing) return;

        if (Input.GetMouseButtonDown(0) ||
            (Input.touchCount > 0 &&
             Input.GetTouch(0).phase == TouchPhase.Began))
        {
            Vector2 clickPosition;

            if (Input.touchCount > 0)
                clickPosition = Input.GetTouch(0).position;
            else
                clickPosition = Input.mousePosition;

            bool isInside = RectTransformUtility.RectangleContainsScreenPoint(
                popupPanel,
                clickPosition,
                null
            );

            // Click outside popup
            if (!isInside)
            {
                ClosePopup();
            }
        }
    }

    public void PlayOpenAnimation()
    {
        isClosing = false;

        canvasGroup.alpha = 0;
        popupPanel.localScale = Vector3.zero;

        canvasGroup.DOKill();
        popupPanel.DOKill();

        canvasGroup.DOFade(1, fadeDuration).SetEase(Ease.OutQuad);
        popupPanel.DOScale(1f, scaleDuration)
            .SetEase(Ease.OutBack, 1.2f);
    }

    public void ClosePopup()
    {
        if (isClosing) return;

        isClosing = true;

        canvasGroup.DOKill();
        popupPanel.DOKill();

        canvasGroup.DOFade(0, fadeDuration).SetEase(Ease.InQuad);
        popupPanel.DOScale(0.85f, scaleDuration)
            .SetEase(Ease.InBack, 1.2f);

        DOVirtual.DelayedCall(Mathf.Max(fadeDuration, scaleDuration), () =>
        {
            gameObject.SetActive(false);
            isClosing = false;
        });
    }
}