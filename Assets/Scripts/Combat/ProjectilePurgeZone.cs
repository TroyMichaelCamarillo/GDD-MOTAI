using System.Collections.Generic;
using System.Collections;
using UnityEngine;

/// <summary>
/// Stationary zone that destroys projectiles on contact. Also performs an initial overlap sweep.
/// The lifetime is controlled externally by the spawner (or call Activate).
/// </summary>
[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public class ProjectilePurgeZone : MonoBehaviour
{
    [Tooltip("Layers considered 'projectiles' to be destroyed.")]
    [SerializeField] private LayerMask _projectileMask;
    [Tooltip("If true, destroys the root GameObject of the projectile collider.")]
    [SerializeField] private bool _destroyRoot = true;
    [Tooltip("Optional radius for an initial sweep if the collider is not set to overlap.")]
    [SerializeField, Min(0f)] private float _initialSweepPadding = 0.05f;
    [Tooltip("Optional AudioSource to play when zone activates.")]
    [SerializeField] private AudioSource _audioOnActivate;

    [Header("Zap Visuals & Audio")]
    [Tooltip("Optional lightning prefabs to spawn from origin towards destroyed projectiles.")]
    [SerializeField] private GameObject[] _zapPrefabs = new GameObject[0];
    [SerializeField] private bool _zapPickSequential = false;
    [Tooltip("Optional layer name to assign to zap instances so they won't be treated as projectiles.")]
    [SerializeField] private string _zapLayerName = "UtilsOfPlayer";
    [SerializeField, Min(1)] private int _maxZapsPerFrame = 6;
    [SerializeField] private AudioClip _zapClip;
    [SerializeField, Range(0f,1f)] private float _zapVolume = 1f;
    [Tooltip("Origin for zaps. If null, uses this object's transform.")]
    [SerializeField] private Transform _originOverride;
    [Tooltip("Sound played once when the zone performs its final expand+fade.")]
    [SerializeField] private AudioClip _finalClip;
    [SerializeField, Range(0f,1f)] private float _finalVolume = 1f;

    [Header("End Effects")]
    [Tooltip("Duration of the final expand (seconds) before fading out.")]
    [SerializeField, Min(0f)] private float _endExpandDuration = 0.25f;
    [Tooltip("Scale multiplier reached at the end of the final expand.")]
    [SerializeField, Min(0.01f)] private float _endExpandScaleMul = 1.25f;
    [Tooltip("Duration of the fade-out after expand (seconds).")]
    [SerializeField, Min(0f)] private float _endFadeDuration = 0.4f;

    [Header("Enemy Gating")] 
    [Tooltip("If true, the zone only purges/creates zaps while an enemy is within a radius around the origin (player).")]
    [SerializeField] private bool _gateByEnemyPresence = true;
    [SerializeField, Min(0f)] private float _enemyDetectRadius = 6f;
    [SerializeField] private LayerMask _enemyLayerMask;

    [Header("Zap Distance Scaling")] 
    [Tooltip("Scale zap visuals based on distance from origin to projectile.")]
    [SerializeField] private bool _stretchZapByDistance = true;
    [SerializeField, Min(0f)] private float _minZapScale = 0.6f;
    [SerializeField, Min(0f)] private float _maxZapScale = 1.8f;
    [Tooltip("If true, scale along local X only (length). If false, uniform scale.")]
    [SerializeField] private bool _zapScaleAlongXOnly = true;

    private Collider2D _col;
    private int _zapLayerId = -1;
    private int _frameZapBudget;
    private int _seqIndex;

    private void Awake()
    {
        _col = GetComponent<Collider2D>();
        if (_col != null) _col.isTrigger = true;
        if (!string.IsNullOrEmpty(_zapLayerName))
        {
            int id = LayerMask.NameToLayer(_zapLayerName);
            if (id >= 0) _zapLayerId = id;
        }
        if (_projectileMask.value == 0)
        {
            // Try common names; fallback to everything
            int m = LayerMask.GetMask("Projectiles", "EnemyProjectile", "Projectile");
            _projectileMask = m == 0 ? ~0 : m;
        }
        if (_enemyLayerMask.value == 0)
        {
            int m = LayerMask.GetMask("Enemies");
            _enemyLayerMask = m == 0 ? 0 : m;
        }
    }

    private void LateUpdate()
    {
        _frameZapBudget = Mathf.Max(1, _maxZapsPerFrame);
    }

    public void Activate(float lifetime)
    {
        _frameZapBudget = Mathf.Max(1, _maxZapsPerFrame);
        // Initial sweep based on collider bounds
        if (_col != null)
        {
            if (!_gateByEnemyPresence || IsEnemyNearby())
            {
                var b = _col.bounds;
                var center = (Vector2)b.center;
                var size = (Vector2)b.size + Vector2.one * _initialSweepPadding * 2f;
                var hits = Physics2D.OverlapBoxAll(center, size, 0f, _projectileMask);
                DestroyProjectiles(hits);
            }
        }
        if (_audioOnActivate != null) { _audioOnActivate.Play(); }
        if (lifetime > 0f)
        {
            if (_endExpandDuration > 0f || _endFadeDuration > 0f)
            {
                StartCoroutine(EndEffectsRoutine(lifetime));
            }
            else
            {
                Destroy(gameObject, lifetime);
            }
        }
    }

    private void FixedUpdate()
    {
        if (_col == null) return;
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        var b = _col.bounds;
        var center = (Vector2)b.center;
        var size = (Vector2)b.size + Vector2.one * _initialSweepPadding * 2f;
        var hits = Physics2D.OverlapBoxAll(center, size, 0f, _projectileMask);
        DestroyProjectiles(hits);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        if (((1 << other.gameObject.layer) & _projectileMask) == 0) return;
        ZapAndDestroy(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (_gateByEnemyPresence && !IsEnemyNearby()) return;
        if (((1 << other.gameObject.layer) & _projectileMask) == 0) return;
        ZapAndDestroy(other);
    }

    private void DestroyProjectiles(Collider2D[] cols)
    {
        if (cols == null) return;
        var dedup = new HashSet<GameObject>();
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i]; if (c == null) continue;
            if (dedup.Add(c.transform.root.gameObject))
            {
                ZapAndDestroy(c);
            }
        }
    }

    private void DestroyOne(GameObject go)
    {
        var target = _destroyRoot ? go.transform.root.gameObject : go;
        Destroy(target);
    }

    private void ZapAndDestroy(Collider2D c)
    {
        if (c == null) return;
        SpawnZap(c.bounds.center);
        DestroyOne(c.gameObject);
    }

    private void SpawnZap(Vector3 target)
    {
        if (_frameZapBudget <= 0) return;
        var prefab = PickZapPrefab();
        if (prefab != null)
        {
            _frameZapBudget--;
            Vector3 origin = _originOverride != null ? _originOverride.position : transform.position;
            Vector2 dir = (Vector2)(target - origin);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, 0f, angle);
            var go = Instantiate(prefab, origin, rot);
            if (_zapLayerId >= 0) SetLayerRecursive(go, _zapLayerId);

            // Distance-based scaling
            if (_stretchZapByDistance && _enemyDetectRadius > 0f)
            {
                float dist = Vector2.Distance(origin, target);
                float t = Mathf.Clamp01(dist / _enemyDetectRadius);
                float scale = Mathf.Lerp(_minZapScale, _maxZapScale, t);
                var s = go.transform.localScale;
                if (_zapScaleAlongXOnly)
                    go.transform.localScale = new Vector3(s.x * scale, s.y, s.z);
                else
                    go.transform.localScale = s * scale;
            }
        }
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

    private IEnumerator EndEffectsRoutine(float totalLifetime)
    {
        // Compute timings
        float expandT = Mathf.Max(0f, _endExpandDuration);
        float fadeT = Mathf.Max(0f, _endFadeDuration);
        float preDelay = Mathf.Max(0f, totalLifetime - (expandT + fadeT));

        // Wait until near the end
        if (preDelay > 0f)
            yield return new WaitForSeconds(preDelay);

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

    private GameObject PickZapPrefab()
    {
        if (_zapPrefabs == null || _zapPrefabs.Length == 0) return null;
        if (_zapPickSequential)
        {
            int idx = Mathf.Abs(_seqIndex++) % _zapPrefabs.Length;
            return _zapPrefabs[idx];
        }
        return _zapPrefabs[Random.Range(0, _zapPrefabs.Length)];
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
