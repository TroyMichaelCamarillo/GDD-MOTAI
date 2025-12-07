using System.Collections;
using UnityEngine;

public class KuraiAttacks : MonoBehaviour
{
    [Header("Circular Projectile Attack")]
    [SerializeField] private int circularProjectilesPerWave = 12;
    [SerializeField] private int circularWaves = 3;
    [SerializeField] private float circularWaveInterval = 0.4f;
    [SerializeField] private float circularProjectileSpeed = 8f;
    [SerializeField] private GameObject enemyProjectilePrefab;

    [Header("Dash Attack")]
    [SerializeField] private Sprite dashWarningSprite; // Sprite to show during warning phase
    [SerializeField] private float dashWarningDuration = 1.5f;
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDamage = 15f;
    [SerializeField] private float dashDamageRadius = 2f;
    [SerializeField] private float dashAttackDelay = 0.3f;
    [SerializeField] private float maxDashDistance = 10f; // Maximum dash distance

    [Header("Alternate Circular Attack")]
    [SerializeField] private int altCircularProjectilesPerWave = 8;
    [SerializeField] private int altCircularWaves = 5;
    [SerializeField] private float altCircularWaveInterval = 0.2f;
    [SerializeField] private float altCircularProjectileSpeed = 12f;
    [SerializeField] private GameObject altEnemyProjectilePrefab; // Different projectile prefab

    // References
    private BossScriptedAttackController attackController;
    private SpriteRenderer spriteRenderer;
    private Transform player;
    private HealthController playerHealth;
    private Sprite originalSprite; // Store original sprite
    private EnemyMovement movement;
    private Rigidbody2D rb;

    private void Awake()
    {
        attackController = GetComponent<BossScriptedAttackController>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        movement = GetComponent<EnemyMovement>();
        rb = GetComponent<Rigidbody2D>();
        
        if (spriteRenderer != null)
        {
            originalSprite = spriteRenderer.sprite; // Store original sprite
        }

        // Find player
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = player.GetComponent<HealthController>();
        }
    }

    private void Start()
    {
        // Register attack methods with the attack controller
        if (attackController != null)
        {
            attackController.AddAttackMethod("Circular Projectile Attack", CircularProjectileAttack, 1, 0f);
            attackController.AddAttackMethod("Dash Attack", DashAttack, 1, 0f);
            attackController.AddAttackMethod("Alternate Circular Attack", AlternateCircularAttack, 1, 0f);
        }
    }

    public void CircularProjectileAttack()
    {
        StartCoroutine(CircularProjectileAttackCoroutine(circularProjectilesPerWave, circularWaves, circularWaveInterval, circularProjectileSpeed, enemyProjectilePrefab));
    }

    public void AlternateCircularAttack()
    {
        StartCoroutine(CircularProjectileAttackCoroutine(altCircularProjectilesPerWave, altCircularWaves, altCircularWaveInterval, altCircularProjectileSpeed, altEnemyProjectilePrefab));
    }

    private IEnumerator CircularProjectileAttackCoroutine(int projectilesPerWave, int waves, float waveInterval, float projectileSpeed, GameObject projectilePrefab)
    {
        // Temporarily disable movement during attack
        bool wasWalking = movement.canWalk;
        movement.SetCanWalk(false);

        for (int wave = 0; wave < waves; wave++)
        {
            float angleStep = 360f / projectilesPerWave;
            
            for (int i = 0; i < projectilesPerWave; i++)
            {
                float angle = i * angleStep;
                Vector2 direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                
                // Spawn projectile
                if (projectilePrefab != null)
                {
                    GameObject projectile = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
                    
                    // Set projectile velocity
                    Rigidbody2D projectileRb = projectile.GetComponent<Rigidbody2D>();
                    if (projectileRb != null)
                    {
                        projectileRb.linearVelocity = direction * projectileSpeed;
                    }
                    
                    // Rotate projectile to face movement direction
                    float angleDeg = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    projectile.transform.rotation = Quaternion.Euler(0, 0, angleDeg);
                }
            }
            
            // Wait for next wave
            if (wave < waves - 1)
            {
                yield return new WaitForSeconds(waveInterval);
            }
        }

        // Re-enable movement
        movement.SetCanWalk(wasWalking);
    }

    public void DashAttack()
    {
        StartCoroutine(DashAttackCoroutine());
    }

    private IEnumerator DashAttackCoroutine()
    {
        if (player == null) yield break;

        // Store original state
        bool wasWalking = movement.canWalk;
        movement.SetCanWalk(false);
        Vector2 originalPosition = transform.position;
        Vector2 targetPosition = player.position;

        // Calculate direction to player
        Vector2 dashDirection = (targetPosition - (Vector2)transform.position).normalized;
        
        // Clamp the target position to max dash distance
        float distanceToPlayer = Vector2.Distance(transform.position, targetPosition);
        if (distanceToPlayer > maxDashDistance)
        {
            targetPosition = originalPosition + dashDirection * maxDashDistance;
        }

        // Change to warning sprite
        if (spriteRenderer != null && dashWarningSprite != null)
        {
            StartCoroutine(ChangeSpriteCoroutine(dashWarningSprite, dashWarningDuration));
        }

        // Wait for warning duration
        yield return new WaitForSeconds(dashWarningDuration);

        // Perform dash
        float dashStartTime = Time.time;
        float dashDistance = Vector2.Distance(transform.position, targetPosition);
        float dashDuration = dashDistance / dashSpeed;

        while (Time.time - dashStartTime < dashDuration)
        {
            if (player == null) break;
            
            // Move towards target position without overshooting
            Vector2 newPosition = Vector2.MoveTowards(transform.position, targetPosition, dashSpeed * Time.deltaTime);
            rb.MovePosition(newPosition);
            
            // Check if we've reached the target position
            if (Vector2.Distance(transform.position, targetPosition) < 0.1f)
            {
                break;
            }
            
            yield return null;
        }

        // Ensure we're exactly at the target position
        rb.MovePosition(targetPosition);

        // Apply damage after dash completes
        yield return new WaitForSeconds(dashAttackDelay);

        // Check for player in damage radius and apply damage
        if (player != null && playerHealth != null)
        {
            float distanceToPlayerAfterDash = Vector2.Distance(transform.position, player.position);
            if (distanceToPlayerAfterDash <= dashDamageRadius)
            {
                playerHealth.TakeDamage(dashDamage);
            }
        }

        // Return to original walking state
        movement.SetCanWalk(wasWalking);
    }

    private IEnumerator ChangeSpriteCoroutine(Sprite warningSprite, float duration)
    {
        if (spriteRenderer == null) yield break;

        // Store current sprite
        Sprite currentSprite = spriteRenderer.sprite;
        
        // Change to warning sprite
        spriteRenderer.sprite = warningSprite;
        
        // Wait for duration
        yield return new WaitForSeconds(duration);
        
        // Revert to original sprite
        spriteRenderer.sprite = originalSprite;
    }

    // Debug visualization
    private void OnDrawGizmosSelected()
    {
        // Draw dash damage radius
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashDamageRadius);
        
        // Draw max dash distance
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, maxDashDistance);
    }
}