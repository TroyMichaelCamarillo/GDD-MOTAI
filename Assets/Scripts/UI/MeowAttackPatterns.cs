using System.Collections;
using UnityEngine;

public class MeowAttackPatterns : MonoBehaviour
{
    [Header("General Settings")]
    [SerializeField] private bool enableShaking = true; // Check to enable boss shaking during attacks
    
    [Header("Attack 1: Random Circular Projectile Burst")]
    [SerializeField] private GameObject[] projectilePrefabs;
    [SerializeField] private float[] projectileSpeeds;
    [SerializeField] private int minProjectiles = 6;
    [SerializeField] private int maxProjectiles = 12;
    [SerializeField] private float minIntervalBetweenProjectiles = 0.1f;
    [SerializeField] private float maxIntervalBetweenProjectiles = 0.4f;
    [SerializeField] private Sprite attack1Sprite;
    [SerializeField] private float attack1Duration = 3f;

    [Header("Attack 2: Beam Attack")]
    [SerializeField] private GameObject beamWarningPrefab;
    [SerializeField] private GameObject beamPrefab;
    [SerializeField] private float beamWarningDuration = 1.5f;
    [SerializeField] private float beamDuration = 3f;
    [SerializeField] private float beamRotationSpeed = 45f;
    [SerializeField] private float beamDamageInterval = 0.5f;
    [SerializeField] private int beamDamage = 10;
    [SerializeField] private Sprite attack2Sprite;
    [SerializeField] private float shakeIntensity = 0.2f;

    [Header("Attack 3: Side Volley Attack")]
    [SerializeField] private GameObject sideVolleyProjectilePrefab;
    [SerializeField] private float sideVolleyProjectileSpeed = 8f;
    [SerializeField] private float sideVolleyInterval = 0.2f;
    [SerializeField] private int sideVolleyReturns = 2;
    [SerializeField] private int projectilesPerVolley = 8;
    [SerializeField] private Sprite attack3Sprite;
    [SerializeField] private float attack3ShakeDuration = 1.5f;

    // References
    private BossScriptedAttackController attackController;
    private SpriteRenderer enemySpriteRenderer;
    private Transform player;
    private HealthController playerHealth;
    private Sprite originalSprite;
    private EnemyMovement movement;
    private Rigidbody2D rb;
    private Transform bossAttackControl;
    private BoxCollider2D leftCollider;
    private BoxCollider2D rightCollider;

    // Runtime variables
    private GameObject currentBeam;
    private GameObject currentBeamWarning;
    private Vector3 originalPosition;
    private Transform enemySpriteTransform;
    private Vector3 originalEnemySpriteScale;
    
    // Attack state management
    private bool isPerformingExclusiveAttack = false;
    private Coroutine currentAttackCoroutine;

    private void Awake()
    {
        attackController = GetComponent<BossScriptedAttackController>();
        movement = GetComponent<EnemyMovement>();
        rb = GetComponent<Rigidbody2D>();

        // Find the enemy sprite renderer (not the weapon)
        foreach (Transform child in transform)
        {
            // Skip the weapon - it's named "RFWeapon_0"
            if (child.name.Contains("Weapon") || child.name == "RFWeapon_0")
                continue;
                
            SpriteRenderer childRenderer = child.GetComponent<SpriteRenderer>();
            if (childRenderer != null)
            {
                enemySpriteRenderer = childRenderer;
                enemySpriteTransform = child;
                originalEnemySpriteScale = enemySpriteTransform.localScale;
                break;
            }
        }

        // Fallback
        if (enemySpriteRenderer == null)
        {
            SpriteRenderer[] allRenderers = GetComponentsInChildren<SpriteRenderer>();
            foreach (SpriteRenderer renderer in allRenderers)
            {
                if (renderer.transform.parent != null && 
                    (renderer.transform.parent.name.Contains("Weapon") || renderer.transform.parent.name == "RFWeapon_0"))
                    continue;
                    
                enemySpriteRenderer = renderer;
                enemySpriteTransform = renderer.transform;
                originalEnemySpriteScale = enemySpriteTransform.localScale;
                break;
            }
        }

        if (enemySpriteRenderer != null)
        {
            originalSprite = enemySpriteRenderer.sprite;
        }
        else
        {
            Debug.LogError("Could not find enemy sprite renderer!");
        }

        // Find player
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = player.GetComponent<HealthController>();
        }

