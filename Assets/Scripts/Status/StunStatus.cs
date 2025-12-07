using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simple timed stun component: disables movement/AI by setting a flag on an optional interface
/// and/or zeroing out Rigidbody2D velocity. You can expand this to integrate with your AI.
/// </summary>
[DisallowMultipleComponent]
public class StunStatus : MonoBehaviour
{
    private float _endTime;
    private bool _active;
    private Rigidbody2D _rb;
    private MovementBase _movement;
    private float _savedSpeed;
    private bool _hadMovement;
    private readonly List<Behaviour> _disabledBehaviours = new List<Behaviour>();
    private RigidbodyConstraints2D _savedConstraints;
    private bool _frozeConstraints;
    [Header("Stun VFX (optional)")]
    [Tooltip("Prefab to spawn on the target while stunned. Leave empty to skip visual.")]
    [SerializeField] private GameObject _stunVfxPrefab;
    private GameObject _spawnedVfx;

    // Optional: if your AI implements this interface, we toggle it during stun
    public interface IStunnable
    {
        void OnStunStart();
        void OnStunEnd();
    }

    public static void Apply(GameObject target, float duration)
    {
        if (target == null || duration <= 0f) return;
        var s = target.GetComponent<StunStatus>();
        if (s == null) s = target.AddComponent<StunStatus>();
        s.StartStun(duration);
    }

    public static void Apply(GameObject target, float duration, GameObject vfxPrefab)
    {
        if (target == null || duration <= 0f) return;
        var s = target.GetComponent<StunStatus>();
        if (s == null) s = target.AddComponent<StunStatus>();
        if (vfxPrefab != null) s.ConfigureVfxPrefab(vfxPrefab);
        s.StartStun(duration);
    }

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _movement = GetComponent<MovementBase>() ?? GetComponentInParent<MovementBase>();
    }

    private void StartStun(float duration)
    {
        _endTime = Time.time + duration;
        if (!_active)
        {
            _active = true;
            // Movement suppression
            if (_movement != null)
            {
                _savedSpeed = _movement.GetSpeed();
                _movement.SetSpeed(0f);
                _hadMovement = true;
            }
            // Disable common attack/AI behaviours by name heuristic
            DisableBehavioursForStun();
            // Spawn stun VFX
            if (_stunVfxPrefab != null)
            {
                _spawnedVfx = Instantiate(_stunVfxPrefab, transform.position, Quaternion.identity, transform);
            }
            var st = GetComponent<IStunnable>();
            if (st != null) st.OnStunStart();
        }
    }

    private void Update()
    {
        if (!_active) return;

        // Basic effect: stop rigidbody
        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
        }

        if (Time.time >= _endTime)
        {
            EndStun();
        }
    }

    public void ConfigureVfxPrefab(GameObject prefab)
    {
        _stunVfxPrefab = prefab;
        // If stun already active and no VFX spawned yet, spawn now
        if (_active && _stunVfxPrefab != null && _spawnedVfx == null)
        {
            _spawnedVfx = Instantiate(_stunVfxPrefab, transform.position, Quaternion.identity, transform);
        }
    }

    private void EndStun()
    {
        _active = false;
        // Restore physics constraints
        if (_rb != null && _frozeConstraints)
        {
            _rb.constraints = _savedConstraints;
            _frozeConstraints = false;
        }
        // Restore movement speed if we modified it
        if (_hadMovement && _movement != null)
        {
            _movement.SetSpeed(_savedSpeed);
        }
        // Re-enable behaviours we disabled
        for (int i = 0; i < _disabledBehaviours.Count; i++)
        {
            if (_disabledBehaviours[i] != null)
            {
                _disabledBehaviours[i].enabled = true;
            }
        }
        _disabledBehaviours.Clear();
        // Destroy VFX
        if (_spawnedVfx != null)
        {
            Destroy(_spawnedVfx);
            _spawnedVfx = null;
        }
        var st = GetComponent<IStunnable>();
        if (st != null) st.OnStunEnd();
        Destroy(this);
    }

    private static readonly string[] DisableNameHints = new[] { "Attack", "Shoot", "Shooter", "AI", "EnemyControl", "Weapon", "Gun", "Move", "Movement", "Path", "Follow", "Patrol", "Wander", "Chase", "Seek", "Steer", "Nav" };
    private void DisableBehavioursForStun()
    {
        // Search on this target and children for behaviours that look like attack/AI controllers and disable them temporarily.
        var all = GetComponentsInChildren<MonoBehaviour>(true);
        foreach (var mb in all)
        {
            if (mb == null) continue;
            if (mb == (MonoBehaviour)this) continue;
            // Skip core systems that must remain enabled
            if (mb is StunStatus) continue;
            if (mb.GetType().Name == nameof(HealthController)) continue;
            // Only disable behaviours that look like attack/AI controllers by name
            string typeName = mb.GetType().Name;
            bool match = false;
            for (int i = 0; i < DisableNameHints.Length; i++)
            {
                if (typeName.IndexOf(DisableNameHints[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    match = true;
                    break;
                }
            }
            if (!match) continue;
            if (!mb.enabled) continue;
            mb.enabled = false;
            _disabledBehaviours.Add(mb);
        }
        // Additionally freeze Rigidbody2D motion by constraints
        if (_rb != null)
        {
            _savedConstraints = _rb.constraints;
            _rb.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;
            _frozeConstraints = true;
        }
    }

    private void LateUpdate()
    {
        if (!_active) return;
        // Backstop: ensure velocity stays zero even if other scripts set it in Update
        if (_rb != null)
        {
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
        }
    }
}
