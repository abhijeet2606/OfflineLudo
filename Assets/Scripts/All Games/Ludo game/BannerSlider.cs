using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

public class BannerSlider : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IDragHandler
{
    [Header("References")]
    public RectTransform bannerHolder; // assign holder RectTransform here (or leave empty if script is on holder)

    [Header("Settings")]
    public float slideDuration = 0.5f;
    public float holdTime = 5f;
    public bool autoPlay = true;
    public float swipeThreshold = 100f; // minimum swipe distance to trigger next/prev slide

    private RectTransform[] banners;
    private int bannerCount;
    private float bannerWidth;
    private bool isSliding = false;
    private Vector2 startTouchPos;
    private bool isDragging = false;

    void Start()
    {
        if (bannerHolder == null)
            bannerHolder = GetComponent<RectTransform>();

        bannerCount = bannerHolder.childCount;
        if (bannerCount == 0)
        {
            Debug.LogError("No banners found inside the holder.");
            enabled = false;
            return;
        }

        bannerWidth = bannerHolder.GetChild(0).GetComponent<RectTransform>().rect.width;

        for (int i = 0; i < bannerCount; i++)
        {
            RectTransform rt = bannerHolder.GetChild(i).GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0.5f);
            rt.anchorMax = new Vector2(0, 0.5f);
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(i * bannerWidth, 0);
        }
    }

    void OnEnable()
    {
        if (autoPlay)
            StartCoroutine(AutoSlideLoop());
    }

    void OnDisable()
    {
        StopAllCoroutines();
    }

    IEnumerator AutoSlideLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(holdTime);
            if (!isSliding && !isDragging) // Don’t autoplay while dragging
                yield return StartCoroutine(SlideNext());
        }
    }

    IEnumerator SlideNext(bool reverse = false)
    {
        if (isSliding) yield break;
        isSliding = true;

        float elapsed = 0f;
        Vector2 startPos = bannerHolder.anchoredPosition;
        Vector2 targetPos = startPos + new Vector2(reverse ? bannerWidth : -bannerWidth, 0);

        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            bannerHolder.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }

        if (!reverse)
        {
            RectTransform firstBanner = bannerHolder.GetChild(0).GetComponent<RectTransform>();
            float maxX = float.MinValue;

            for (int i = 1; i < bannerHolder.childCount; i++)
            {
                RectTransform rt = bannerHolder.GetChild(i).GetComponent<RectTransform>();
                if (rt.anchoredPosition.x > maxX)
                    maxX = rt.anchoredPosition.x;
            }

            firstBanner.anchoredPosition = new Vector2(maxX + bannerWidth, 0);
            firstBanner.SetAsLastSibling();
        }
        else
        {
            RectTransform lastBanner = bannerHolder.GetChild(bannerHolder.childCount - 1).GetComponent<RectTransform>();
            float minX = float.MaxValue;

            for (int i = 0; i < bannerHolder.childCount - 1; i++)
            {
                RectTransform rt = bannerHolder.GetChild(i).GetComponent<RectTransform>();
                if (rt.anchoredPosition.x < minX)
                    minX = rt.anchoredPosition.x;
            }

            lastBanner.anchoredPosition = new Vector2(minX - bannerWidth, 0);
            lastBanner.SetAsFirstSibling();
        }

        bannerHolder.anchoredPosition = Vector2.zero;
        isSliding = false;
    }

    // --- Swipe detection ---
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (isSliding) return;
        isDragging = true;
        startTouchPos = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        // You can add visual follow if you want to drag banners with finger
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDragging = false;

        float deltaX = eventData.position.x - startTouchPos.x;

        if (Mathf.Abs(deltaX) > swipeThreshold)
        {
            // Swipe detected → disable click and trigger slide
            if (deltaX < 0)
                StartCoroutine(SlideNext(false)); // swipe left → next
            else
                StartCoroutine(SlideNext(true));  // swipe right → previous
        }
        else
        {
            // Very small movement → treat as tap (click works normally)
        }
    }
}
