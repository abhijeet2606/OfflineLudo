using UnityEngine;
using DG.Tweening;

public class UIButtonBounce : MonoBehaviour
{
    public float intervalSeconds = 120f;
    public float activeDurationSeconds = 20f;
    public float bounceScale = 1.1f;
    public float bounceDuration = 0.4f;

    private Coroutine loopCoroutine;
    private Tween activeTween;

    void OnEnable()
    {
        loopCoroutine = StartCoroutine(AnimationLoop());
    }

    void OnDisable()
    {
        if (loopCoroutine != null) StopCoroutine(loopCoroutine);
        if (activeTween != null && activeTween.IsActive()) activeTween.Kill();
        transform.localScale = Vector3.one;
    }

    System.Collections.IEnumerator AnimationLoop()
    {
        while (true)
        {
            activeTween = transform.DOScale(bounceScale, bounceDuration)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutQuad);

            yield return new WaitForSeconds(activeDurationSeconds);

            if (activeTween != null && activeTween.IsActive()) activeTween.Kill();
            transform.localScale = Vector3.one;

            float idle = Mathf.Max(0f, intervalSeconds - activeDurationSeconds);
            yield return new WaitForSeconds(idle);
        }
    }
}
