using System.Collections;
using UnityEngine;

/// <summary>
/// Handles rocket flight from spawn to target, optional facing-to-velocity and spin,
/// then triggers an AoE explosion: spawns an indicator prefab (with easing + fade) and applies damage.
/// </summary>
[DisallowMultipleComponent]
public class FcRocket : MonoBehaviour
{
    // Fired when the rocket explodes (after damage/knockback are applied)
    public event System.Action Exploded;
    private enum Mode { Fly, Drop }
    private Mode _mode = Mode.Fly;
    private Vector3 _target;
    private float _speed;
    private bool _alignToVelocity;
    private float _spinDps;

    private float _damage;
    private float _radius;
    private LayerMask _enemyMask;

    private GameObject _indicatorPrefab;
    private float _indicatorDuration;
    private AnimationCurve _indicatorScaleEase;
    private float _indicatorScaleTime;
    private int _indicatorSortingOrder;
    private Color _indicatorTint;

    // Knockback
    private float _knockbackForce;
    private float _knockbackDuration;

    // Optional Line-of-Sight blockers mask; if set, only damage enemies with clear LOS
    private LayerMask _losBlockers;

    private Transform _spriteTransform; // optional child to spin
    
    [Header("Audio")] 
    [SerializeField] private AudioClip _explosionClip; 
    [SerializeField, Range(0f,1f)] private float _explosionVolume = 1f; 
    private AudioSource _audio;

    // Drop-mode state
    private float _dropDelay = 0f;
    private float _dropTimer = 0f;

    public void Init(
        Vector3 target,
        float speed,
        bool alignToVelocity,
        float spinDps,
        float damage,
        float radius,
        LayerMask enemyMask,
        GameObject indicatorPrefab,
        float indicatorDuration,
        AnimationCurve indicatorScaleEase,
        float indicatorScaleTime,
        int indicatorSortingOrder,
        Color indicatorTint,
        float knockbackForce,
        float knockbackDuration
    )
    {
        _target = target;
        _speed = Mathf.Max(0.01f, speed);
        _alignToVelocity = alignToVelocity;
        _spinDps = Mathf.Max(0f, spinDps);
        _damage = Mathf.Max(0f, damage);
        _radius = Mathf.Max(0f, radius);
        _enemyMask = enemyMask;
        _indicatorPrefab = indicatorPrefab;
        _indicatorDuration = Mathf.Max(0f, indicatorDuration);
        _indicatorScaleEase = indicatorScaleEase != null ? indicatorScaleEase : AnimationCurve.EaseInOut(0, 0, 1, 1);
        _indicatorScaleTime = Mathf.Max(0.01f, indicatorScaleTime);
        _indicatorSortingOrder = indicatorSortingOrder;
        _indicatorTint = indicatorTint;
    _knockbackForce = Mathf.Max(0f, knockbackForce);
    _knockbackDuration = Mathf.Max(0f, knockbackDuration);

        // Try to find a sprite child to spin independently of root rotation
        _spriteTransform = FindSpriteChild(transform);

        enabled = true; // start Update()
    }

    /// <summary>
    /// Optionally limit AoE damage to targets visible from the explosion center (blocked by given mask).
    /// </summary>
    public void SetLineOfSightBlockers(LayerMask blockers)
    {
        _losBlockers = blockers;
    }

    /// <summary>
    /// Override the explosion audio clip and volume at runtime.
    /// </summary>
    public void SetExplosionAudio(AudioClip clip, float volume)
    {
        _explosionClip = clip;
        _explosionVolume = Mathf.Clamp01(volume);
    }

