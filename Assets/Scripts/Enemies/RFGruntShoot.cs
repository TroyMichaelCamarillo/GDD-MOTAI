using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider2D))] // optional but generally expected on enemies
public class RFGruntShoot : MonoBehaviour
{
    [Header("Fire / Projectile")]
    [SerializeField] private Transform _firePoint;
    [SerializeField] private GameObject _projectilePrefab;
    [Tooltip("Units per second")]
    [SerializeField] private float _projectileSpeed = 10f;
    [Tooltip("Number of projectiles to fire per shot")]
    [SerializeField] private int _projectilesPerShot = 1;

    [Header("Firing / Magazine")]
    [Tooltip("Shots per second (fire rate). Must be > 0.")]
    [SerializeField] private float _shotsPerSecond = 2f;
    [Tooltip("How many shots per magazine (will be floored to int).")]
    [SerializeField] private float _magazineSize = 6f;
    [Tooltip("Seconds to reload after magazine is empty.")]
    [SerializeField] private float _reloadTime = 2f;

    [Header("Behavior Timings")]
    [Tooltip("Seconds to wait before beginning to shoot when LOS becomes clear.")]
    [SerializeField] private float _windupTime = 0.5f;

    [Header("Line of Sight")]
    [Tooltip("Layers that block line-of-sight. Set this in the inspector. If left empty, the script tries to use the layer named \"Collision\".")]
    [SerializeField] private LayerMask _collisionMask = 0;

    [Header("Aim Inaccuracy")]
    [Tooltip("Angle spread in degrees. 0 = perfect aim, 45 = ±22.5° cone, 360 = completely random direction.")]
    [SerializeField] private float _inaccuracy = 0f;

    // runtime
    private int _currentAmmo;
    private bool _isReloading = false;
    private bool _isWinding = false;
    private bool _isFiring = false;
    private Transform _player;
    private IInvisibility _playerInvisibility; // optional reference
    [Header("Stealth Handling")]
    [Tooltip("If true, enemy freezes its facing direction while player invisible instead of snapping elsewhere.")]
    [SerializeField] private bool _freezeAimWhenInvisible = true;
    private Vector2 _lastVisibleDir = Vector2.right;

    private float _fireInterval => _shotsPerSecond > 0f ? (1f / _shotsPerSecond) : Mathf.Infinity;

