using System.Collections;
using UnityEngine;

public class DelayedPanelActivator : MonoBehaviour
{
    public enum ShowEffect { None, ScalePop, FadeIn, SlideFromBottom }

    [Header("Timing")]
    public float showDelay = 2f;

    [Header("Show Effect")]
    public ShowEffect effect = ShowEffect.ScalePop;
    public float effectDuration = 0.35f;

    private CanvasGroup canvasGroup;
    private Vector3 originalScale;
    private Vector2 originalPosition;
    private RectTransform rectTransform;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        originalScale = transform.localScale;

        if (rectTransform != null)
            originalPosition = rectTransform.anchoredPosition;

        HideInstant();
    }

    private void Start()
    {
        StartCoroutine(ShowAfterDelay());
    }

    private void HideInstant()
    {
        switch (effect)
        {
            case ShowEffect.ScalePop:
                transform.localScale = Vector3.zero;
                break;

            case ShowEffect.FadeIn:
            case ShowEffect.None:
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
                break;

            case ShowEffect.SlideFromBottom:
                if (rectTransform != null)
                    rectTransform.anchoredPosition = originalPosition + new Vector2(0f, -Screen.height * 0.6f);
                break;
        }
    }

    private IEnumerator ShowAfterDelay()
    {
        yield return new WaitForSeconds(showDelay);
        yield return StartCoroutine(PlayEffect());
    }

    private IEnumerator PlayEffect()
    {
        float t = 0f;

        if (effect == ShowEffect.ScalePop)
        {
            while (t < 1f)
            {
                t += Time.deltaTime / effectDuration;
                transform.localScale = Vector3.LerpUnclamped(Vector3.zero, originalScale, EaseOutBack(Mathf.Clamp01(t)));
                yield return null;
            }
            transform.localScale = originalScale;
        }
        else if (effect == ShowEffect.FadeIn || effect == ShowEffect.None)
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            while (t < 1f)
            {
                t += Time.deltaTime / effectDuration;
                canvasGroup.alpha = Mathf.Clamp01(t);
                yield return null;
            }
            canvasGroup.alpha = 1f;
        }
        else if (effect == ShowEffect.SlideFromBottom)
        {
            Vector2 startPos = rectTransform.anchoredPosition;
            while (t < 1f)
            {
                t += Time.deltaTime / effectDuration;
                rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, originalPosition, EaseOutCubic(Mathf.Clamp01(t)));
                yield return null;
            }
            rectTransform.anchoredPosition = originalPosition;
        }
    }

    private float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private float EaseOutCubic(float x)
    {
        return 1f - Mathf.Pow(1f - x, 3f);
    }
}
