using UnityEngine;

public class ColdShotMineInstance : MonoBehaviour
{
    [SerializeField, Min(0f)] private float _armDelay = 0.4f;
    [SerializeField, Min(0f)] private float _triggerRadius = 0.75f;
    [SerializeField, Min(0f)] private float _explosionRadius = 1.5f;
    [SerializeField, Min(0)] private int _damage = 6;
    [SerializeField] private LayerMask _enemyMask;
    

    private bool _armed = false;
    private bool _detonated = false;
    private float _spawnTime;
    private bool _traveling = false;
    private Vector3 _travelTarget;
    private float _travelSpeed = 0f;
    private SpriteRenderer _sr;
    

    [Header("Spent Husk")]
    [Tooltip("Leave behind a non-functional husk sprite after detonation.")]
    [SerializeField] private bool _leaveHusk = true;
    [Tooltip("Color applied to husk.")]
    [SerializeField] private Color _huskColor = new Color(0.3f,0.3f,0.3f,0.85f);
    [Tooltip("How long the husk remains before it fades out. 0 = destroy immediately.")]
    [SerializeField, Min(0f)] private float _huskLifetime = 3f;
    [Tooltip("If >0, the husk will alpha-fade over this duration (clamped to its lifetime). 0 = no fade (static).")]
    [SerializeField, Min(0f)] private float _huskFadeDuration = 1.25f;
    [Tooltip("Sorting order for husk (set lower than active mine). -5 recommended.")]
    [SerializeField] private int _huskSortingOrder = -5;

    [Header("Explosion VFX")]
    [Tooltip("Prefab spawned at the mine's position on detonation (e.g., particles + AOE circle prefab with fade).")]
    [SerializeField] private GameObject _explosionVfxPrefab;

    private void Awake()
    {
        _spawnTime = Time.time;
        _sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (_traveling)
        {
            float step = _travelSpeed * Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, _travelTarget, step);
            if (Vector3.SqrMagnitude(transform.position - _travelTarget) < 0.0001f)
            {
                _traveling = false;
                // Restart arm timing from landing moment
                _spawnTime = Time.time;
            }
        }

        if (!_traveling && !_armed && Time.time >= _spawnTime + _armDelay)
        {
            _armed = true;
        }

        if (_armed && !_detonated)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _triggerRadius, _enemyMask);
            if (hits != null && hits.Length > 0)
            {
                Detonate();
            }
        }
    }

    public void ForceDetonate() => Detonate();

    public void LaunchTo(Vector3 worldTarget, float speed)
    {
        _travelTarget = worldTarget;
        _travelSpeed = Mathf.Max(0.1f, speed);
        _traveling = true;
        _armed = false; // ensure not armed mid-flight
    }

    // Runtime configuration (called by ability after instantiation)
    public void SetContactFuseDelay(float seconds) { /* feature removed */ }

    public void SetExplosionRadius(float radius)
    {
        if (radius <= 0f) return;
        _explosionRadius = radius;
    }

    private void Detonate()
    {
        if (_detonated) return;
        _detonated = true;
    float blastRadius = _explosionRadius;
        if (_sr != null)
        {
            // Keep a reference to sprite data for husk duplication before modifications
            if (_leaveHusk)
            {
                SpawnHusk();
            }
            _sr.enabled = false; // hide original sprite (we spawn explosion VFX here later)
        }
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, blastRadius, _enemyMask);
        foreach (var h in hits)
        {
            if (h == null) continue;
            var health = h.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
            }
        }
        // Spawn explosion VFX (if assigned)
        if (_explosionVfxPrefab != null)
        {
            Instantiate(_explosionVfxPrefab, transform.position, Quaternion.identity);
        }
        // TODO: SFX spawn (object pool recommended)
        Destroy(gameObject); // original mine object removed; husk (if any) lives separately
    }

    private void SpawnHusk()
    {
        if (_sr == null || _sr.sprite == null) return;
        var go = new GameObject(name + "_Husk");
        go.transform.position = transform.position;
        go.transform.rotation = transform.rotation;
        go.transform.localScale = transform.localScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _sr.sprite;
        sr.sortingLayerID = _sr.sortingLayerID;
        sr.sortingOrder = _huskSortingOrder;
        sr.color = _huskColor;
        // Saturation handling removed
        if (_huskLifetime <= 0f)
        {
            Destroy(go); return;
        }
        if (_huskFadeDuration > 0f)
        {
            StartCoroutine(FadeAndDestroyRoutine(go, sr, _huskLifetime, _huskFadeDuration));
        }
        else
        {
            Destroy(go, _huskLifetime);
        }
    }

    private System.Collections.IEnumerator FadeAndDestroyRoutine(GameObject husk, SpriteRenderer sr, float lifeTime, float fadeDuration)
    {
        float start = Time.time;
        float end = start + lifeTime;
        float fadeStart = end - Mathf.Clamp(fadeDuration, 0f, lifeTime);
        Color original = sr != null ? sr.color : Color.white;
        while (Time.time < end)
        {
            if (sr != null && Time.time >= fadeStart && fadeDuration > 0f)
            {
                float t = Mathf.InverseLerp(fadeStart, end, Time.time);
                var c = original; c.a = Mathf.Lerp(original.a, 0f, t); sr.color = c;
            }
            yield return null;
        }
        if (husk != null) Destroy(husk);
    }

    

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = _armed ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _triggerRadius);
        Gizmos.color = new Color(1f, 0.3f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}
