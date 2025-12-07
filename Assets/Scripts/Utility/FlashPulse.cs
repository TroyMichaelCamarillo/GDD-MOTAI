using System.Collections;
using UnityEngine;

namespace EarthenReverie.Utility
{
    /// <summary>
    /// Flashes a SpriteRenderer's color alpha between two values over time for a duration.
    /// </summary>
    [DisallowMultipleComponent]
    public class FlashPulse : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float _minAlpha = 0.3f;
        [SerializeField, Range(0f, 1f)] private float _maxAlpha = 1f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 6f; // cycles per second
        [SerializeField, Min(0f)] private float _duration = 1f;

        private SpriteRenderer[] _renderers;

        private void OnEnable()
        {
            _renderers = GetComponentsInChildren<SpriteRenderer>();
            StartCoroutine(Pulse());
        }

        private IEnumerator Pulse()
        {
            float t = 0f;
            float time = 0f;
            while (time < _duration)
            {
                // t goes 0..1..0..1 using sine
                t += Time.deltaTime * _pulseSpeed * Mathf.PI * 2f;
                float s = (Mathf.Sin(t) + 1f) * 0.5f; // 0..1
                float a = Mathf.Lerp(_minAlpha, _maxAlpha, s);
                ApplyAlpha(a);
                time += Time.deltaTime;
                yield return null;
            }
        }

        private void ApplyAlpha(float alpha)
        {
            if (_renderers == null) return;
            foreach (var sr in _renderers)
            {
                if (sr == null) continue;
                var c = sr.color;
                c.a = alpha;
                sr.color = c;
            }
        }

        public void Configure(float minAlpha, float maxAlpha, float pulseSpeed, float duration)
        {
            _minAlpha = Mathf.Clamp01(minAlpha);
            _maxAlpha = Mathf.Clamp01(maxAlpha);
            _pulseSpeed = Mathf.Max(0f, pulseSpeed);
            _duration = Mathf.Max(0f, duration);
        }
    }
}