    private void Awake()
    {
        if (_firePoint == null)
            Debug.LogWarning($"{name}: _firePoint is not assigned. Projectile will spawn at this transform's position instead.");

        // convert magazine float to usable int (floor)
        _currentAmmo = Mathf.Max(1, Mathf.FloorToInt(_magazineSize));

        // If inspector mask is empty try to auto-get "Collision"
        if (_collisionMask == 0)
        {
            int gm = LayerMask.GetMask("CollisionWall");
            if (gm != 0)
            {
                _collisionMask = gm;
            }
            else
            {
                Debug.LogWarning($"{name}: _collisionMask is empty and no layer named \"Collision\" was found. Assign the blocking layer mask in the inspector.");
            }
        }

        // try find player once; will re-find in Update if null
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p)
        {
            _player = p.transform;
            _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
        }
    }

    private void Update()
    {
        // find player if not cached
        if (_player == null)
        {
            var pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null)
            {
                _player = pgo.transform;
                _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
            }
            else return; // no player in scene
        }

        // If player invisible, abort any firing / windup
        if (IsPlayerInvisible())
        {
            _isWinding = false;
            _isFiring = false;
            // Do not update facing / cached direction while invisible
            return;
        }

        if (_isReloading) return;

        if (HasLineOfSightToPlayer())
        {
            if (_currentAmmo > 0 && !_isFiring && !_isWinding)
            {
                StartCoroutine(WindupThenFire());
            }
            else if (_currentAmmo <= 0 && !_isReloading)
            {
                StartCoroutine(ReloadCoroutine());
            }
        }
        else
        {
            // Cancel windup / firing if LOS broken
            _isWinding = false;
            _isFiring = false;
        }
    }

    private bool HasLineOfSightToPlayer()
    {
        if (_player == null) return false;
        if (IsPlayerInvisible()) return false; // treat as no LOS target when invisible

        Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
        Vector2 targetPos = (Vector2)_player.position;
        Vector2 dir = targetPos - origin;
        float dist = dir.magnitude;

        if (dist <= Mathf.Epsilon) return true; // same spot, consider visible

        Vector2 dirNorm = dir.normalized;

        // small offset to avoid starting ray inside the shooter's own collider
        const float originOffset = 0.05f;
        Vector2 offsetOrigin = origin + dirNorm * originOffset;
        float rayDistance = Mathf.Max(0f, dist - originOffset);

        // If collision mask is zero, raycast will not hit anything — warn (helps debugging)
        if (_collisionMask == 0)
        {
            Debug.DrawLine(origin, targetPos, Color.yellow);
            Debug.LogWarning($"{name}: _collisionMask is 0. Assign a mask in inspector (e.g., the Collision layer).");
            return true;
        }

        // Raycast against the collision mask
        RaycastHit2D hit = Physics2D.Raycast(offsetOrigin, dirNorm, rayDistance, _collisionMask);

        // Debug draw: green if clear, red if blocked
        Debug.DrawLine(offsetOrigin, offsetOrigin + dirNorm * rayDistance, hit.collider == null ? Color.green : Color.red);
        if (hit.collider != null)
        {
            // Optional: print what blocked LOS (comment out if noisy)
            // Debug.Log($"{name}: LOS blocked by {hit.collider.name} on layer {LayerMask.LayerToName(hit.collider.gameObject.layer)}");
        }

        return hit.collider == null;
    }

    private bool IsPlayerInvisible()
    {
        // Prefer interface for flexibility
        if (_playerInvisibility != null)
        {
            if (_playerInvisibility.IsInvisible) return true;
        }
        else
        {
            // fallback: static flag if using ColdShotStealth
            if (typeof(ColdShotStealth) != null && ColdShotStealth.AnyInvisible)
            {
                // Optional: verify this _player actually has ColdShotStealth before blocking
                var cs = _player.GetComponent<ColdShotStealth>() ?? _player.GetComponentInChildren<ColdShotStealth>();
                if (cs != null && cs.IsInvisible) return true;
            }
        }
        return false;
    }

    private IEnumerator WindupThenFire()
    {
        _isWinding = true;
        float startTime = Time.time;
        while (_isWinding && Time.time - startTime < _windupTime)
        {
            if (!HasLineOfSightToPlayer())
            {
                _isWinding = false;
                yield break;
            }
            yield return null;
        }

        if (!_isWinding) yield break;
        _isWinding = false;

        if (!_isFiring)
        {
            _isFiring = true;
            yield return StartCoroutine(FiringCoroutine());
            _isFiring = false;
        }
    }

    private IEnumerator FiringCoroutine()
    {
        if (_shotsPerSecond <= 0f) yield break;

        while (_currentAmmo > 0)
        {
            if (!HasLineOfSightToPlayer()) yield break;

            FireShot(); // Changed from FireSingleShot to FireShot
            _currentAmmo--;

            if (_currentAmmo <= 0)
            {
                StartCoroutine(ReloadCoroutine());
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < _fireInterval)
            {
                if (!HasLineOfSightToPlayer()) yield break;
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
    }

    private void FireShot() // Renamed from FireSingleShot to FireShot
    {
        Vector3 spawnPos = _firePoint != null ? _firePoint.position : transform.position;
        if (_projectilePrefab == null)
        {
            Debug.LogWarning($"{name}: _projectilePrefab not assigned.");
            return;
        }

        // Fire multiple projectiles per shot
        for (int i = 0; i < _projectilesPerShot; i++)
        {
            GameObject proj = Instantiate(_projectilePrefab, spawnPos, Quaternion.identity);

            Vector2 dir2D;
            if (IsPlayerInvisible() && _freezeAimWhenInvisible)
            {
                dir2D = _lastVisibleDir.sqrMagnitude > 0.0001f ? _lastVisibleDir.normalized : Vector2.right;
            }
            else
            {
                dir2D = ((Vector2)_player.position - (Vector2)spawnPos).normalized;
                if (!IsPlayerInvisible())
                    _lastVisibleDir = dir2D; // update only when visible
            }

            // Apply inaccuracy if value is greater than 0
            if (_inaccuracy > 0f)
            {
                float randomAngle = Random.Range(-_inaccuracy * 0.5f, _inaccuracy * 0.5f);
                dir2D = Quaternion.Euler(0f, 0f, randomAngle) * dir2D;
            }

            float angle = Mathf.Atan2(dir2D.y, dir2D.x) * Mathf.Rad2Deg;
            proj.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            Rigidbody2D rb2d = proj.GetComponent<Rigidbody2D>();
            if (rb2d != null)
            {
                rb2d.linearVelocity = dir2D * _projectileSpeed;
                continue;
            }

            Rigidbody rb3d = proj.GetComponent<Rigidbody>();
            if (rb3d != null)
            {
                Vector3 dir3 = new Vector3(dir2D.x, dir2D.y, 0f);
                rb3d.linearVelocity = dir3.normalized * _projectileSpeed;
                continue;
            }

            proj.transform.position += (Vector3)(dir2D * _projectileSpeed * Time.deltaTime);
            Debug.LogWarning($"{name}: projectile has no Rigidbody2D or Rigidbody. Consider adding one.");
        }
    }

    private IEnumerator ReloadCoroutine()
    {
        if (_isReloading) yield break;
        _isReloading = true;
        float start = Time.time;
        while (Time.time - start < _reloadTime)
        {
            yield return null;
        }
        _currentAmmo = Mathf.Max(1, Mathf.FloorToInt(_magazineSize));
        _isReloading = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (_player == null)
        {
            var pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo) _player = pgo.transform;
        }

        if (_player == null) return;

        Vector3 origin = _firePoint != null ? _firePoint.position : transform.position;
        Vector3 target = _player.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, target);

        // Draw inaccuracy cone if value is greater than 0
        if (_inaccuracy > 0f && _firePoint != null)
        {
            Vector2 baseDir = ((Vector2)_player.position - (Vector2)origin).normalized;
            float halfInaccuracy = _inaccuracy * 0.5f;

            Vector2 leftBoundary = Quaternion.Euler(0f, 0f, halfInaccuracy) * baseDir;
            Vector2 rightBoundary = Quaternion.Euler(0f, 0f, -halfInaccuracy) * baseDir;

            Gizmos.color = Color.red;
            Gizmos.DrawRay(origin, leftBoundary * 3f);
            Gizmos.DrawRay(origin, rightBoundary * 3f);
            Gizmos.DrawLine(origin + (Vector3)leftBoundary * 3f, origin + (Vector3)rightBoundary * 3f);
        }
    }
}