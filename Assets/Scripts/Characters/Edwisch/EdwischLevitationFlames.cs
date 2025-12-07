using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns flame sprites that drift downward toward a target (e.g., ground/feet) while Edwisch is levitating.
/// Independent of damage; purely visual. Dependent on EdwischUltimate state.
/// </summary>
public class EdwischLevitationFlames : MonoBehaviour
{
    [Header("Dependencies")]
    [Tooltip("Ultimate to read levitation state from. If null, will search in parents.")]
    [SerializeField] private EdwischUltimate _ultimate;

    [Header("Spawn Settings")]
    [SerializeField] private GameObject _flamePrefab;
    [Tooltip("Flames spawned per second while levitating.")]
    [SerializeField, Min(0f)] private float _spawnRate = 40f;
    [Tooltip("Random local offset box around the source to vary spawn positions.")]
    [SerializeField] private Vector2 _spawnJitter = new Vector2(0.3f, 0.15f);
    [Tooltip("Spawn from bottom/feet instead of the source transform.")]
    [SerializeField] private bool _spawnFromBottom = true;
    [Tooltip("Small upward offset applied when spawning from bottom to avoid clipping.")]
    [SerializeField] private float _spawnVerticalOffset = 0.02f;

    [Header("Path Settings")]
    [Tooltip("Transform near the bottom/feet. Flames travel from source to this target.")]
    [SerializeField] private Transform _targetBottom;
    [Tooltip("If true, ignore target and always move flames downward in world space.")]
    [SerializeField] private bool _forceDownward = true;
    [Tooltip("When forcing downward, how far to travel if no ground is found.")]
    [SerializeField, Min(0.05f)] private float _downwardDistance = 1.25f;
    [Tooltip("Raycast downward to stop at ground instead of fixed distance (2D physics).")]
    [SerializeField] private bool _useGroundRaycast = false;
    [SerializeField] private LayerMask _groundMask;
    [SerializeField, Min(0.1f)] private float _raycastMaxDistance = 5f;
    [Tooltip("Small upward offset after ground hit to avoid z-fighting/clipping.")]
    [SerializeField] private float _groundHitYOffset = 0.02f;
    [Tooltip("Lifetime in seconds for flame to travel.")]
    [SerializeField, Min(0.05f)] private float _lifetime = 0.9f;
    [Tooltip("Optional travel easing.")]
    [SerializeField] private AnimationCurve _travelEase;

    [Header("Spread")]
    [Tooltip("Maximum horizontal offset applied at the end of the path to create a spread.")]
    [SerializeField, Min(0f)] private float _endSpreadX = 0.35f;
    [Tooltip("How the spread scales over lifetime (0..1). 0=none, 1=full spread.")]
    [SerializeField] private AnimationCurve _spreadEase;

    [Header("Scale/Alpha")]
    [SerializeField] private Vector2 _scaleRange = new Vector2(0.7f, 1.3f);
    [Tooltip("Fraction of life where flame fades out (0..1).")]
    [SerializeField, Range(0f, 1f)] private float _fadeOutFraction = 0.3f;

    [Header("Source")]
    [Tooltip("Spawn source; defaults to this.transform if null.")]
    [SerializeField] private Transform _source;

    private float _spawnTimer;

    private void Awake()
    {
        if (_ultimate == null) _ultimate = GetComponentInParent<EdwischUltimate>();
        if (_source == null) _source = transform;
        if (_travelEase == null)
        {
            _travelEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.5f),
                new Keyframe(0.7f, 1.05f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }
        if (_spreadEase == null)
        {
            _spreadEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 1.5f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }
    }

    private void Update()
    {
    if (_ultimate == null || !_ultimate.IsLevitating || _flamePrefab == null) return;
    if (!_forceDownward && _targetBottom == null) return;

        // Scale spawn speed with airborne factor so it eases in/out along with levitation
        float scaledRate = _spawnRate * Mathf.Clamp01(_ultimate.AirborneFactor);
        if (scaledRate <= 0f) return;
        float interval = 1f / scaledRate;
        _spawnTimer += Time.deltaTime;
        while (_spawnTimer >= interval)
        {
            _spawnTimer -= interval;
            SpawnFlameOnce();
        }
    }

