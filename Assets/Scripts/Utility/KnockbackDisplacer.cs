using System.Collections;
using UnityEngine;

/// <summary>
/// Smoothly displaces a transform over a short duration to simulate knockback for
/// kinematic or non-Rigidbody2D enemies. If a Rigidbody2D Dynamic exists, prefer AddForce instead.
/// </summary>
[DisallowMultipleComponent]
public class KnockbackDisplacer : MonoBehaviour
{
    private Coroutine _routine;

    public void StartDisplace(Vector2 impulse, float duration)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(DisplaceRoutine(impulse, duration));
    }

    private IEnumerator DisplaceRoutine(Vector2 impulse, float duration)
    {
        if (duration <= 0f)
        {
            transform.position += (Vector3)impulse;
            yield break;
        }

        Vector3 start = transform.position;
        Vector3 end = start + (Vector3)impulse;
        float t = 0f;
        // Use ease-out style for a snappy knockback
        AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        while (t < duration)
        {
            float n = Mathf.Clamp01(t / duration);
            float k = ease.Evaluate(n);
            transform.position = Vector3.LerpUnclamped(start, end, k);
            t += Time.deltaTime;
            yield return null;
        }
        transform.position = end;
        _routine = null;
    }
}
