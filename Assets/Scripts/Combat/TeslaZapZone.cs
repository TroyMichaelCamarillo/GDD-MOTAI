using System.Collections.Generic;
using System.Collections;
using UnityEngine;

/// <summary>
/// Tesla Zap Zone: attach to a circle prefab with a trigger Collider2D.
/// Any projectile that touches is destroyed, zapped with optional lightning visuals (multiple spawn).
/// Enemies that touch are zapped for fixed damage (once per contact interval) regardless of lightning count.
/// Call Activate(lifetime) to enable and auto-destroy after duration. Performs an initial sweep.
/// </summary>
[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public class TeslaZapZone : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private LayerMask _projectileMask;
    [SerializeField] private LayerMask _enemyMask;
    [Tooltip("Projectiles in these layers will be ignored (e.g., player's bullets). They won't be zapped/destroyed.")]
    [SerializeField] private LayerMask _ignoreProjectileMask;
    [SerializeField] private bool _destroyProjectileRoot = true;
    [SerializeField, Min(0f)] private float _initialSweepPadding = 0.05f;

    [Header("Zap Effects")] 
    [SerializeField] private GameObject[] _lightningPrefabs = new GameObject[0]; // optional
    [SerializeField] private bool _pickSequential = false;
    [SerializeField, Min(1)] private int _maxLightningPerFrame = 6;
    [SerializeField, Min(0f)] private float _enemyDamage = 7f;
    [Tooltip("Optional layer name to set on spawned lightning instances so they are not treated as projectiles.")]
    [SerializeField] private string _lightningLayerName = "UtilsOfPlayer";
    [SerializeField, Min(0f)] private float _enemyRehitDelay = 0.25f; // throttle repeat damage on stay

    [Header("Audio")] 
    [SerializeField] private AudioSource _onActivateAudio;
    [Tooltip("Sound played for each zap (projectile or enemy). Optional.")]
    [SerializeField] private AudioClip _zapClip;
    [SerializeField, Range(0f,1f)] private float _zapVolume = 1f;
    [Tooltip("Sound played once when the zone performs its final expand+fade.")]
    [SerializeField] private AudioClip _finalClip;
    [SerializeField, Range(0f,1f)] private float _finalVolume = 1f;

    [Header("Enemy Gating")] 
    [Tooltip("If true, the zone only processes zaps while at least one enemy is inside a radius around the origin (player).")]
    [SerializeField] private bool _gateByEnemyPresence = true;
    [Tooltip("Radius around the origin (player) used for enemy presence gating and lightning scaling.")]
    [SerializeField, Min(0f)] private float _enemyDetectRadius = 6f;
    [Tooltip("Layers considered as enemies for gating.")]
    [SerializeField] private LayerMask _enemyLayerMask;

    [Header("Lightning Distance Scaling")] 
    [Tooltip("Scale lightning visuals based on distance from origin to target, normalized by the enemy detect radius.")]
    [SerializeField] private bool _stretchLightningByDistance = true;
    [SerializeField, Min(0f)] private float _minLightningScale = 0.6f;
    [SerializeField, Min(0f)] private float _maxLightningScale = 1.8f;
    [Tooltip("If true, scale along local X only (length). If false, uniform scale.")]
    [SerializeField] private bool _lightningScaleAlongXOnly = true;

    [Header("End Effects")] 
    [Tooltip("Duration of the final expand (seconds) before fading out.")]
    [SerializeField, Min(0f)] private float _endExpandDuration = 0.25f;
    [Tooltip("Scale multiplier reached at the end of the final expand.")]
    [SerializeField, Min(0.01f)] private float _endExpandScaleMul = 1.25f;
    [Tooltip("Duration of the fade-out after expand (seconds).")]
    [SerializeField, Min(0f)] private float _endFadeDuration = 0.4f;
    [Tooltip("If true, stop zapping enemies when the final expand starts.")]
    [SerializeField] private bool _disableEnemyZapsOnEnd = true;
    [Tooltip("If true, stop zapping projectiles when the final expand starts.")]
    [SerializeField] private bool _disableProjectileZapsOnEnd = false;

    private readonly Dictionary<Collider2D, float> _enemyNextHit = new();
    [Tooltip("If set, lightning spawns from this transform; otherwise from this zone's transform.")]
    [SerializeField] private Transform _originOverride;
    private int _frameLightningBudget;
    private Collider2D _col;
    private int _lightningLayerId = -1;
    private Rigidbody2D _rb;

    private void Awake()
    {
        _col = GetComponent<Collider2D>();
        if (_col != null) _col.isTrigger = true;
        // Ensure we have a Rigidbody2D so trigger events fire even when other colliders are static
        _rb = GetComponent<Rigidbody2D>();
        if (_rb == null)
        {
            _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.simulated = true;
            _rb.useFullKinematicContacts = false;
            _rb.gravityScale = 0f;
        }
        // Initialize budget so initial sweeps/contacts can spawn lightning on the first frame
        _frameLightningBudget = Mathf.Max(1, _maxLightningPerFrame);
        if (!string.IsNullOrEmpty(_lightningLayerName))
        {
            int id = LayerMask.NameToLayer(_lightningLayerName);
            if (id >= 0) _lightningLayerId = id;
        }
        if (_projectileMask.value == 0)
        {
            int m = LayerMask.GetMask("EnemyProjectile", "Projectiles", "Projectile");
            _projectileMask = m == 0 ? ~0 : m; // fallback to everything if not configured
        }
        if (_enemyMask.value == 0)
        {
            int m = LayerMask.GetMask("Enemies");
            _enemyMask = m == 0 ? 0 : m;
        }
        if (_enemyLayerMask.value == 0)
        {
            int m = LayerMask.GetMask("Enemies");
            _enemyLayerMask = m == 0 ? 0 : m;
        }
        // Do not auto-fill ignore mask; leave it at 0 unless explicitly set in inspector
    }

    private void LateUpdate()
    {
        // Reset lightning visual budget each frame
        _frameLightningBudget = Mathf.Max(1, _maxLightningPerFrame);
    }

    private void FixedUpdate()
    {
        // Continuous sweep to catch non-Rigidbody projectiles that won't generate trigger callbacks
        if (_col == null) return;
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        if (_isEnding && _disableProjectileZapsOnEnd) return;
        if (_projectileMask.value == 0) return;
        var b = _col.bounds;
        Vector2 center = (Vector2)b.center;
        Vector2 size = new Vector2(b.size.x, b.size.y);
        var projectiles = Physics2D.OverlapBoxAll(center, size, 0f, _projectileMask);
        if (projectiles == null || projectiles.Length == 0) return;
        for (int i = 0; i < projectiles.Length; i++)
        {
            var c = projectiles[i];
            if (c == null) continue;
            int lyr = c.gameObject.layer;
            if ((_ignoreProjectileMask.value & (1 << lyr)) != 0) continue;
            ZapProjectiles(c);
        }
    }

    public void Activate(float lifetime)
    {
        // Ensure budget is available for the immediate sweeps below
        _frameLightningBudget = Mathf.Max(1, _maxLightningPerFrame);
        // Initial sweep
        if (_col != null)
        {
            if (!_gateByEnemyPresence || IsEnemyNearby())
            {
            var b = _col.bounds;
            Vector2 center = (Vector2)b.center;
            Vector2 size = new Vector2(b.size.x, b.size.y) + Vector2.one * _initialSweepPadding * 2f;
            var projectiles = Physics2D.OverlapBoxAll(center, size, 0f, _projectileMask);
            foreach (var c in projectiles)
            {
                if (c == null) continue;
                ZapProjectiles(c);
            }

            // Also catch enemies present at start
            if (_enemyMask.value != 0)
            {
                var enemies = Physics2D.OverlapBoxAll(center, size, 0f, _enemyMask);
                foreach (var c in enemies)
                {
                    if (c == null) continue;
                    ZapEnemy(c);
                }
            }
            }
        }

        if (_onActivateAudio != null) _onActivateAudio.Play();

        // Handle end-of-life sequence (expand + final SFX + fade) if any durations are specified
        if (lifetime > 0f && (_endExpandDuration > 0f || _endFadeDuration > 0f))
        {
            StartCoroutine(EndEffectsRoutine(lifetime));
        }
        else if (lifetime > 0f)
        {
            Destroy(gameObject, lifetime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;
        int lyr = other.gameObject.layer;
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        if ((_projectileMask.value & (1 << lyr)) != 0 && (_ignoreProjectileMask.value & (1 << lyr)) == 0)
        {
            if (_isEnding && _disableProjectileZapsOnEnd) return;
            ZapProjectiles(other);
            return;
        }
        if (_enemyMask.value != 0 && (_enemyMask.value & (1 << lyr)) != 0)
        {
            if (_isEnding && _disableEnemyZapsOnEnd) return;
            ZapEnemy(other);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other == null) return;
        int lyr = other.gameObject.layer;
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        if ((_projectileMask.value & (1 << lyr)) != 0 && (_ignoreProjectileMask.value & (1 << lyr)) == 0)
        {
            if (_isEnding && _disableProjectileZapsOnEnd) return;
            ZapProjectiles(other);
            return;
        }
        if (_enemyMask.value != 0 && (_enemyMask.value & (1 << lyr)) != 0)
        {
            // throttle damage on stay
            float now = Time.time;
            if (_isEnding && _disableEnemyZapsOnEnd) return;
            if (!_enemyNextHit.TryGetValue(other, out float next) || now >= next)
            {
                _enemyNextHit[other] = now + _enemyRehitDelay;
                ZapEnemy(other);
            }
        }
    }

    private void ZapProjectiles(Collider2D c)
    {
        if (c == null) return;
        SpawnLightning(c.bounds.center);
        var go = _destroyProjectileRoot ? c.transform.root.gameObject : c.gameObject;
        Destroy(go);
    }

    private void ZapEnemy(Collider2D c)
    {
        if (c == null) return;
        SpawnLightning(c.bounds.center);
        if (_enemyDamage > 0f)
        {
            var hc = c.GetComponent<HealthController>();
            if (hc == null) hc = c.GetComponentInParent<HealthController>();
            if (hc != null)
            {
                hc.TakeDamage(_enemyDamage);
            }
        }
    }

    private void SpawnLightning(Vector3 pos)
    {
        var prefab = PickLightningPrefab();
        if (prefab == null) return;
        if (_frameLightningBudget <= 0) return;
        _frameLightningBudget--;
        Vector3 origin = _originOverride != null ? _originOverride.position : transform.position;
        Vector2 dir = (Vector2)(pos - origin);
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var rot = Quaternion.Euler(0f, 0f, angle);
        var go = Instantiate(prefab, origin, rot);
        if (_lightningLayerId >= 0) SetLayerRecursive(go, _lightningLayerId);

        // Distance-based scaling
        if (_stretchLightningByDistance && _enemyDetectRadius > 0f)
        {
            float dist = Vector2.Distance(origin, pos);
            float t = Mathf.Clamp01(dist / _enemyDetectRadius);
            float scale = Mathf.Lerp(_minLightningScale, _maxLightningScale, t);
            var s = go.transform.localScale;
            if (_lightningScaleAlongXOnly)
                go.transform.localScale = new Vector3(s.x * scale, s.y, s.z);
            else
                go.transform.localScale = s * scale;
        }

        // Play zap SFX if provided
        if (_zapClip != null)
        {
            var src = GetComponent<AudioSource>();
            if (src == null)
            {
                src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            src.PlayOneShot(_zapClip, _zapVolume);
        }
    }

    private bool IsEnemyNearby()
    {
        if (_enemyLayerMask.value == 0 || _enemyDetectRadius <= 0f) return false;
        Vector3 center = _originOverride != null ? _originOverride.position : transform.position;
        var results = new List<Collider2D>(24);
        var filter = ContactFilter2D.noFilter;
        filter.useLayerMask = true;
        filter.layerMask = _enemyLayerMask;
        Physics2D.OverlapCircle(center, _enemyDetectRadius, filter, results);
        return results.Count > 0;
    }

    private IEnumerator EndEffectsRoutine(float totalLifetime)
    {
        // Compute timings
        float expandT = Mathf.Max(0f, _endExpandDuration);
        float fadeT = Mathf.Max(0f, _endFadeDuration);
        float preDelay = Mathf.Max(0f, totalLifetime - (expandT + fadeT));

        // Wait until near the end
        if (preDelay > 0f)
            yield return new WaitForSeconds(preDelay);

        // Mark ending: stop auto-attacks according to settings
        _isEnding = true;

        // Play final SFX once
        if (_finalClip != null)
        {
            var src = GetComponent<AudioSource>();
            if (src == null)
            {
                src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
            }
            src.PlayOneShot(_finalClip, _finalVolume);
        }

        // Cache initial values
        Vector3 startScale = transform.localScale;
        Vector3 endScale = startScale * Mathf.Max(0.01f, _endExpandScaleMul);
        var srs = GetComponentsInChildren<SpriteRenderer>(true);
        int srCount = srs != null ? srs.Length : 0;
        Color[] startColors = new Color[srCount];
        for (int i = 0; i < srCount; i++)
        {
            startColors[i] = srs[i].color;
        }

        // Expand
        if (expandT > 0f)
        {
            float t = 0f;
            while (t < expandT)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / expandT);
                transform.localScale = Vector3.LerpUnclamped(startScale, endScale, k);
                yield return null;
            }
        }
        else
        {
            transform.localScale = endScale;
        }

        // Fade out
        if (fadeT > 0f && srCount > 0)
        {
            float t = 0f;
            while (t < fadeT)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / fadeT);
                for (int i = 0; i < srCount; i++)
                {
                    if (srs[i] == null) continue;
                    var c = startColors[i];
                    c.a = Mathf.Lerp(startColors[i].a, 0f, k);
                    srs[i].color = c;
                }
                yield return null;
            }
        }

        Destroy(gameObject);
    }

    private bool _isEnding = false;

    private int _seqIndex;
    private GameObject PickLightningPrefab()
    {
        if (_lightningPrefabs == null || _lightningPrefabs.Length == 0) return null;
        if (_pickSequential)
        {
            int idx = Mathf.Abs(_seqIndex++) % _lightningPrefabs.Length;
            return _lightningPrefabs[idx];
        }
        return _lightningPrefabs[Random.Range(0, _lightningPrefabs.Length)];
    }

    public void SetOriginOverride(Transform t)
    {
        _originOverride = t;
    }

    private void SetLayerRecursive(GameObject obj, int layer)
    {
        if (obj == null) return;
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            if (child == null) continue;
            SetLayerRecursive(child.gameObject, layer);
        }
    }
}
