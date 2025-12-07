using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Reflects enemy projectiles that approach from the front cone into the opposite direction,
/// with a visible arc that rotates to follow the cursor. 7s cooldown.
public class EdwischReflect : MonoBehaviour
{
    [Header("Visuals")]
    [Tooltip("Arc prefab to show while the reflect window is active.")]
    [SerializeField] private GameObject _arcPrefab;
    [Tooltip("Scale applied to the arc instance (x,y). Leave at (1,1) to use prefab scale.")]
    [SerializeField] private Vector2 _arcScale = new Vector2(1f, 1f);
    [Tooltip("Sorting order override for arc SpriteRenderer (optional). Use -1 to keep prefab's order.")]
    [SerializeField] private int _arcSortingOrder = -1;

    [Header("Reflect Window")]
    [Tooltip("How long the reflect window stays active after pressing the input (seconds).")]
    [SerializeField] private float _activeDuration = 0.35f;
    [Tooltip("Cooldown in seconds after the reflect ends.")]
    [SerializeField] private float _cooldownSeconds = 7f;

    [Header("Geometry")]
    [Tooltip("Front cone half-angle in degrees for reflecting projectiles.")]
    [SerializeField] private float _coneHalfAngleDeg = 50f;
    [Tooltip("Max distance from the player within which projectiles can be reflected.")]
    [SerializeField] private float _reflectRadius = 2.5f;
    [Tooltip("Layer mask for enemy projectiles to reflect.")]
    [SerializeField] private LayerMask _enemyProjectileMask;

    [Header("Physics")]
    [Tooltip("Speed multiplier applied to reflected projectile velocity magnitude (1 keeps original speed).")]
    [SerializeField] private float _speedMultiplierOnReflect = 1f;

