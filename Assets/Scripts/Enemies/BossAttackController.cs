using System.Collections;
using UnityEngine;

[System.Serializable]
public class BossAttackPattern
{
    [Header("Projectile Settings")]
    public GameObject projectilePrefab;
    public int projectilesPerShot = 1;
    public float inaccuracy = 0f;
    public float projectileSpeed = 10f;
    
    [Header("Attack Pattern Settings")]
    public int shotsPerAttack = 1;
    public float intervalBetweenShots = 0.2f;
    public int totalShots = 3;
}

[RequireComponent(typeof(Collider2D))]
public class BossAttackController : MonoBehaviour
{
    [Header("Attack Patterns")]
    [SerializeField] private BossAttackPattern[] attackPatterns;
    
    [Header("Attack Cooldown")]
    [SerializeField] private float cooldownBetweenAttacks = 2f;
    
    [Header("Fire Point")]
    [SerializeField] private Transform _firePoint;
    
    [Header("Line of Sight")]
    [SerializeField] private LayerMask _collisionMask = 0;
    
    [Header("Stealth Handling")]
    [SerializeField] private bool _freezeAimWhenInvisible = true;

    // Runtime variables
    private bool _isAttacking = false;
    private bool _isOnCooldown = false;
    private Transform _player;
    private IInvisibility _playerInvisibility;
    private Vector2 _lastVisibleDir = Vector2.right;
    
    // Reference to BossEntrance to check if phase has started
    private BossEntrance bossEntrance;

