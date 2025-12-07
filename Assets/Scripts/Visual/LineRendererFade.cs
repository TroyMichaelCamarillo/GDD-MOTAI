using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class LineRendererFade : MonoBehaviour
{
    public void Fade(LineRenderer lr, float duration, float fromAlpha = 1f, float toAlpha = 0f)
    {
        if (lr == null || duration <= 0f) { Destroy(this); return; }
        StartCoroutine(FadeRoutine(lr, duration, fromAlpha, toAlpha));
    }

    private IEnumerator FadeRoutine(LineRenderer lr, float duration, float fromA, float toA)
    {
        float t = 0f;
        Color sc0 = lr.startColor;
        Color ec0 = lr.endColor;
        while (t < duration)
        {
            float a = Mathf.Lerp(fromA, toA, t / duration);
            var sc = sc0; sc.a = a;
            var ec = ec0; ec.a = a;
            lr.startColor = sc;
            lr.endColor = ec;
            t += Time.deltaTime;
            yield return null;
        }
        var scf = sc0; scf.a = toA; lr.startColor = scf;
        var ecf = ec0; ecf.a = toA; lr.endColor = ecf;
        Destroy(this);
    }
}