        // Find BossAttack Control and its colliders
        bossAttackControl = GameObject.Find("BossAttack Control")?.transform;
        if (bossAttackControl != null)
        {
            Transform left = bossAttackControl.Find("Left");
            Transform right = bossAttackControl.Find("Right");
            
            if (left != null) leftCollider = left.GetComponent<BoxCollider2D>();
            if (right != null) rightCollider = right.GetComponent<BoxCollider2D>();
            
            if (leftCollider == null || rightCollider == null)
            {
                Debug.LogWarning("Left or Right colliders not found under BossAttack Control!");
            }
        }
        else
        {
            Debug.LogWarning("BossAttack Control not found in scene!");
        }

        originalPosition = transform.position;
    }

    private void Start()
    {
        // Register attack methods with the attack controller
        if (attackController != null)
        {
            attackController.AddAttackMethod("Random Circular Projectile Burst", RandomCircularProjectileBurst, 1, 0f);
            attackController.AddAttackMethod("Beam Attack", BeamAttack, 1, 0f);
            attackController.AddAttackMethod("Side Volley Attack", SideVolleyAttack, 1, 0f);
        }
    }

    // Attack coordination methods
    private bool CanStartAttack()
    {
        return !isPerformingExclusiveAttack;
    }

    private void StartExclusiveAttack()
    {
        isPerformingExclusiveAttack = true;
        attackController.StopAllAttacks(); // Stop any other attacks that might be queued
    }

    private void EndExclusiveAttack()
    {
        isPerformingExclusiveAttack = false;
    }

    // Attack 1: Random Circular Projectile Burst
    public void RandomCircularProjectileBurst()
    {
        if (!CanStartAttack()) return;
        
        if (currentAttackCoroutine != null)
            StopCoroutine(currentAttackCoroutine);
            
        currentAttackCoroutine = StartCoroutine(RandomCircularProjectileBurstCoroutine());
    }

    private IEnumerator RandomCircularProjectileBurstCoroutine()
    {
        StartExclusiveAttack();
        
        // Change sprite and disable movement
        bool wasWalking = movement.canWalk;
        movement.SetCanWalk(false);
        ChangeEnemySprite(attack1Sprite);

        // Random number of projectiles
        int totalProjectiles = Random.Range(minProjectiles, maxProjectiles + 1);
        
        for (int i = 0; i < totalProjectiles; i++)
        {
            // Random direction
            float randomAngle = Random.Range(0f, 360f);
            Vector2 direction = new Vector2(Mathf.Cos(randomAngle * Mathf.Deg2Rad), Mathf.Sin(randomAngle * Mathf.Deg2Rad));
            
            // Random projectile prefab and speed
            GameObject projectilePrefab = GetRandomProjectilePrefab();
            float speed = GetRandomProjectileSpeed();

            if (projectilePrefab != null)
            {
                SpawnProjectile(projectilePrefab, direction, speed);
            }

            // Random interval between projectiles
            float randomInterval = Random.Range(minIntervalBetweenProjectiles, maxIntervalBetweenProjectiles);
            if (i < totalProjectiles - 1)
            {
                yield return new WaitForSeconds(randomInterval);
            }
        }

        // Wait a bit before reverting sprite
        yield return new WaitForSeconds(0.5f);
        
        // Revert sprite and re-enable movement
        RevertEnemySprite();
        movement.SetCanWalk(wasWalking);
        
        EndExclusiveAttack();
    }

    // Attack 2: Beam Attack
    public void BeamAttack()
    {
        if (!CanStartAttack()) return;
        
        if (currentAttackCoroutine != null)
            StopCoroutine(currentAttackCoroutine);
            
        currentAttackCoroutine = StartCoroutine(BeamAttackCoroutine());
    }

    private IEnumerator BeamAttackCoroutine()
    {
        StartExclusiveAttack();
        
        if (player == null) 
        {
            EndExclusiveAttack();
            yield break;
        }

        // Change sprite, disable movement, and start shaking
        bool wasWalking = movement.canWalk;
        movement.SetCanWalk(false);
        ChangeEnemySprite(attack2Sprite);
        
        // Only start shaking if enabled
        Coroutine shakeCoroutine = null;
        if (enableShaking)
        {
            shakeCoroutine = StartCoroutine(ShakeCoroutine(beamWarningDuration + beamDuration));
        }

        // Calculate initial direction to player for beam
        Vector2 directionToPlayer = (player.position - transform.position).normalized;
        float initialAngle = Mathf.Atan2(directionToPlayer.y, directionToPlayer.x) * Mathf.Rad2Deg;

        // Show beam warning facing player
        if (beamWarningPrefab != null)
        {
            currentBeamWarning = Instantiate(beamWarningPrefab, transform.position, Quaternion.Euler(0, 0, initialAngle));
            
            // Make warning flash red
            StartCoroutine(FlashWarningCoroutine(currentBeamWarning, beamWarningDuration));
        }

        yield return new WaitForSeconds(beamWarningDuration);
        CleanupBeamWarning();
        // Spawn actual beam facing player
        if (beamPrefab != null)
        {
            currentBeam = Instantiate(beamPrefab, transform.position, Quaternion.Euler(0, 0, initialAngle));
            
            // Start beam behavior (following player and dealing damage)
            StartCoroutine(BeamBehaviorCoroutine(currentBeam));
        }

        yield return new WaitForSeconds(beamDuration);

        // Clean up
        CleanupBeamAttack();

        // Stop shaking if it was started
        if (shakeCoroutine != null)
            StopCoroutine(shakeCoroutine);
        transform.position = originalPosition;

        // Revert sprite and re-enable movement
        RevertEnemySprite();
        movement.SetCanWalk(wasWalking);
        
        EndExclusiveAttack();
    }

    private IEnumerator BeamBehaviorCoroutine(GameObject beam)
    {
        float beamStartTime = Time.time;
        float lastDamageTime = Time.time;

        while (beam != null && Time.time - beamStartTime < beamDuration)
        {
            if (player == null) break;

            // Rotate beam towards player
            Vector2 directionToPlayer = (player.position - beam.transform.position).normalized;
            float targetAngle = Mathf.Atan2(directionToPlayer.y, directionToPlayer.x) * Mathf.Rad2Deg;
            
            // Smooth rotation
            Quaternion targetRotation = Quaternion.Euler(0, 0, targetAngle);
            beam.transform.rotation = Quaternion.RotateTowards(
                beam.transform.rotation, 
                targetRotation, 
                beamRotationSpeed * Time.deltaTime
            );

            // Check for player in beam and deal damage at intervals
            if (Time.time - lastDamageTime >= beamDamageInterval)
            {
                if (IsPlayerInBeam(beam))
                {
                    playerHealth?.TakeDamage(beamDamage);
                    lastDamageTime = Time.time;
                }
            }

            yield return null;
        }
        
        // Ensure beam is destroyed when behavior ends
        if (beam != null)
        {
            Destroy(beam);
        }
    }

    private void CleanupBeamAttack()
    {
        if (currentBeam != null)
        {
            Destroy(currentBeam);
            currentBeam = null;
        }
    }
    private void CleanupBeamWarning()
    {
        if (currentBeamWarning != null)
        {
            Destroy(currentBeamWarning);
            currentBeamWarning = null;
        }
    }

    private bool IsPlayerInBeam(GameObject beam)
    {
        if (player == null) return false;

        // Use the beam's collider to check for player intersection
        Collider2D beamCollider = beam.GetComponent<Collider2D>();
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        
        if (beamCollider != null && playerCollider != null)
        {
            return beamCollider.bounds.Intersects(playerCollider.bounds);
        }

        // Fallback to distance check
        float distanceToPlayer = Vector2.Distance(beam.transform.position, player.position);
        return distanceToPlayer < 3f;
    }

    // Attack 3: Side Volley Attack (non-exclusive - can run alongside other attacks)
    public void SideVolleyAttack()
    {
        // Side attack can run concurrently, so we don't check CanStartAttack()
        StartCoroutine(SideVolleyAttackCoroutine());
    }

    private IEnumerator SideVolleyAttackCoroutine()
    {
        if (bossAttackControl == null || leftCollider == null || rightCollider == null) yield break;

        // Store original state
        bool wasWalking = movement.canWalk;
        
        // Only disable movement if not already in an exclusive attack
        if (!isPerformingExclusiveAttack)
        {
            movement.SetCanWalk(false);
        }
        
        // Change sprite and shake only if not in exclusive attack
        if (!isPerformingExclusiveAttack)
        {
            ChangeEnemySprite(attack3Sprite);
            
            // Only shake if enabled
            if (enableShaking)
            {
                StartCoroutine(ShakeCoroutine(attack3ShakeDuration));
            }
            
            yield return new WaitForSeconds(attack3ShakeDuration);
            RevertEnemySprite();
        }

        // Spawn projectiles from left to right and right to left
        yield return StartCoroutine(SpawnSideVolleyCoroutine(sideVolleyReturns));

        // Only re-enable movement if we disabled it
        if (!isPerformingExclusiveAttack)
        {
            movement.SetCanWalk(wasWalking);
        }
    }

    private IEnumerator SpawnSideVolleyCoroutine(int returns)
    {
        for (int returnCount = 0; returnCount < returns; returnCount++)
        {
            bool movingRight = returnCount % 2 == 0;

            for (int i = 0; i < projectilesPerVolley; i++)
            {
                // Get random spawn position within the appropriate collider
                Vector2 spawnPos = GetRandomPositionInCollider(movingRight ? leftCollider : rightCollider);
                
                if (sideVolleyProjectilePrefab != null)
                {
                    GameObject projectile = Instantiate(sideVolleyProjectilePrefab, spawnPos, Quaternion.identity);
                    
                    // Calculate direction to the opposite side
                    Vector2 targetPos = GetRandomPositionInCollider(movingRight ? rightCollider : leftCollider);
                    Vector2 direction = (targetPos - spawnPos).normalized;

                    // Set projectile velocity
                    Rigidbody2D projectileRb = projectile.GetComponent<Rigidbody2D>();
                    if (projectileRb != null)
                    {
                        projectileRb.linearVelocity = direction * sideVolleyProjectileSpeed;
                    }
                    
                    // Rotate projectile to face movement direction
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    projectile.transform.rotation = Quaternion.Euler(0, 0, angle);
                }

                // Wait for interval
                if (i < projectilesPerVolley - 1)
                {
                    yield return new WaitForSeconds(sideVolleyInterval);
                }
            }

            // Wait before next return
            if (returnCount < returns - 1)
            {
                yield return new WaitForSeconds(0.5f);
            }
        }
    }

    private Vector2 GetRandomPositionInCollider(BoxCollider2D collider)
    {
        if (collider == null) return Vector2.zero;

        Bounds bounds = collider.bounds;
        Vector2 randomPoint = new Vector2(
            Random.Range(bounds.min.x, bounds.max.x),
            Random.Range(bounds.min.y, bounds.max.y)
        );

        return randomPoint;
    }

    // Helper Methods
    private GameObject GetRandomProjectilePrefab()
    {
        if (projectilePrefabs == null || projectilePrefabs.Length == 0) return null;
        return projectilePrefabs[Random.Range(0, projectilePrefabs.Length)];
    }

    private float GetRandomProjectileSpeed()
    {
        if (projectileSpeeds == null || projectileSpeeds.Length == 0) return 8f;
        return projectileSpeeds[Random.Range(0, projectileSpeeds.Length)];
    }

    private void SpawnProjectile(GameObject prefab, Vector2 direction, float speed)
    {
        GameObject projectile = Instantiate(prefab, transform.position, Quaternion.identity);
        
        Rigidbody2D projectileRb = projectile.GetComponent<Rigidbody2D>();
        if (projectileRb != null)
        {
            projectileRb.linearVelocity = direction * speed;
        }
        
        // Rotate projectile to face movement direction
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        projectile.transform.rotation = Quaternion.Euler(0, 0, angle);
    }

    private void ChangeEnemySprite(Sprite newSprite)
    {
        if (enemySpriteRenderer != null && newSprite != null)
        {
            enemySpriteRenderer.sprite = newSprite;
            
            // Ensure the transform scale is maintained
            if (enemySpriteTransform != null)
            {
                enemySpriteTransform.localScale = originalEnemySpriteScale;
            }
        }
    }

    private void RevertEnemySprite()
    {
        if (enemySpriteRenderer != null && originalSprite != null)
        {
            enemySpriteRenderer.sprite = originalSprite;
            
            // Ensure the transform scale is maintained
            if (enemySpriteTransform != null)
            {
                enemySpriteTransform.localScale = originalEnemySpriteScale;
            }
        }
    }

    private IEnumerator ShakeCoroutine(float duration)
    {
        float shakeEndTime = Time.time + duration;
        Vector3 startPosition = transform.position;

        while (Time.time < shakeEndTime)
        {
            // Random shake offset
            Vector2 shakeOffset = Random.insideUnitCircle * shakeIntensity;
            transform.position = startPosition + (Vector3)shakeOffset;
            
            yield return null;
        }

        // Return to original position
        transform.position = startPosition;
    }

    private IEnumerator FlashWarningCoroutine(GameObject warning, float duration)
    {
        SpriteRenderer warningRenderer = warning.GetComponent<SpriteRenderer>();
        if (warningRenderer == null) yield break;

        float flashEndTime = Time.time + duration;
        float flashInterval = 0.1f;
        bool isRed = false;

        while (Time.time < flashEndTime)
        {
            warningRenderer.color = isRed ? Color.red : Color.white;
            isRed = !isRed;
            yield return new WaitForSeconds(flashInterval);
        }

        // Ensure it ends with red
        warningRenderer.color = Color.red;
    }

    // Clean up when destroyed
    private void OnDestroy()
    {
        CleanupBeamAttack();
    }

    // Debug visualization for collider bounds
    private void OnDrawGizmosSelected()
    {
        // Draw collider bounds for side volley attack
        if (leftCollider != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireCube(leftCollider.bounds.center, leftCollider.bounds.size);
        }
        
        if (rightCollider != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(rightCollider.bounds.center, rightCollider.bounds.size);
        }
    }
}