    // Drop-from-above variant: assume the object is already spawned at (target.x, target.y + height)
    public void InitDrop(
        Vector3 target,
        float speed,
        float dropDelay,
        bool alignToVelocity,
        float spinDps,
        float damage,
        float radius,
        LayerMask enemyMask,
        GameObject indicatorPrefab,
        float indicatorDuration,
        AnimationCurve indicatorScaleEase,
        float indicatorScaleTime,
        int indicatorSortingOrder,
        Color indicatorTint,
        float knockbackForce,
        float knockbackDuration
    )
    {
        _mode = Mode.Drop;
        _target = target;
        _speed = Mathf.Max(0.01f, speed);
        _alignToVelocity = alignToVelocity;
        _spinDps = Mathf.Max(0f, spinDps);
        _damage = Mathf.Max(0f, damage);
        _radius = Mathf.Max(0f, radius);
        _enemyMask = enemyMask;
        _indicatorPrefab = indicatorPrefab;
        _indicatorDuration = Mathf.Max(0f, indicatorDuration);
        _indicatorScaleEase = indicatorScaleEase != null ? indicatorScaleEase : AnimationCurve.EaseInOut(0, 0, 1, 1);
        _indicatorScaleTime = Mathf.Max(0.01f, indicatorScaleTime);
        _indicatorSortingOrder = indicatorSortingOrder;
        _indicatorTint = indicatorTint;
        _knockbackForce = Mathf.Max(0f, knockbackForce);
        _knockbackDuration = Mathf.Max(0f, knockbackDuration);
        _spriteTransform = FindSpriteChild(transform);
        _dropDelay = Mathf.Max(0f, dropDelay);
        _dropTimer = 0f;
        enabled = true;
    }

