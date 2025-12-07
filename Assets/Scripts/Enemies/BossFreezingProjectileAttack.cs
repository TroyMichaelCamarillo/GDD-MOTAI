using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossFreezingProjectileAttack : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private int numberOfProjectiles = 8;
    [SerializeField] private float minInitialSpeed = 5f;
    [SerializeField] private float maxInitialSpeed = 12f;
    
    [Header("Attack Timing")]
    [SerializeField] private float freezeDelay = 2f;
    [SerializeField] private float targetDelay = 1f;
    [SerializeField] private float hurlInterval = 0.3f;
    [SerializeField] private float targetSpeed = 15f;
    
    [Header("Spawn Settings")]
    [SerializeField] private float spawnRadius = 2f;
    
    private List<FrozenProjectile> activeProjectiles = new List<FrozenProjectile>();
    private Transform player;
    private bool isAttackActive = false;
    
    // Reference to the attack controller to notify when attack is complete
    private BossScriptedAttackController attackController;

    private void Awake()
    {
        attackController = GetComponent<BossScriptedAttackController>();
        
        // Find player
        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
        }
    }

    public void ExecuteFreezingProjectileAttack()
    {
        if (!isAttackActive)
        {
            StartCoroutine(FreezingProjectileAttackRoutine());
        }
    }

    private IEnumerator FreezingProjectileAttackRoutine()
    {
        isAttackActive = true;
        activeProjectiles.Clear();

        // Phase 1: Launch projectiles in random directions
        yield return StartCoroutine(LaunchRandomProjectiles());

        // Phase 2: Wait and then freeze projectiles
        yield return new WaitForSeconds(freezeDelay);
        yield return StartCoroutine(FreezeAllProjectiles());

        // Phase 3: Wait and then hurl projectiles at player
        yield return new WaitForSeconds(targetDelay);
        yield return StartCoroutine(HurlProjectilesAtPlayer());

        // Clean up and end attack
        CleanupFinishedProjectiles();
        isAttackActive = false;
    }

    private IEnumerator LaunchRandomProjectiles()
    {
        for (int i = 0; i < numberOfProjectiles; i++)
        {
            // Calculate random spawn position around boss
            Vector2 spawnPos = (Vector2)transform.position + Random.insideUnitCircle.normalized * spawnRadius;
            
            // Calculate random direction and speed
            Vector2 direction = Random.insideUnitCircle.normalized;
            float speed = Random.Range(minInitialSpeed, maxInitialSpeed);
            
            // Instantiate and setup projectile
            GameObject projectileObj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            SetupProjectile(projectileObj, direction, speed);
            
            // Small delay between spawns for visual effect
            yield return new WaitForSeconds(0.1f);
        }
    }

    private void SetupProjectile(GameObject projectileObj, Vector2 direction, float speed)
    {
        // Get or add Rigidbody2D
        Rigidbody2D rb = projectileObj.GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = projectileObj.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        // Set initial velocity
        rb.linearVelocity = direction * speed;

        // Add FrozenProjectile component to track state
        FrozenProjectile frozenProj = projectileObj.AddComponent<FrozenProjectile>();
        frozenProj.Initialize(rb, this);

        activeProjectiles.Add(frozenProj);
    }

    private IEnumerator FreezeAllProjectiles()
    {
        foreach (FrozenProjectile projectile in activeProjectiles)
        {
            if (projectile != null)
            {
                projectile.Freeze();
            }
        }
        yield return null;
    }

    private IEnumerator HurlProjectilesAtPlayer()
    {
        if (player == null) yield break;

        // Create a shuffled list of projectiles for random order
        List<FrozenProjectile> shuffledProjectiles = new List<FrozenProjectile>(activeProjectiles);
        ShuffleList(shuffledProjectiles);

        foreach (FrozenProjectile projectile in shuffledProjectiles)
        {
            if (projectile != null && projectile.gameObject != null)
            {
                // Calculate direction to player
                Vector2 directionToPlayer = (player.position - projectile.transform.position).normalized;
                
                // Unfreeze and hurl towards player
                projectile.HurlTowardsTarget(directionToPlayer, targetSpeed);
                
                // Wait for interval
                yield return new WaitForSeconds(hurlInterval);
            }
        }
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            T temp = list[i];
            int randomIndex = Random.Range(i, list.Count);
            list[i] = list[randomIndex];
            list[randomIndex] = temp;
        }
    }

    // Called by FrozenProjectile when it's destroyed or finished
    public void NotifyProjectileDestroyed(FrozenProjectile projectile)
    {
        if (activeProjectiles.Contains(projectile))
        {
            activeProjectiles.Remove(projectile);
        }
    }

    private void CleanupFinishedProjectiles()
    {
        // Remove any null references
        activeProjectiles.RemoveAll(projectile => projectile == null);
    }

    public void StopAttack()
    {
        StopAllCoroutines();
        isAttackActive = false;
        
        // Clean up any remaining projectiles
        foreach (FrozenProjectile projectile in activeProjectiles)
        {
            if (projectile != null)
            {
                Destroy(projectile.gameObject);
            }
        }
        activeProjectiles.Clear();
    }
}

// Helper component to track individual projectile state
public class FrozenProjectile : MonoBehaviour
{
    private Rigidbody2D rb;
    private BossFreezingProjectileAttack attackController;
    private bool isFrozen = false;
    private bool hasBeenHurled = false;

    public void Initialize(Rigidbody2D rigidbody, BossFreezingProjectileAttack controller)
    {
        rb = rigidbody;
        attackController = controller;
    }

    public void Freeze()
    {
        if (rb != null && !hasBeenHurled)
        {
            rb.linearVelocity = Vector2.zero;
            isFrozen = true;
            
            // Optional: Add visual effect for frozen state
            SpriteRenderer renderer = GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                renderer.color = new Color(0.5f, 0.8f, 1f, 0.7f); // Blue tint when frozen
            }
        }
    }

    public void HurlTowardsTarget(Vector2 direction, float speed)
    {
        if (rb != null)
        {
            isFrozen = false;
            hasBeenHurled = true;
            rb.linearVelocity = direction * speed;
            
            // Restore original color
            SpriteRenderer renderer = GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                renderer.color = Color.white;
            }
        }
    }
}