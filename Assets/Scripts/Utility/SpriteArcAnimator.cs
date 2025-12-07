using System.Collections;
using UnityEngine;

/// <summary>
/// Animates a target sprite Transform along an arc path (projectile-like parabola or bell curve)
/// using localPosition offsets. Physics and colliders are unaffected.
/// </summary>
[DisallowMultipleComponent]
public class SpriteArcAnimator : MonoBehaviour
{
    public enum ArcMode { Projectile, Bell }

    [Header("Target Sprite")]
    [SerializeField] private Transform _spriteTarget; // if null, will try to find a SpriteRenderer child
    [Tooltip("Preferred name substrings to identify the body sprite (case-insensitive).")]
    [SerializeField] private string[] _preferredNameContains = new[] { "body", "player", "character" };
    [Tooltip("Excluded name substrings to avoid selecting weapon/gun sprites (case-insensitive).")]
    [SerializeField] private string[] _excludeNameContains = new[] { "gun", "weapon", "rifle", "launcher" };

    [Header("Defaults")] 
    [SerializeField, Min(0.05f)] private float _defaultDuration = 0.6f;
    [SerializeField, Min(0f)] private float _defaultPeakHeight = 1.5f;
    [SerializeField] private ArcMode _defaultMode = ArcMode.Projectile;
    [SerializeField] private AnimationCurve _horizontalCurve = AnimationCurve.Linear(0, 0, 1, 1);
    [SerializeField] private AnimationCurve _verticalCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private bool _returnToBase = true;
    [SerializeField, Min(0f)] private float _returnDuration = 0.2f;
    [Tooltip("If true, horizontal localOffset will be ignored and only vertical arc will play.")]
    [SerializeField] private bool _verticalOnly = false;

    [Header("Additional Targets (Optional)")]
    [Tooltip("Any extra transforms (e.g., weapon/gun) that should visually follow the same arc offset as the primary sprite.")]
    [SerializeField] private Transform[] _extraTargets;

    private Coroutine _running;
    private Vector3 _baseLocalPosition;
    private Vector3[] _extraBaseLocalPositions;

    private void Awake()
    {
        if (_spriteTarget == null)
        {
            // Prefer a SpriteRenderer on this object first
            var srSelf = GetComponent<SpriteRenderer>();
            if (srSelf != null)
            {
                _spriteTarget = srSelf.transform;
            }
            else
            {
                // Then search children with include/exclude heuristics
                var srs = GetComponentsInChildren<SpriteRenderer>(true);
                Transform best = null;
                int bestScore = int.MinValue;
                foreach (var sr in srs)
                {
                    if (sr == null) continue;
                    string n = sr.gameObject.name.ToLowerInvariant();
                    // Exclude filters
                    bool excluded = false;
                    foreach (var ex in _excludeNameContains)
                    {
                        if (!string.IsNullOrEmpty(ex) && n.Contains(ex.ToLowerInvariant())) { excluded = true; break; }
                    }
                    if (excluded) continue;

                    // Score based on preferred substrings
                    int score = 0;
                    foreach (var inc in _preferredNameContains)
                    {
                        if (!string.IsNullOrEmpty(inc) && n.Contains(inc.ToLowerInvariant())) score += 10;
                    }
                    // Prefer sprites closer in hierarchy (shallow depth)
                    int depth = 0; var t = sr.transform; while (t != null && t != transform) { depth++; t = t.parent; }
                    score -= depth; // shallower is better

                    if (score > bestScore)
                    {
                        bestScore = score; best = sr.transform;
                    }
                }
                if (best != null) _spriteTarget = best;
            }
        }
        if (_spriteTarget != null) _baseLocalPosition = _spriteTarget.localPosition;
        if (_extraTargets != null && _extraTargets.Length > 0)
        {
            _extraBaseLocalPositions = new Vector3[_extraTargets.Length];
            for (int i = 0; i < _extraTargets.Length; i++)
            {
                var etx = _extraTargets[i];
                _extraBaseLocalPositions[i] = etx != null ? etx.localPosition : Vector3.zero;
            }
        }
    }

    public void PlayArc(Vector2 localOffset)
    {
        PlayArc(localOffset, _defaultDuration, _defaultMode, _defaultPeakHeight, _horizontalCurve, _verticalCurve, _returnToBase, _returnDuration);
    }