    private void Awake()
    {
        _audio = GetComponent<AudioSource>();
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f; // 2D sound
        }
        enabled = false; // wait for Init
    }

    private void Update()
    {
        if (_mode == Mode.Fly)
        {
            Vector3 pos = transform.position;
            Vector3 toTarget = _target - pos;
            float dist = toTarget.magnitude;

            if (dist <= _speed * Time.deltaTime)
            {
                transform.position = _target;
                OnArrive();
                return;
            }

            Vector3 dir = toTarget / dist;
            transform.position = pos + dir * (_speed * Time.deltaTime);

            if (_alignToVelocity)
            {
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, ang);
            }

            if (_spinDps > 0f)
            {
                if (_spriteTransform != null)
                    _spriteTransform.Rotate(0f, 0f, _spinDps * Time.deltaTime, Space.Self);
                else
                    transform.Rotate(0f, 0f, _spinDps * Time.deltaTime, Space.Self);
            }
        }
        else // Mode.Drop
        {
            if (_dropTimer < _dropDelay)
            {
                _dropTimer += Time.deltaTime;
                return;
            }

            Vector3 pos = transform.position;
            // Move straight down at speed until we reach target.y
            float step = _speed * Time.deltaTime;
            float remaining = pos.y - _target.y;
            if (remaining <= step)
            {
                pos.y = _target.y;
                transform.position = pos;
                OnArrive();
                return;
            }
            pos.y -= step;
            transform.position = pos;

            if (_alignToVelocity)
            {
                transform.rotation = Quaternion.Euler(0f, 0f, -90f); // face downward
            }

            if (_spinDps > 0f)
            {
                if (_spriteTransform != null)
                    _spriteTransform.Rotate(0f, 0f, _spinDps * Time.deltaTime, Space.Self);
                else
                    transform.Rotate(0f, 0f, _spinDps * Time.deltaTime, Space.Self);
            }
        }
    }

    private void OnArrive()
    {
        // Play explosion sound via DestructionAudio component if available
        var destructionAudio = GetComponent<EarthenReverie.Utility.DestructionAudio>();
        if (destructionAudio != null)
        {
            destructionAudio.PlayDestructionSound();
        }
        else
        {
            // Fallback to direct audio playback
            if (_explosionClip != null && _audio != null)
            {
                _audio.PlayOneShot(_explosionClip, _explosionVolume);
            }
        }

        // Spawn indicator and apply damage
        SpawnIndicatorAt(_target);
        ApplyAoeDamageAndKnockback(_target);
        // Notify listeners that explosion happened
        try { Exploded?.Invoke(); } catch {}
        Destroy(gameObject);
    }

    private void SpawnIndicatorAt(Vector3 position)
    {
        if (_indicatorPrefab == null)
            return;

        var go = Instantiate(_indicatorPrefab, position, Quaternion.identity);

        // If prefab uses AoeIndicatorSpawner, configure it
        var spawner = go.GetComponent<AoeIndicatorSpawner>();
        if (spawner != null)
        {
            spawner.radius = _radius;
            spawner.duration = _indicatorDuration;
            spawner.sortingOrder = _indicatorSortingOrder;
            spawner.color = _indicatorTint;
            spawner.spawnOnStart = true; // Start will spawn
            return;
        }

        // Otherwise, try to configure a SpriteRenderer directly
        var sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            // Tint
            var c = sr.color; c.r = _indicatorTint.r; c.g = _indicatorTint.g; c.b = _indicatorTint.b; c.a = _indicatorTint.a; sr.color = c;
            sr.sortingOrder = _indicatorSortingOrder;

            // Compute target uniform scale so sprite diameter matches radius*2
            float diameter = _radius * 2f;
            float spriteWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            float targetScale = spriteWidth > 0.0001f ? (diameter / spriteWidth) : 1f;
            go.transform.localScale = Vector3.one * 0.01f; // start tiny

            // Add fade
            var fade = go.GetComponent<SpriteFadeAndDestroy>();
            if (fade == null) fade = go.AddComponent<SpriteFadeAndDestroy>();
            fade.duration = _indicatorDuration;

            // Ease scale up
            var scaler = go.AddComponent<ScaleEase>();
            scaler.Init(targetScale, _indicatorScaleTime, _indicatorScaleEase);
        }
    }

    private void ApplyAoeDamageAndKnockback(Vector3 center)
    {
        Collider2D[] hits;
        if (_enemyMask.value != 0)
        {
            hits = Physics2D.OverlapCircleAll(center, _radius, _enemyMask);
        }
        else
        {
            hits = Physics2D.OverlapCircleAll(center, _radius);
        }
        if (hits == null || hits.Length == 0) return;

        foreach (var hit in hits)
        {
            if (hit == null) continue;
            if (_enemyMask.value == 0 && !hit.CompareTag("Enemy")) continue;

            // If LOS mask is set, ensure clear line of sight from center to target
            if (_losBlockers.value != 0)
            {
                Vector2 to = (Vector2)hit.bounds.center - (Vector2)center;
                float dist = to.magnitude;
                if (dist > 0.0001f)
                {
                    Vector2 dir = to / dist;
                    var block = Physics2D.Raycast(center, dir, dist, _losBlockers);
                    if (block.collider != null)
                    {
                        continue; // blocked
                    }
                }
            }
            var health = hit.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
            }

            if (_knockbackForce > 0f)
            {
                Vector2 dir = ((Vector2)hit.transform.position - (Vector2)center);
                float dist = dir.magnitude;
                if (dist > 0.0001f) dir /= dist; else dir = Random.insideUnitCircle.normalized;

                // Optional simple linear falloff
                float falloff = Mathf.Clamp01(1f - (dist / Mathf.Max(0.0001f, _radius)));
                float force = _knockbackForce * falloff;

                var rb = hit.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
                {
                    rb.AddForce(dir * force, ForceMode2D.Impulse);
                }
                else
                {
                    // Kinematic or no RB: displace over time
                    var kb = hit.GetComponent<KnockbackDisplacer>();
                    if (kb == null)
                    {
                        kb = hit.gameObject.AddComponent<KnockbackDisplacer>();
                    }
                    kb.StartDisplace(dir * force, _knockbackDuration);
                }
            }
        }
    }

    private static Transform FindSpriteChild(Transform root)
    {
        var sr = root.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.transform : null;
    }
}

/// <summary>
/// Scales an object from small to target using an easing curve.
/// </summary>
[DisallowMultipleComponent]
public class ScaleEase : MonoBehaviour
{
    private float _targetScale = 1f;
    private float _time = 0.25f;
    private AnimationCurve _ease;

    public void Init(float targetScale, float time, AnimationCurve ease)
    {
        _targetScale = Mathf.Max(0.0001f, targetScale);
        _time = Mathf.Max(0.01f, time);
        _ease = ease != null ? ease : AnimationCurve.EaseInOut(0, 0, 1, 1);
        StartCoroutine(DoScale());
    }

    private IEnumerator DoScale()
    {
        float t = 0f;
        var start = Vector3.one * 0.01f;
        var end = Vector3.one * _targetScale;
        while (t < _time)
        {
            float n = Mathf.Clamp01(t / _time);
            float k = Mathf.Clamp01(_ease.Evaluate(n));
            transform.localScale = Vector3.LerpUnclamped(start, end, k);
            t += Time.deltaTime;
            yield return null;
        }
        transform.localScale = end;
    }
}