    private void SpawnFlameOnce()
    {
        Vector3 src = _source.position;
        // Anchor at bottom/feet when requested
        if (_spawnFromBottom)
        {
            if (_targetBottom != null)
            {
                src = _targetBottom.position;
            }
            else if (TryGetVisualBottom(out var visualBottom))
            {
                src = visualBottom;
            }
            // Only horizontal jitter at feet; small upward offset to avoid clipping with ground
            src.x += Random.Range(-_spawnJitter.x, _spawnJitter.x);
            src.y += _spawnVerticalOffset;
        }
        else
        {
            // Jitter around generic source
            src.x += Random.Range(-_spawnJitter.x, _spawnJitter.x);
            src.y += Random.Range(-_spawnJitter.y, _spawnJitter.y);
        }

        // Per-flame lateral spread target
        float lateralOffset = (_endSpreadX > 0f) ? Random.Range(-_endSpreadX, _endSpreadX) : 0f;

        Vector3 dst;
        if (_forceDownward)
        {
            Vector3 castOrigin = new Vector3(src.x + lateralOffset, src.y, src.z);
            if (_useGroundRaycast)
            {
                // Prefer 2D physics; fallback to 3D
                RaycastHit2D hit2D = Physics2D.Raycast(castOrigin, Vector2.down, _raycastMaxDistance, _groundMask);
                if (hit2D.collider != null)
                {
                    dst = new Vector3(hit2D.point.x, hit2D.point.y + _groundHitYOffset, src.z);
                    // ensure lateral maintained
                    dst.x = castOrigin.x;
                }
                else if (Physics.Raycast(castOrigin, Vector3.down, out RaycastHit hit3D, _raycastMaxDistance, _groundMask))
                {
                    dst = hit3D.point + Vector3.up * _groundHitYOffset;
                    dst.x = castOrigin.x;
                }
                else
                {
                    dst = castOrigin + Vector3.down * _downwardDistance;
                }
            }
            else
            {
                dst = castOrigin + Vector3.down * _downwardDistance;
            }
        }
        else
        {
            // target mode: move slightly below target bottom and apply lateral spread
            Vector3 baseTarget = (_targetBottom != null ? _targetBottom.position : src) + new Vector3(0f, -0.15f, 0f);
            baseTarget.x += lateralOffset;
            dst = baseTarget;
        }

        var go = Instantiate(_flamePrefab, src, Quaternion.identity);
        float s = Random.Range(_scaleRange.x, _scaleRange.y);
        go.transform.localScale *= s;

        // neutralize physics
        var rb2d = go.GetComponent<Rigidbody2D>();
        if (rb2d != null)
        {
            rb2d.bodyType = RigidbodyType2D.Kinematic;
            rb2d.gravityScale = 0f;
            rb2d.linearVelocity = Vector2.zero;
            rb2d.angularVelocity = 0f;
        }
        var rb3d = go.GetComponent<Rigidbody>();
        if (rb3d != null)
        {
            rb3d.isKinematic = true;
            rb3d.useGravity = false;
            rb3d.linearVelocity = Vector3.zero;
            rb3d.angularVelocity = Vector3.zero;
        }

        StartCoroutine(TravelAndFade(go, src, dst, _lifetime));
    }

    // Attempts to compute a reasonable bottom point from visible SpriteRenderers.
    private bool TryGetVisualBottom(out Vector3 bottom)
    {
        bottom = Vector3.zero;
        var renderers = GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers == null || renderers.Length == 0) return false;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                b.Encapsulate(renderers[i].bounds);
            }
        }
        bottom = new Vector3(b.center.x, b.min.y, transform.position.z);
        return true;
    }

    private IEnumerator TravelAndFade(GameObject go, Vector3 start, Vector3 end, float duration)
    {
        if (duration <= 0f)
        {
            if (go != null) Destroy(go);
            yield break;
        }
        var renderers = go != null ? go.GetComponentsInChildren<SpriteRenderer>(true) : null;
        float[] originalAlphas = null;
        if (renderers != null && renderers.Length > 0)
        {
            originalAlphas = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalAlphas[i] = renderers[i] != null ? renderers[i].color.a : 1f;
            }
        }
        float t = 0f;
        while (t < duration && go != null)
        {
            float p = Mathf.Clamp01(t / duration);
            float k = _travelEase != null ? _travelEase.Evaluate(p) : p;
            // apply spread ease along the path to introduce subtle horizontal drift
            Vector3 pos = Vector3.LerpUnclamped(start, end, k);
            if (_endSpreadX > 0f && _spreadEase != null)
            {
                float s = _spreadEase.Evaluate(p);
                // LerpUnclamped already accounts for end.x; no extra needed here for target-based spread
                // Keeping hook for future mid-path sway if desired
            }
            go.transform.position = pos;

            if (_fadeOutFraction > 0f && renderers != null)
            {
                float fadeStart = 1f - _fadeOutFraction;
                if (p >= fadeStart)
                {
                    float fadeT = Mathf.InverseLerp(fadeStart, 1f, p);
                    float alphaMul = 1f - fadeT;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        var r = renderers[i];
                        if (r == null) continue;
                        var c = r.color;
                        c.a = (originalAlphas != null ? originalAlphas[i] : c.a) * alphaMul;
                        r.color = c;
                    }
                }
            }

            t += Time.deltaTime;
            yield return null;
        }
        if (go != null)
        {
            Destroy(go);
        }
    }
}
