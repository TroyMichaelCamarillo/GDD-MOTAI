using UnityEngine;

/// <summary>
/// Utility component: fades a SpriteRenderer's alpha over a fadeDuration (clamped within lifetime) then destroys the GameObject.
/// Attach and call Begin() immediately after adding.
/// </summary>
public class TempFadeAndDestroy : MonoBehaviour
{
    private SpriteRenderer _sr;
    private float _lifeTime;
    private float _fadeDuration;
    private float _startTime;
    private float _fadeStartTime;
    private Color _originalColor;

    public void Begin(SpriteRenderer sr, float lifeTime, float fadeDuration)
    {
        _sr = sr;
        _lifeTime = Mathf.Max(0f, lifeTime);
        _fadeDuration = Mathf.Clamp(fadeDuration, 0f, _lifeTime);
        _startTime = Time.time;
        _fadeStartTime = _lifeTime - _fadeDuration + _startTime;
        if (_sr != null) _originalColor = _sr.color;
    }

    private void Update()
    {
        if (_sr == null)
        {
            Destroy(gameObject);
            return;
        }
        float t = Time.time - _startTime;
        if (t >= _lifeTime)
        {
            Destroy(gameObject);
            return;
        }
        if (_fadeDuration > 0f && Time.time >= _fadeStartTime)
        {
            float fadeT = Mathf.InverseLerp(_fadeStartTime, _startTime + _lifeTime, Time.time);
            var c = _originalColor;
            c.a = Mathf.Lerp(_originalColor.a, 0f, fadeT);
            _sr.color = c;
        }
    }
}