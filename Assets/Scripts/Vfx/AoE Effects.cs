using UnityEngine;

/// <summary>
/// Fades a SpriteRenderer's alpha to 0 over a specified duration, then optionally destroys the GameObject.
/// </summary>
[DisallowMultipleComponent]
public class SpriteFadeAndDestroy : MonoBehaviour
{
    [Min(0f)] public float duration = 0.5f;
    public bool destroyOnEnd = true;
    [Tooltip("Easing curve for the fade. X: time (0-1), Y: alpha multiplier (1->0)")]
    public AnimationCurve ease = AnimationCurve.Linear(0f, 1f, 1f, 0f);

    private SpriteRenderer _sr;
    private float _elapsed;
    private float _startAlpha = 1f;

    private void Awake()
    {
        _sr = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (_sr != null)
            _startAlpha = _sr.color.a;

        if (duration <= 0f)
        {
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = 0f;
                _sr.color = c;
            }
            if (destroyOnEnd)
                Destroy(gameObject);
        }
    }

    private void Update()
    {
        if (duration <= 0f) return;

        _elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(_elapsed / duration);
        float eased = ease != null ? Mathf.Clamp01(ease.Evaluate(t)) : t;

        if (_sr != null)
        {
            var c = _sr.color;
            // By default, curve is 1->0; multiply by start alpha
            c.a = Mathf.Lerp(_startAlpha, 0f, eased);
            _sr.color = c;
        }

        if (t >= 1f && destroyOnEnd)
        {
            Destroy(gameObject);
        }
    }
}
