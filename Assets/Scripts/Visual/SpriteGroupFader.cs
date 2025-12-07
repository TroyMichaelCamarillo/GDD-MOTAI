using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class SpriteGroupFader : MonoBehaviour
{
    [SerializeField] private float _defaultDuration = 0.2f;

    public void FadeOut(Transform root, float duration = -1f)
    {
        StartCoroutine(FadeRoutine(root, duration <= 0f ? _defaultDuration : duration, 1f, 0f));
    }

    public void FadeIn(Transform root, float duration = -1f)
    {
        StartCoroutine(FadeRoutine(root, duration <= 0f ? _defaultDuration : duration, 0f, 1f));
    }

    private IEnumerator FadeRoutine(Transform root, float duration, float from, float to)
    {
        if (root == null || duration <= 0f) yield break;
        var srs = root.GetComponentsInChildren<SpriteRenderer>(true);
        // Cache original colors
        var originals = new Color[srs.Length];
        for (int i = 0; i < srs.Length; i++) originals[i] = srs[i].color;

        float t = 0f;
        while (t < duration)
        {
            float a = Mathf.Lerp(from, to, t / duration);
            for (int i = 0; i < srs.Length; i++)
            {
                var c = srs[i].color; c.a = a; srs[i].color = c;
            }
            t += Time.deltaTime;
            yield return null;
        }
        for (int i = 0; i < srs.Length; i++)
        {
            var c = originals[i]; c.a = to; srs[i].color = c;
        }
    }
}
