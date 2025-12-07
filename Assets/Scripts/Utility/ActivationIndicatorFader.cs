using System.Collections;
using UnityEngine;

namespace EarthenReverie.Utility
{
    /// <summary>
    /// Fades out all SpriteRenderers under this GameObject after a lifetime, then destroys the object.
    /// Useful for temporary indicators.
    /// </summary>
    public class ActivationIndicatorFader : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _lifetime = 0.6f;
        [SerializeField, Min(0f)] private float _fadeDuration = 0.25f;
        [SerializeField] private bool _destroyOnEnd = true;

        private void OnEnable()
        {
            StartCoroutine(FadeRoutine());
        }

        private IEnumerator FadeRoutine()
        {
            if (_lifetime > 0f)
                yield return new WaitForSeconds(_lifetime);

            var renderers = GetComponentsInChildren<SpriteRenderer>(includeInactive: false);
            if (_fadeDuration <= 0f || renderers.Length == 0)
            {
                if (_destroyOnEnd)
                    Destroy(gameObject);
                yield break;
            }

            // Capture original colors
            var original = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                original[i] = renderers[i].color;

            float t = 0f;
            while (t < _fadeDuration)
            {
                t += Time.deltaTime;
                float a = Mathf.Clamp01(1f - (t / _fadeDuration));
                for (int i = 0; i < renderers.Length; i++)
                {
                    var c = original[i];
                    c.a = a * c.a; // scale down alpha
                    if (renderers[i] != null)
                        renderers[i].color = c;
                }
                yield return null;
            }

            if (_destroyOnEnd)
                Destroy(gameObject);
        }

        public void Configure(float lifetime, float fadeDuration)
        {
            _lifetime = Mathf.Max(0f, lifetime);
            _fadeDuration = Mathf.Max(0f, fadeDuration);
        }
    }
}