    public void PlayArc(Vector2 localOffset, float duration, ArcMode mode, float peakHeight, AnimationCurve horiz, AnimationCurve vert, bool returnToBase, float returnDuration)
    {
        if (_spriteTarget == null) return;
        if (_running != null) StopCoroutine(_running);
        _running = StartCoroutine(ArcRoutine(localOffset, duration, mode, peakHeight, horiz, vert, returnToBase, returnDuration));
    }

    private IEnumerator ArcRoutine(Vector2 localOffset, float duration, ArcMode mode, float peakHeight, AnimationCurve horiz, AnimationCurve vert, bool returnToBase, float returnDuration)
    {
        if (horiz == null) horiz = _horizontalCurve;
        if (vert == null) vert = _verticalCurve;
        if (_spriteTarget == null) yield break;

        _baseLocalPosition = _spriteTarget.localPosition;
        if (_extraTargets != null && _extraTargets.Length > 0)
        {
            if (_extraBaseLocalPositions == null || _extraBaseLocalPositions.Length != _extraTargets.Length)
                _extraBaseLocalPositions = new Vector3[_extraTargets.Length];
            for (int i = 0; i < _extraTargets.Length; i++)
            {
                var etx = _extraTargets[i];
                _extraBaseLocalPositions[i] = etx != null ? etx.localPosition : Vector3.zero;
            }
        }
        duration = Mathf.Max(0.0001f, duration);
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float ht = Mathf.Clamp01(t);
            // Horizontal interpolation
            Vector2 h = _verticalOnly ? Vector2.zero : (localOffset * Mathf.Clamp01(horiz.Evaluate(ht)));

            // Vertical offset
            float yOff = 0f;
            switch (mode)
            {
                case ArcMode.Projectile:
                    // Simple parabola peaking at t=0.5: y = 4h t(1-t)
                    yOff = 4f * peakHeight * ht * (1f - ht);
                    break;
                case ArcMode.Bell:
                    // Bell via sin(pi t)
                    yOff = Mathf.Sin(Mathf.PI * ht) * peakHeight;
                    break;
            }

            // Optional vertical curve shaping (post-scale)
            yOff *= Mathf.Max(0f, vert.Evaluate(ht));

            Vector3 offset = new Vector3(h.x, h.y + yOff, 0f);
            _spriteTarget.localPosition = _baseLocalPosition + offset;

            // Move extras with the same offset, preserving their own base local positions
            if (_extraTargets != null && _extraTargets.Length > 0)
            {
                for (int i = 0; i < _extraTargets.Length; i++)
                {
                    var et = _extraTargets[i];
                    if (et == null) continue;
                    Vector3 basePos = (_extraBaseLocalPositions != null && i < _extraBaseLocalPositions.Length) ? _extraBaseLocalPositions[i] : et.localPosition;
                    et.localPosition = basePos + offset;
                }
            }
            yield return null;
        }

        if (returnToBase)
        {
            float rDur = Mathf.Max(0.0001f, returnDuration);
            float r = 0f;
            Vector3 start = _spriteTarget.localPosition;
            while (r < 1f)
            {
                r += Time.deltaTime / rDur;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(r));
                _spriteTarget.localPosition = Vector3.Lerp(start, _baseLocalPosition, alpha);

                if (_extraTargets != null && _extraTargets.Length > 0)
                {
                    for (int i = 0; i < _extraTargets.Length; i++)
                    {
                        var et = _extraTargets[i];
                        if (et == null) continue;
                        Vector3 basePos = (_extraBaseLocalPositions != null && i < _extraBaseLocalPositions.Length) ? _extraBaseLocalPositions[i] : et.localPosition;
                        // Lerp back extras to their own bases
                        et.localPosition = Vector3.Lerp(et.localPosition, basePos, alpha);
                    }
                }
                yield return null;
            }
        }
        else
        {
            _spriteTarget.localPosition = _baseLocalPosition;
            if (_extraTargets != null && _extraTargets.Length > 0)
            {
                for (int i = 0; i < _extraTargets.Length; i++)
                {
                    var et = _extraTargets[i];
                    if (et == null) continue;
                    Vector3 basePos = (_extraBaseLocalPositions != null && i < _extraBaseLocalPositions.Length) ? _extraBaseLocalPositions[i] : et.localPosition;
                    et.localPosition = basePos;
                }
            }
        }

        _running = null;
    }
}
