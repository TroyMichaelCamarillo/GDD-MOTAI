using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lite Overcharge: after a brief wind-up, the Tesla cannon becomes overcharged for a duration.
/// While active, at 7 rps it launches electric zaps up to lightningCountPerTarget (visual only)
/// towards up to 6 targets per tick around the unit, prioritizing projectiles (destroyed) over enemies (7 damage each).
/// </summary>
[DisallowMultipleComponent]
public class LiteOverchargeTesla : MonoBehaviour
{
    [Header("Activation")]
    [SerializeField, Min(0f)] private float _windupDelay = 0.3f;
    [SerializeField, Min(0f)] private float _duration = 8f;
    [SerializeField, Min(0.1f)] private float _rps = 7f; // ticks per second

    [Header("Targeting")] 
    [SerializeField, Min(0.1f)] private float _radius = 6f;
    [Tooltip("Layers considered 'projectiles' to be destroyed on zap.")]
    [SerializeField] private LayerMask _projectileMask;
    [Tooltip("Layers of projectiles to ignore (e.g., player's own bullets). These will not be targeted or destroyed.")]
    [SerializeField] private LayerMask _ignoreProjectileMask;
    [Tooltip("Layers considered 'enemies' to be damaged on zap.")]
    [SerializeField] private LayerMask _enemyMask;

    [Header("Effects")] 
    [SerializeField] private GameObject[] _lightningPrefabs = new GameObject[0]; // optional visual-only
    [SerializeField] private bool _pickSequential = false;
    [SerializeField, Min(1)] private int _maxLightningPerTick = 6;
    [SerializeField, Min(0f)] private float _enemyDamage = 7f;
    [SerializeField] private bool _destroyProjectileRoot = true;
    [Tooltip("Optional layer name to set on spawned lightning instances so they are not treated as projectiles.")]
    [SerializeField] private string _lightningLayerName = "UtilsOfPlayer";

    private bool _running;
    private readonly Collider2D[] _scanBuffer = new Collider2D[64];
    private int _seqIndex;
    private int _lightningLayerId = -1;

    private void Awake()
    {
        if (!string.IsNullOrEmpty(_lightningLayerName))
        {
            int id = LayerMask.NameToLayer(_lightningLayerName);
            if (id >= 0) _lightningLayerId = id;
        }
        if (_projectileMask.value == 0)
        {
            int m = LayerMask.GetMask("Projectiles", "EnemyProjectile", "Projectile");
            _projectileMask = m == 0 ? 0 : m;
        }
        if (_ignoreProjectileMask.value == 0)
        {
            // Default to player's projectile layer if named "Projectiles" exists
            int m = LayerMask.GetMask("Projectiles");
            _ignoreProjectileMask = m == 0 ? 0 : m;
        }
        if (_enemyMask.value == 0)
        {
            int m = LayerMask.GetMask("Enemies");
            _enemyMask = m == 0 ? 0 : m;
        }
    }

    [Header("Input")]
    [Tooltip("If true, respond to generic SendMessage methods OnSkill/OnAbility. Leave off to avoid conflicts with other abilities.")]
    [SerializeField] private bool _listenToGenericAbilityMessages = false;

    // Input System SendMessage compatible (guarded)
    private void OnSkill() { if (_listenToGenericAbilityMessages) Activate(); }
    private void OnAbility() { if (_listenToGenericAbilityMessages) Activate(); }

    // New explicit input for overcharge
    public void OnOvercharge(InputValue value)
    {
        if (!value.isPressed) return;
        Activate();
    }

    public void Activate()
    {
        if (_running) return;
        StartCoroutine(RunOvercharge());
    }

    private IEnumerator RunOvercharge()
    {
        _running = true;
        if (_windupDelay > 0f)
            yield return new WaitForSeconds(_windupDelay);

        float tick = 1f / Mathf.Max(0.01f, _rps);
        float end = Time.time + _duration;
        while (Time.time < end)
        {
            DoTick();
            yield return new WaitForSeconds(tick);
        }
        _running = false;
    }

    private void DoTick()
    {
        // Scan for targets
    var hits = Physics2D.OverlapCircleAll(transform.position, _radius);
    int count = hits != null ? hits.Length : 0;
    if (count <= 0) return;

        // Select up to 6 targets, prioritize projectiles then enemies.
        int limit = Mathf.Max(1, _maxLightningPerTick);
        var chosen = new List<Collider2D>(limit);
        // First pass: projectiles
        for (int i = 0; i < count && chosen.Count < limit; i++)
        {
            var c = hits[i]; if (c == null) continue;
            int layerBit = 1 << c.gameObject.layer;
            bool isProj = _projectileMask.value != 0 && ((_projectileMask.value & layerBit) != 0);
            bool isIgnored = _ignoreProjectileMask.value != 0 && ((_ignoreProjectileMask.value & layerBit) != 0);
            if (isProj && !isIgnored)
            {
                chosen.Add(c);
            }
        }
        // Second pass: enemies (avoid duplicates)
        for (int i = 0; i < count && chosen.Count < limit; i++)
        {
            var c = hits[i]; if (c == null) continue;
            if (chosen.Contains(c)) continue;
            bool isEnemyLayer = _enemyMask.value != 0 && ((_enemyMask.value & (1 << c.gameObject.layer)) != 0);
            bool isEnemyTag = !isEnemyLayer && c.CompareTag("Enemy");
            if (isEnemyLayer || isEnemyTag)
            {
                chosen.Add(c);
            }
        }

        if (chosen.Count == 0) return;

        int spawned = 0;
        for (int i = 0; i < chosen.Count && spawned < limit; i++)
        {
            var c = chosen[i]; if (c == null) continue;
            var go = c.gameObject;
            int layerBit = 1 << go.layer;
            bool isProjectile = _projectileMask.value != 0 && ((_projectileMask.value & layerBit) != 0);
            bool isIgnored = _ignoreProjectileMask.value != 0 && ((_ignoreProjectileMask.value & layerBit) != 0);

            // Spawn lightning visuals from player towards target
            SpawnLightning(go.transform.position);
            spawned++;

            if (isProjectile && !isIgnored)
            {
                Destroy(_destroyProjectileRoot ? go.transform.root.gameObject : go);
            }
            else
            {
                var hc = c.GetComponent<HealthController>();
                if (hc == null)
                {
                    // try on parent
                    hc = c.GetComponentInParent<HealthController>();
                }
                if (hc != null && _enemyDamage > 0f)
                {
                    hc.TakeDamage(_enemyDamage);
                }
            }
        }
    }

    private void SpawnLightning(Vector3 targetPosition)
    {
        var prefab = PickLightningPrefab();
        if (prefab == null) return;
        Vector3 origin = transform.position;
        Vector2 dir = (Vector2)(targetPosition - origin);
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var rot = Quaternion.Euler(0f, 0f, angle);
        var go = Instantiate(prefab, origin, rot);
        if (_lightningLayerId >= 0) SetLayerRecursive(go, _lightningLayerId);
    }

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

    private void SetLayerRecursive(GameObject obj, int layer)
    {
        if (obj == null) return;
        obj.layer = layer;
        foreach (Transform t in obj.transform)
        {
            if (t == null) continue;
            SetLayerRecursive(t.gameObject, layer);
        }
    }
}
