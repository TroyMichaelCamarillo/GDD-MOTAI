using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public class SanPabloAltFire : MonoBehaviour
{
    [Header("Alt-Fire (Hold to lock)")]
    [SerializeField, Min(0f)] private float _minHoldToLock = 0.5f;
    [SerializeField, Min(0f)] private float _maxHold = 2f; // max for scaling damage
    [SerializeField, Min(0)] private int _minDamage = 2;
    [SerializeField, Min(0)] private int _maxDamage = 9;
    [SerializeField, Min(0f)] private float _cooldownTime = 8f;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private GameObject _projectilePrefab; // projectile that will be spawned on release
    [SerializeField, Min(0f)] private float _projectileSpeed = 8f;
    [SerializeField] private LayerMask _targetMask; // layers considered for locking on
    [SerializeField, Min(0f)] private float _lockRange = 10f;
    [FormerlySerializedAs("_lockAngle")]
    [SerializeField, Range(0f, 180f)] private float _coneAngle = 25f; // (unused with semicircle targeting)
    [Header("Editor Helpers")]
    [SerializeField] private Sprite _firePointSprite;
    [Header("Lock Visual")]
    [SerializeField] private GameObject _lockSpritePrefab;
    [SerializeField] private Sprite _lockSprite;
    [SerializeField] private float _lockSpriteYOffset = 0.25f;
    [SerializeField]
    [Range(0.25f, 32f)]
    [Tooltip("Scale multiplier applied to the lock marker prefab or runtime sprite (try 1-4)")]
    private float _lockSpriteScale = 2.0f;
    [SerializeField] private bool _ignoreBlockingLayers = true;
    [SerializeField] private LayerMask _blockingLayersToIgnore;
    [SerializeField] [Range(0.1f, 1f)] private float _holdSpeedMultiplier = 0.6f;

    [Header("Semicircle Targeting (New)")]
    [Tooltip("When holding, targets inside the semicircle built on the diameter from fire point to cursor will be locked.")]
    [SerializeField] private bool _useSemicircleTargeting = true;
    [Tooltip("Flip which half of the circle is considered the semicircle.")]
    [SerializeField] private bool _invertSemicircleSide = false;
    [Header("Lock Range Tuning")]
    [Tooltip("Multiplier applied to lock-on range to expand the semicircle reach.")]
    [SerializeField, Min(1f)] private float _lockRangeMultiplier = 1.5f;

    [SerializeField] private LayerMask _losBlockingLayers; // layers that break an existing lock if they block LOS

    [Header("Audio")]
    [SerializeField] private AudioClip _altFireSound;
    [SerializeField, Range(0f, 1f)] private float _altFireVolume = 1f;
    private AudioSource _audioSource;

    [Header("Alt-Fire Player Sprite Override")]
    [SerializeField] private Sprite _altFireHoldSprite; // replaces sprite while charging
    [SerializeField] private bool _restoreSpriteAfterAlt = true;
    private SpriteRenderer _playerSpriteRenderer;
    private Sprite _originalPlayerSprite;

    private bool isOnCooldown = false; 
    private bool isHolding = false;
    private float holdTimer = 0f;
    private readonly List<Transform> _lockedTargets = new();
    private readonly Dictionary<Transform, GameObject> _lockMarkers = new();
    private MovementBase _movementBase;
    private float _originalSpeed = -1f;
    private bool _releaseStarted = false;
    // Note: Removed unused _lockObstructed flag.

    private void OnValidate()
    {
        // Keep serialized values sane in the Inspector
        if (_maxHold < _minHoldToLock) _maxHold = _minHoldToLock;
        if (_maxDamage < _minDamage) _maxDamage = _minDamage;
        _lockSpriteScale = Mathf.Clamp(_lockSpriteScale, 0.25f, 32f);
        _holdSpeedMultiplier = Mathf.Clamp(_holdSpeedMultiplier, 0.1f, 1f);
        _coneAngle = Mathf.Clamp(_coneAngle, 0f, 180f);
        _minHoldToLock = Mathf.Max(0f, _minHoldToLock);
        _cooldownTime = Mathf.Max(0f, _cooldownTime);
        _projectileSpeed = Mathf.Max(0f, _projectileSpeed);
        _lockRange = Mathf.Max(0f, _lockRange);
        _lockRangeMultiplier = Mathf.Max(1f, _lockRangeMultiplier);
    }

    private void Start()
    {
        // Ensure cooldown isn't accidentally serialized as true on the prefab
        isOnCooldown = false;
        holdTimer = 0f;
        if (_firePoint == null)
        {
            // create a child transform to act as the fire point so users can pick a visible marker
            GameObject fp = new GameObject("Fire Point");
            fp.transform.SetParent(transform, false);
            fp.transform.localPosition = Vector3.zero + Vector3.right * 0.5f; // default offset
            _firePoint = fp.transform;

            // add a visible sprite if provided
            if (_firePointSprite != null)
            {
                var sr = fp.AddComponent<SpriteRenderer>();
                sr.sprite = _firePointSprite;
                sr.sortingOrder = 100; // render on top so it's easy to see
                sr.color = new Color(1f, 1f, 1f, 0.9f);
            }
            else
            {
        
            }
        }
    

        // If LOS-blocking layers aren't set, default to walls (CollisionWall/PlayerCollisionWall)
        if ((int)_losBlockingLayers == 0)
        {
            int collWall = LayerMask.NameToLayer("CollisionWall");
            int playerColl = LayerMask.NameToLayer("PlayerCollisionWall");
            int mask = 0;
            if (collWall >= 0) mask |= (1 << collWall);
            if (playerColl >= 0) mask |= (1 << playerColl);
            if (mask != 0)
            {
                _losBlockingLayers = mask;
                
            }
        }

        // If the target mask wasn't set in the Inspector, try a reasonable default: the "Enemies" layer
        if ((int)_targetMask == 0)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemies");
            if (enemyLayer >= 0)
            {
                _targetMask = (1 << enemyLayer);
                
            }
            else
            {
                Debug.LogWarning("[SanPabloAltFire] _targetMask is empty and no 'Enemies' layer found. Assign _targetMask in the Inspector.");
            }
        }

        // If blocking mask wasn't set, try to assign CollisionWall and PlayerCollisionWall for convenience
        if ((int)_blockingLayersToIgnore == 0)
        {
            int collWall = LayerMask.NameToLayer("CollisionWall");
            int playerColl = LayerMask.NameToLayer("PlayerCollisionWall");
            int mask = 0;
            if (collWall >= 0) mask |= (1 << collWall);
            if (playerColl >= 0) mask |= (1 << playerColl);
            if (mask != 0)
            {
                _blockingLayersToIgnore = mask;
                
            }
        }

        // cache movement base to allow temporary slow while holding
        _movementBase = GetComponent<MovementBase>() ?? GetComponentInParent<MovementBase>();
        if (_movementBase != null)
        {
            _originalSpeed = _movementBase.GetSpeed();
        }

        // Clean up any lock marker that might have been accidentally placed under this character in the scene
        // (users sometimes drag the prefab into the Hierarchy while testing). We'll remove any child named like LockMarker or LockSprite.
        for (int i = transform.childCount - 1; i >= 0; --i)
        {
            var child = transform.GetChild(i);
            if (child == null) continue;
            string n = child.name.ToLower();
            if (n.Contains("lockmarker") || n.Contains("locksprite") || n.Contains("lock_sprite"))
            {
                DestroyImmediate(child.gameObject);
            }
        }
        // HUD removed; no runtime UI created here

        // Editor-only fallback: if no prefab or sprite assigned, try to load the Crosshair sprite from Assets/UI
#if UNITY_EDITOR
        if (_lockSpritePrefab == null && _lockSprite == null)
        {
            var s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Crosshair.png");
            if (s != null)
            {
                _lockSprite = s;
            }
            else
            {
                Debug.LogWarning("[SanPabloAltFire] Editor fallback failed: Assets/UI/Crosshair.png not found. Assign _lockSpritePrefab or _lock_sprite in the Inspector.");
            }
        }
#endif
        // Audio setup (similar to PlayerShoot) 
        _audioSource = GetComponent<AudioSource>() ?? GetComponentInChildren<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f; // 2D sound
        }

        // cache player sprite renderer for swapping
        _playerSpriteRenderer = GetComponent<SpriteRenderer>();
        if (_playerSpriteRenderer == null)
        {
            _playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        if (_playerSpriteRenderer != null)
        {
            _originalPlayerSprite = _playerSpriteRenderer.sprite;
        }
    }

    private void Update()
    {
        if (isHolding)
        {
            holdTimer += Time.deltaTime;
        

            // Continuously acquire targets while holding once minimum hold time has elapsed
            if (holdTimer >= _minHoldToLock)
            {
                if (_useSemicircleTargeting) AcquireSemicircleLocks(); else AcquireInitialConeLocks();
            }

            // Clamp at max hold; manual release only
            if (holdTimer >= _maxHold)
            {
                holdTimer = _maxHold; // clamp only
                if (!_releaseStarted)
                {
                
                }
}
        }

        // If we have a lock but target was destroyed or became null, clear visuals
        if (!isHolding && _lockMarkers.Count > 0)
        {
            ClearAllLockMarkers();
        }

    // lock line feature removed; visuals are handled by the lock sprite only

        // If not holding, ensure speed is restored
        if (!isHolding && _movementBase != null && _originalSpeed >= 0f)
        {
            _movementBase.SetSpeed(_originalSpeed);
        }
    // no HUD to hide

        // If currently locked, drop lock if LOS becomes blocked by configured wall layers
        if (_lockedTargets.Count > 0)
        {
            // Prune any targets that lose line of sight or get destroyed
            for (int i = _lockedTargets.Count - 1; i >= 0; --i)
            {
                var t = _lockedTargets[i];
                if (t == null || !HasLineOfSightToTarget(t))
                {
                    if (_lockMarkers.TryGetValue(t, out var marker) && marker != null)
                        Destroy(marker);
                    _lockMarkers.Remove(t);
                    _lockedTargets.RemoveAt(i);
                }
            }
        }
    }

    private void OnAltFire(InputValue inputValue)
    {
    
    if (inputValue.isPressed && !isOnCooldown)
        {
            // Start holding
            isHolding = true;
            holdTimer = 0f;
            _lockedTargets.Clear();
            ClearAllLockMarkers();
            // slow player while preparing lock
            if (_movementBase != null && _originalSpeed >= 0f)
            {
                _movementBase.SetSpeed(_originalSpeed * _holdSpeedMultiplier);
            }
            if (_altFireHoldSprite != null && _playerSpriteRenderer != null)
            {
                _playerSpriteRenderer.sprite = _altFireHoldSprite;
            }
        }
        else if (!inputValue.isPressed && isHolding)
        {
            // Release
            isHolding = false;
            if (!_releaseStarted)
            {
                _releaseStarted = true;
                StartCoroutine(ReleaseShot());
            }
            if (_restoreSpriteAfterAlt && _playerSpriteRenderer != null)
            {
                _playerSpriteRenderer.sprite = _originalPlayerSprite;
            }
        }
    }

    private IEnumerator ReleaseShot()
    {
        isOnCooldown = true;

    

        // Determine damage based on hold time
    float clampedHold = Mathf.Clamp(holdTimer, 0f, _maxHold);
    float t = Mathf.InverseLerp(0f, _maxHold, clampedHold);
    int damage = Mathf.RoundToInt(Mathf.Lerp(_minDamage, _maxDamage, t));

    Vector3 spawnPosBase = _firePoint != null ? _firePoint.position : transform.position;

    if (_projectilePrefab == null)
    {
        Debug.LogWarning("[SanPabloAltFire] _projectilePrefab is not assigned. Aborting alt-fire.");
        // clear cooldown so player can try again after fixing inspector
        isOnCooldown = false;
        yield break;
    }

    // If we have cone-locked targets, fire at each; otherwise single forward shot
    if (_lockedTargets.Count > 0)
    {
        foreach (var target in _lockedTargets)
        {
            if (target == null) continue;
            Vector3 spawnPos = spawnPosBase;
            Vector2 dir = (_firePoint != null ? (Vector2)_firePoint.right : (Vector2)transform.right).normalized;
            Vector2 toTarget = (Vector2)target.position - (Vector2)spawnPos;
            if (toTarget.sqrMagnitude > 0.0001f) dir = toTarget.normalized;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0f, 0f, ang);
            GameObject proj = Instantiate(_projectilePrefab, spawnPos, rot);
            if (_altFireSound != null && _audioSource != null)
            {
                _audioSource.PlayOneShot(_altFireSound, _altFireVolume);
            }
            var homing = proj.GetComponent<HomingProjectile>();
            if (homing != null)
            {
                homing.SetTarget(target);
                homing.SetDamage(damage);
            }
            else
            {
                var gp = proj.GetComponent<GenericProjectile>();
                if (gp != null) gp.SetDamage(damage);
                var rb = proj.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.linearVelocity = dir * _projectileSpeed;
                }
                proj.transform.right = dir;
            }
        }
    }
    else
    {
        // original single forward shot
        Vector2 dir = (_firePoint != null ? (Vector2)_firePoint.right : (Vector2)transform.right).normalized;
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Quaternion rot = Quaternion.Euler(0f, 0f, ang);
        GameObject proj = Instantiate(_projectilePrefab, spawnPosBase, rot);
        if (_altFireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_altFireSound, _altFireVolume);
        }
        var homing = proj.GetComponent<HomingProjectile>();
        if (homing != null)
        {
            homing.SetDamage(damage);
        }
        else
        {
            var gp = proj.GetComponent<GenericProjectile>();
            if (gp != null) gp.SetDamage(damage);
            var rb = proj.GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = dir * _projectileSpeed;
            proj.transform.right = dir;
        }
    }

        // Start cooldown
        yield return new WaitForSeconds(_cooldownTime);
        isOnCooldown = false;
        // cleanup lock sprite after shot
    ClearAllLockMarkers();
    // lock line feature removed; nothing to cleanup here

        // restore speed after shot
        if (_movementBase != null && _originalSpeed >= 0f)
        {
            _movementBase.SetSpeed(_originalSpeed);
        }
        if (_restoreSpriteAfterAlt && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _originalPlayerSprite;
        }
    // no HUD
    // release complete, allow subsequent releases
    _releaseStarted = false;
    }

    private void SpawnLockMarker(Transform targetRoot, Collider2D sampleCollider)
    {
        if (targetRoot == null || _lockMarkers.ContainsKey(targetRoot)) return;
        Vector3 worldPos;
        if (sampleCollider != null)
            worldPos = new Vector3(sampleCollider.bounds.center.x, sampleCollider.bounds.max.y + _lockSpriteYOffset, targetRoot.position.z);
        else
            worldPos = targetRoot.position + Vector3.up * _lockSpriteYOffset;

        GameObject marker = null;
        if (_lockSpritePrefab != null)
        {
            marker = Instantiate(_lockSpritePrefab, worldPos, Quaternion.identity);
            marker.name = "LockMarkerInstance";
        }
        else if (_lockSprite != null)
        {
            marker = new GameObject("LockMarkerSprite");
            marker.transform.position = worldPos;
            var sr = marker.AddComponent<SpriteRenderer>();
            sr.sprite = _lockSprite;
            sr.sortingOrder = 200;
        }
        else
        {
            return; // no visuals assigned
        }

        marker.transform.SetParent(targetRoot, true);
        marker.transform.localRotation = Quaternion.identity;
        marker.transform.localScale = Vector3.one * _lockSpriteScale;
        int irLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (irLayer >= 0) marker.layer = irLayer;
        var rootSr = marker.GetComponent<SpriteRenderer>();
        if (rootSr != null) rootSr.sortingOrder = Mathf.Max(rootSr.sortingOrder, 200);
        _lockMarkers[targetRoot] = marker;
    }

    private void ClearAllLockMarkers()
    {
        foreach (var kvp in _lockMarkers)
        {
            if (kvp.Value != null) Destroy(kvp.Value);
        }
        _lockMarkers.Clear();
    }

    private void AcquireInitialConeLocks() { AcquireSemicircleLocks(); }

    private Vector3 GetMouseWorld(float z)
    {
        var cam = Camera.main;
        if (cam == null) return Vector3.zero;
        var mp = Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : (Vector3)Input.mousePosition;
        var wp = cam.ScreenToWorldPoint(new Vector3(mp.x, mp.y, -cam.transform.position.z));
        wp.z = z;
        return wp;
    }

    private void AcquireSemicircleLocks()
    {
        Vector2 a = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
        Vector3 mouse = GetMouseWorld((_firePoint != null ? _firePoint.position.z : transform.position.z));
        Vector2 b = (Vector2)mouse;
        Vector2 ab = b - a;
        float len = ab.magnitude;
        if (len <= 0.001f) return;
        // Clamp by _lockRange if set
        float effectiveRange = _lockRange * _lockRangeMultiplier;
        if (_lockRange > 0f && len > effectiveRange)
        {
            b = a + ab.normalized * effectiveRange;
            ab = b - a; len = effectiveRange;
        }
        Vector2 center = (a + b) * 0.5f;
        float radius = len * 0.5f;
        // Perpendicular normal defines the half-plane for the semicircle
        Vector2 n = new Vector2(-ab.y, ab.x).normalized;
        if (_invertSemicircleSide) n = -n;

        Collider2D[] candidates = Physics2D.OverlapCircleAll(center, radius, _targetMask);
        HashSet<Transform> seenRoots = new HashSet<Transform>();
        foreach (var c in candidates)
        {
            if (c == null) continue;
            Transform enemyRoot = GetEnemyRoot(c.transform);
            if (enemyRoot == null) continue;
            if (enemyRoot == transform || enemyRoot == transform.root) continue; // skip self
            if (seenRoots.Contains(enemyRoot)) continue;
            if (_lockedTargets.Contains(enemyRoot)) continue; // already locked
            seenRoots.Add(enemyRoot);

            Vector2 p = (Vector2)c.bounds.center;
            // Inside circle check is implied by Overlap, but keep tolerance
            if (((p - center).sqrMagnitude) > (radius * radius + 0.0001f)) continue;
            // Half-plane: keep the side along +n
            float side = Vector2.Dot(p - center, n);
            if (side < 0f) continue;
            // LOS from fire point to target
            Vector2 dir = p - a; float dist = dir.magnitude; if (dist <= 0.001f) continue; dir /= dist;
            if (HasLineOfSightToTarget(enemyRoot, a, p))
            {
                _lockedTargets.Add(enemyRoot);
                SpawnLockMarker(enemyRoot, c);
            }
        }
    }

    // Utility to reset cooldown from the Inspector (right-click component -> Reset Alt Cooldown)
    [ContextMenu("Reset Alt Cooldown")]
    public void ResetAltCooldown()
    {
        isOnCooldown = false;
    
    }

    // Editor convenience: spawn a lock on the current best candidate (useful for testing in the Editor)
    [ContextMenu("Acquire Cone Locks (Editor Test)")]
    public void Context_AcquireConeLocks()
    {
        _lockedTargets.Clear();
        ClearAllLockMarkers();
        AcquireInitialConeLocks();
        Debug.Log($"[SanPabloAltFire] Acquired {_lockedTargets.Count} cone lock(s) in editor test.");
    }

    [ContextMenu("Clear All Locks")]
    public void Context_ClearAllLocks()
    {
        _lockedTargets.Clear();
        ClearAllLockMarkers();
        Debug.Log("[SanPabloAltFire] Cleared all cone locks.");
    }

    // Draw lock range in editor to help tuning and also ensure _lockRange is referenced
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = _firePoint != null ? _firePoint.position : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(origin, _lockRange);
    }

    private void OnDrawGizmos()
    {
        // Debug semicircle visualization removed per request
    }

    private bool HasLineOfSightToTarget(Transform targetRoot)
    {
        if (targetRoot == null) return false;
        Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
        Vector2 targetPoint = targetRoot.position;
        return HasLineOfSightToTarget(targetRoot, origin, targetPoint);
    }

    private bool HasLineOfSightToTarget(Transform targetRoot, Vector2 origin, Vector2 targetPoint)
    {
        if (targetRoot == null) return false;
        Vector2 toTarget = targetPoint - origin;
        float dist = toTarget.magnitude;
        if (dist <= 0.001f) return true;

        Vector2 dir = toTarget / dist;
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, dist + 0.01f, ~0);
        if (hit.collider == null) return true;
        if (hit.transform == targetRoot || hit.transform.IsChildOf(targetRoot)) return true;

        int hitLayer = hit.collider.gameObject.layer;
        bool blocks = ((1 << hitLayer) & _losBlockingLayers) != 0;
        if (_ignoreBlockingLayers && ((_blockingLayersToIgnore.value & (1 << hitLayer)) != 0))
            return true;
        return !blocks;
    }

    private Transform GetEnemyRoot(Transform t)
    {
        if (t == null) return null;
        var rb = t.GetComponentInParent<Rigidbody2D>();
        if (rb != null) return rb.transform;
        return t.root;
    }

    // End of class
}