    [Header("Audio (optional)")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _activateSfx;
    [Tooltip("Sound played each time a projectile is successfully reflected (bounced). Optional.")]
    [SerializeField] private AudioClip _reflectSfx;
    [Range(0f, 1f)] [SerializeField] private float _reflectSfxVolume = 1f;

    [Header("Dependencies")]
    [Tooltip("Optional: Prevent reflect while ultimate is active.")]
    [SerializeField] private EdwischUltimate _ultimate;

    // Input is handled via PlayerInput Send Messages: the action named "Skill" should call OnSkill(InputValue)

    private Camera _camera;
    private float _activeTimer = 0f;
    private float _cooldownTimer = 0f;
    private GameObject _arcInstance;
    private readonly HashSet<int> _alreadyReflected = new HashSet<int>();

    private void Awake()
    {
        _camera = Camera.main;
        if (_audioSource == null) _audioSource = GetComponentInChildren<AudioSource>();
        if (_ultimate == null) _ultimate = GetComponentInParent<EdwischUltimate>();
    }

    // No OnEnable/OnDisable input wiring needed.

    private void Update()
    {
        if (_cooldownTimer > 0f) _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);

        if (_activeTimer > 0f)
        {
            _activeTimer -= Time.deltaTime;
            // Keep arc following cursor and centered on player
            if (_arcInstance != null)
            {
                _arcInstance.transform.position = transform.position;
                Vector2 aimDir = GetAimDirection();
                float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
                _arcInstance.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            if (_activeTimer <= 0f)
            {
                DeactivateArc();
                _cooldownTimer = _cooldownSeconds;
            }
        }
    }

    private void FixedUpdate()
    {
        if (_activeTimer <= 0f) return;
        Vector2 pos = transform.position;
        Vector2 aim = GetAimDirection();
        float cosHalf = Mathf.Cos(_coneHalfAngleDeg * Mathf.Deg2Rad);

        // Detect enemy projectiles within radius
        var hits = Physics2D.OverlapCircleAll(pos, _reflectRadius, _enemyProjectileMask);
        foreach (var col in hits)
        {
            if (!col) continue;
            var go = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
            int id = go.GetInstanceID();
            if (_alreadyReflected.Contains(id)) continue;

            // Ensure we only interact with enemy projectiles and not our own
            if (go.GetComponent<PlayerProjectile>() != null) continue;
            var ep = go.GetComponent<EnemyProjectile>();
            if (ep == null) continue;

            Vector2 toProj = (Vector2)go.transform.position - pos;
            float dist = toProj.magnitude;
            if (dist <= 0.001f) continue;
            Vector2 dir = toProj / dist;
            // Front-cone test relative to cursor aim
            float dot = Vector2.Dot(aim, dir);
            if (dot < cosHalf) continue; // not in front cone

            // Reflect its velocity
            var rb2d = go.GetComponent<Rigidbody2D>();
            if (rb2d != null)
            {
                Vector2 v = rb2d.linearVelocity;
                float speed = v.magnitude;
                if (speed <= 0.01f) speed = _reflectRadius; // fallback
                Vector2 reflected = Vector2.Reflect(v, aim.normalized);
                if (reflected.sqrMagnitude < 0.0001f)
                {
                    // If reflection degenerates, shoot it away from player along aim
                    reflected = aim * speed;
                }
                rb2d.linearVelocity = reflected.normalized * (speed * Mathf.Max(0.01f, _speedMultiplierOnReflect));
            }
            else
            {
                // Try 3D rigidbody
                var rb3d = go.GetComponent<Rigidbody>();
                if (rb3d != null)
                {
                    Vector3 v = rb3d.linearVelocity;
                    float speed = v.magnitude;
                    Vector3 reflected = Vector3.Reflect(v, (Vector3)aim.normalized);
                    if (reflected.sqrMagnitude < 0.0001f)
                        reflected = (Vector3)aim * speed;
                    rb3d.linearVelocity = reflected.normalized * (speed * Mathf.Max(0.01f, _speedMultiplierOnReflect));
                }
            }

            // Mark reflected in component if present so it now damages enemies
            ep.SetReflected(true);

            _alreadyReflected.Add(id);

            // Play reflect/bounce SFX once per projectile
            if (_audioSource != null && _reflectSfx != null)
            {
                _audioSource.PlayOneShot(_reflectSfx, _reflectSfxVolume);
            }
        }
    }

    // PlayerInput (Send Messages): action named 'Skill' should call this
    public void OnSkill(InputValue value)
    {
        if (!value.isPressed) return;
        TryActivate();
    }

    public bool TryActivate()
    {
        if (_activeTimer > 0f) return false; // already active
        if (_cooldownTimer > 0f) return false; // on cooldown
        if (_ultimate != null && _ultimate.IsActive) return false; // disabled during ult
        _activeTimer = _activeDuration;
        _alreadyReflected.Clear();
        ActivateArc();
        if (_audioSource != null && _activateSfx != null)
        {
            _audioSource.PlayOneShot(_activateSfx);
        }
        return true;
    }

    private void ActivateArc()
    {
        if (_arcPrefab == null) return;
        if (_arcInstance == null)
        {
            _arcInstance = Instantiate(_arcPrefab, transform.position, Quaternion.identity, transform);
            _arcInstance.transform.localScale = new Vector3(_arcScale.x, _arcScale.y, 1f);
            if (_arcSortingOrder != -1)
            {
                var sr = _arcInstance.GetComponentInChildren<SpriteRenderer>();
                if (sr != null) sr.sortingOrder = _arcSortingOrder;
            }
        }
        else
        {
            _arcInstance.SetActive(true);
        }
        // Align immediately
        Vector2 aim = GetAimDirection();
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        _arcInstance.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        _arcInstance.transform.position = transform.position;
    }

    private void DeactivateArc()
    {
        if (_arcInstance != null)
        {
            _arcInstance.SetActive(false);
        }
    }

    private Vector2 GetAimDirection()
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return transform.right;
        Vector3 mp = Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : (Vector3)Input.mousePosition;
        Vector3 wp = _camera.ScreenToWorldPoint(new Vector3(mp.x, mp.y, -_camera.transform.position.z));
        Vector3 dir = (wp - transform.position);
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.0001f) return transform.right;
        return ((Vector2)dir).normalized;
    }

    private void OnDrawGizmosSelected()
    {
        // Draw front cone and radius for debugging
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f);
        Vector2 pos = transform.position;
        Vector2 aim = Application.isPlaying ? GetAimDirection() : (Vector2)transform.right;
        float halfRad = _coneHalfAngleDeg * Mathf.Deg2Rad;
        Vector2 left = Rotate(aim, +halfRad) * _reflectRadius;
        Vector2 right = Rotate(aim, -halfRad) * _reflectRadius;
        Gizmos.DrawLine(pos, pos + left);
        Gizmos.DrawLine(pos, pos + right);
        Gizmos.DrawWireSphere(pos, _reflectRadius);
    }

    private static Vector2 Rotate(Vector2 v, float radians)
    {
        float c = Mathf.Cos(radians); float s = Mathf.Sin(radians);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
}
