using System.Collections;
using UnityEngine;

/// <summary>
/// Simple burn damage-over-time applied to an enemy.
/// - Applies damage each second (DPS) over a duration.
/// - If re-applied while active, it refreshes the remaining duration (single instance behavior).
/// Attach this to enemy GameObjects with a HealthController.
/// </summary>
public class BurnDoT : MonoBehaviour
{
    [SerializeField] private float _damagePerSecond = 2f;
    [SerializeField] private float _duration = 4f;

    private HealthController _health;
    private float _timeRemaining;
    private bool _running;

    private void Awake()
    {
        _health = GetComponent<HealthController>();
        if (_health == null)
        {
            _health = GetComponentInParent<HealthController>();
        }
    }

    public void Apply(float dps, float duration)
    {
        _damagePerSecond = dps;
        _duration = duration;
        // Refresh duration to full on reapply
        _timeRemaining = duration;
        if (!_running)
        {
            StartCoroutine(TickRoutine());
        }
    }

    private IEnumerator TickRoutine()
    {
        _running = true;
        while (_timeRemaining > 0f)
        {
            float dt = Time.deltaTime;
            _timeRemaining -= dt;
            if (_health != null && _damagePerSecond > 0f)
            {
                _health.TakeDamage(_damagePerSecond * dt);
            }
            yield return null;
        }
        _running = false;
    }
}