    private void Awake()
    {
        // Get reference to BossEntrance
        bossEntrance = GetComponent<BossEntrance>();
        if (bossEntrance == null)
        {
            Debug.LogWarning("BossEntrance component not found on " + gameObject.name);
        }
        
        if (_firePoint == null)
        {
            _firePoint = transform;
            Debug.LogWarning($"{name}: _firePoint is not assigned. Using transform position instead.");
        }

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
                Debug.LogWarning($"{name}: _collisionMask is empty and no layer named \"Collision\" was found.");
            }
        }

        // Find player
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p)
        {
            _player = p.transform;
            _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
        }
    }

    private void Update()
    {
        // Wait for boss entrance to finish before allowing attacks
        if (bossEntrance != null && !bossEntrance.phaseStart)
        {
            return;
        }

        // Find player if not cached
        if (_player == null)
        {
            var pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null)
            {
                _player = pgo.transform;
                _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
            }
            else return;
        }

        // Don't attack if player is invisible
        if (IsPlayerInvisible()) return;

        // Don't attack if already attacking or on cooldown
        if (_isAttacking || _isOnCooldown) return;

        // Start a random attack pattern
        StartCoroutine(ExecuteRandomAttackPattern());
    }

    private IEnumerator ExecuteRandomAttackPattern()
    {
        if (attackPatterns == null || attackPatterns.Length == 0)
        {
            Debug.LogWarning("No attack patterns defined for boss!");
            yield break;
        }

        _isAttacking = true;

        // Select a random attack pattern
        int patternIndex = Random.Range(0, attackPatterns.Length);
        BossAttackPattern pattern = attackPatterns[patternIndex];
        
        Debug.Log($"Executing attack pattern {patternIndex}");

        // Execute the attack pattern
        for (int shot = 0; shot < pattern.totalShots; shot++)
        {
            // Fire the specified number of projectiles per shot
            for (int i = 0; i < pattern.shotsPerAttack; i++)
            {
                FireProjectile(pattern);
            }

            // Wait for the interval between shots
            if (shot < pattern.totalShots - 1) // Don't wait after the last shot
            {
                yield return new WaitForSeconds(pattern.intervalBetweenShots);
            }
        }

        _isAttacking = false;

        // Start cooldown
        StartCoroutine(AttackCooldown());
    }

    private IEnumerator AttackCooldown()
    {
        _isOnCooldown = true;
        yield return new WaitForSeconds(cooldownBetweenAttacks);
        _isOnCooldown = false;
    }

    private void FireProjectile(BossAttackPattern pattern)
    {
        if (pattern.projectilePrefab == null)
        {
            Debug.LogWarning("Projectile prefab is not assigned in attack pattern!");
            return;
        }

        Vector3 spawnPos = _firePoint != null ? _firePoint.position : transform.position;

        // Fire multiple projectiles per shot
        for (int i = 0; i < pattern.projectilesPerShot; i++)
        {
            GameObject proj = Instantiate(pattern.projectilePrefab, spawnPos, Quaternion.identity);

            Vector2 dir2D;
            if (IsPlayerInvisible() && _freezeAimWhenInvisible)
            {
                dir2D = _lastVisibleDir.sqrMagnitude > 0.0001f ? _lastVisibleDir.normalized : Vector2.right;
            }
            else
            {
                dir2D = ((Vector2)_player.position - (Vector2)spawnPos).normalized;
                if (!IsPlayerInvisible())
                    _lastVisibleDir = dir2D;
            }

            // Apply inaccuracy if value is greater than 0
            if (pattern.inaccuracy > 0f)
            {
                float randomAngle = Random.Range(-pattern.inaccuracy * 0.5f, pattern.inaccuracy * 0.5f);
                dir2D = Quaternion.Euler(0f, 0f, randomAngle) * dir2D;
            }

            float angle = Mathf.Atan2(dir2D.y, dir2D.x) * Mathf.Rad2Deg;
            proj.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            Rigidbody2D rb2d = proj.GetComponent<Rigidbody2D>();
            if (rb2d != null)
            {
                rb2d.linearVelocity = dir2D * pattern.projectileSpeed;
                continue;
            }

            Rigidbody rb3d = proj.GetComponent<Rigidbody>();
            if (rb3d != null)
            {
                Vector3 dir3 = new Vector3(dir2D.x, dir2D.y, 0f);
                rb3d.linearVelocity = dir3.normalized * pattern.projectileSpeed;
                continue;
            }

            proj.transform.position += (Vector3)(dir2D * pattern.projectileSpeed * Time.deltaTime);
            Debug.LogWarning($"{name}: projectile has no Rigidbody2D or Rigidbody.");
        }
    }

    private bool IsPlayerInvisible()
    {
        if (_playerInvisibility != null)
        {
            return _playerInvisibility.IsInvisible;
        }
        else
        {
            if (typeof(ColdShotStealth) != null && ColdShotStealth.AnyInvisible)
            {
                var cs = _player.GetComponent<ColdShotStealth>() ?? _player.GetComponentInChildren<ColdShotStealth>();
                if (cs != null && cs.IsInvisible) return true;
            }
        }
        return false;
    }

    private bool HasLineOfSightToPlayer()
    {
        if (_player == null) return false;
        if (IsPlayerInvisible()) return false;

        Vector2 origin = _firePoint != null ? (Vector2)_firePoint.position : (Vector2)transform.position;
        Vector2 targetPos = (Vector2)_player.position;
        Vector2 dir = targetPos - origin;
        float dist = dir.magnitude;

        if (dist <= Mathf.Epsilon) return true;

        Vector2 dirNorm = dir.normalized;

        const float originOffset = 0.05f;
        Vector2 offsetOrigin = origin + dirNorm * originOffset;
        float rayDistance = Mathf.Max(0f, dist - originOffset);

        if (_collisionMask == 0)
        {
            Debug.DrawLine(origin, targetPos, Color.yellow);
            Debug.LogWarning($"{name}: _collisionMask is 0. Assign a mask in inspector (e.g., the Collision layer).");
            return true;
        }

        RaycastHit2D hit = Physics2D.Raycast(offsetOrigin, dirNorm, rayDistance, _collisionMask);
        Debug.DrawLine(offsetOrigin, offsetOrigin + dirNorm * rayDistance, hit.collider == null ? Color.green : Color.red);

        return hit.collider == null;
    }

    // Public method to force a specific attack pattern
    public void ForceAttackPattern(int patternIndex)
    {
        if (!_isAttacking && !_isOnCooldown && patternIndex >= 0 && patternIndex < attackPatterns.Length && 
            (bossEntrance == null || bossEntrance.phaseStart))
        {
            StartCoroutine(ExecuteSpecificAttackPattern(patternIndex));
        }
    }

    private IEnumerator ExecuteSpecificAttackPattern(int patternIndex)
    {
        _isAttacking = true;
        BossAttackPattern pattern = attackPatterns[patternIndex];
        
        for (int shot = 0; shot < pattern.totalShots; shot++)
        {
            for (int i = 0; i < pattern.shotsPerAttack; i++)
            {
                FireProjectile(pattern);
            }

            if (shot < pattern.totalShots - 1)
            {
                yield return new WaitForSeconds(pattern.intervalBetweenShots);
            }
        }

        _isAttacking = false;
        StartCoroutine(AttackCooldown());
    }

    // Public methods to control attack state
    public void StopAllAttacks()
    {
        StopAllCoroutines();
        _isAttacking = false;
        _isOnCooldown = false;
    }

    public void SetAttackCooldown(float newCooldown)
    {
        cooldownBetweenAttacks = newCooldown;
    }
}