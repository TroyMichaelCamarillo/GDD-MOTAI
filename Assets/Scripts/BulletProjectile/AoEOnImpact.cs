using UnityEngine;

/// <summary>
/// Attach to a projectile to trigger an AoE on first impact with anything (or with enemies only if desired).
/// Spawns an indicator prefab with easing + fade and applies damage to enemies within radius.
/// </summary>
[DisallowMultipleComponent]
public class AoEOnImpact : MonoBehaviour
{
    [SerializeField] private float _radius = 1.5f;
    [SerializeField] private float _damage = 8f;
    [SerializeField] private LayerMask _enemyMask;
    [SerializeField] private GameObject _indicatorPrefab;
    [SerializeField] private float _indicatorDuration = 0.5f;
    [SerializeField] private AnimationCurve _indicatorScaleEase = null; // default in Awake
    [SerializeField] private float _indicatorScaleTime = 0.25f;
    [SerializeField] private int _indicatorSortingOrder = -1;
    [SerializeField] private Color _indicatorTint = new Color(1f,1f,1f,0.35f);
    [SerializeField, Tooltip("Only explode when colliding with enemies (mask/tag). If false, explode on any hit.")]
    private bool _onlyExplodeOnEnemy = true;
    [SerializeField, Tooltip("Ignore collisions for a brief moment after spawn to avoid self-overlap explosions.")]
    private float _spawnGrace = 0.03f;

    [Header("Knockback")]
    [SerializeField, Min(0f)] private float _knockbackForce = 4f;
    [SerializeField, Min(0f)] private float _knockbackDuration = 0.15f;

    [Header("Audio")]
    [SerializeField] private AudioClip _explosionClip;
    [SerializeField, Range(0f,1f)] private float _explosionVolume = 1f;

    private bool _triggered = false;
    private float _spawnTime;

    private void Awake()
    {
        if (_indicatorScaleEase == null)
        {
            _indicatorScaleEase = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }
    }

    private void OnEnable()
    {
        _spawnTime = Time.time;
    }

    public void Configure(float radius, float damage, LayerMask enemyMask,
        GameObject indicatorPrefab, float indicatorDuration, AnimationCurve indicatorScaleEase,
        float indicatorScaleTime, int indicatorSortingOrder, Color indicatorTint,
        AudioClip explosionClip, float explosionVolume)
    {
        _radius = radius;
        _damage = damage;
        _enemyMask = enemyMask;
        _indicatorPrefab = indicatorPrefab;
        _indicatorDuration = indicatorDuration;
        _indicatorScaleEase = indicatorScaleEase != null ? indicatorScaleEase : AnimationCurve.EaseInOut(0, 0, 1, 1);
        _indicatorScaleTime = Mathf.Max(0.01f, indicatorScaleTime);
        _indicatorSortingOrder = indicatorSortingOrder;
        _indicatorTint = indicatorTint;
        _explosionClip = explosionClip;
        _explosionVolume = explosionVolume;
    }

    // Helper for external configuration (used by PlayerShoot via SendMessage)
    public void SetKnockback(Vector2 forceAndDuration)
    {
        _knockbackForce = Mathf.Max(0f, forceAndDuration.x);
        _knockbackDuration = Mathf.Max(0f, forceAndDuration.y);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsPastGrace()) return;
        var col = collision.collider;
        if (!_onlyExplodeOnEnemy || IsEnemy(col.gameObject))
        {
            Vector2 p = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)transform.position;
            TryExplode(p);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPastGrace()) return;
        if (!_onlyExplodeOnEnemy || IsEnemy(other.gameObject))
        {
            // Use collider closest point as impact position
            Vector2 point = other.bounds.ClosestPoint(transform.position);
            TryExplode(point);
        }
    }

    private void TryExplode(Vector2 point)
    {
        if (_triggered) return;
        _triggered = true;

        // Play sound at position
        if (_explosionClip != null)
        {
            AudioSource.PlayClipAtPoint(_explosionClip, point, _explosionVolume);
        }

        SpawnIndicator(point);
        ApplyDamage(point);

        // Destroy projectile after explosion
        Destroy(gameObject);
    }

    private bool IsPastGrace()
    {
        return Time.time - _spawnTime >= _spawnGrace;
    }

    private bool IsEnemy(GameObject go)
    {
        if (go == null) return false;
        if (_enemyMask.value != 0)
        {
            if (((1 << go.layer) & _enemyMask.value) != 0) return true;
        }
        // Fallback: tag or presence of HealthController
        if (go.CompareTag("Enemy")) return true;
        return go.GetComponent<HealthController>() != null;
    }

    private void SpawnIndicator(Vector2 position)
    {
        if (_indicatorPrefab == null) return;
        var go = Instantiate(_indicatorPrefab, position, Quaternion.identity);

        var spawner = go.GetComponent<AoeIndicatorSpawner>();
        if (spawner != null)
        {
            spawner.radius = _radius;
            spawner.duration = _indicatorDuration;
            spawner.sortingOrder = _indicatorSortingOrder;
            spawner.color = _indicatorTint;
            spawner.spawnOnStart = true;
            return;
        }

        // Otherwise configure a SpriteRenderer directly
        var sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = _indicatorTint;
            sr.sortingOrder = _indicatorSortingOrder;

            float diameter = _radius * 2f;
            float spriteWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            float targetScale = spriteWidth > 0.0001f ? (diameter / spriteWidth) : 1f;
            go.transform.localScale = Vector3.one * 0.01f;

            var fade = go.GetComponent<SpriteFadeAndDestroy>();
            if (fade == null) fade = go.AddComponent<SpriteFadeAndDestroy>();
            fade.duration = _indicatorDuration;

            var scaler = go.GetComponent<ScaleEase>();
            if (scaler == null) scaler = go.AddComponent<ScaleEase>();
            scaler.Init(targetScale, _indicatorScaleTime, _indicatorScaleEase);
        }
    }

    private void ApplyDamage(Vector2 center)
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
            var health = hit.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
            }

            // Knockback
            if (_knockbackForce > 0f)
            {
                Vector2 dir = ((Vector2)hit.transform.position - center);
                float dist = dir.magnitude;
                if (dist > 0.0001f) dir /= dist; else dir = Random.insideUnitCircle.normalized;
                float falloff = Mathf.Clamp01(1f - (dist / Mathf.Max(0.0001f, _radius)));
                float force = _knockbackForce * falloff;

                var rb = hit.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
                {
                    rb.AddForce(dir * force, ForceMode2D.Impulse);
                }
                else
                {
                    var kb = hit.GetComponent<KnockbackDisplacer>();
                    if (kb == null) kb = hit.gameObject.AddComponent<KnockbackDisplacer>();
                    kb.StartDisplace(dir * force, _knockbackDuration);
                }
            }
        }
    }
}
