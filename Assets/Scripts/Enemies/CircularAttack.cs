using System.Collections;
using UnityEngine;

public class CircularAttack : MonoBehaviour
{
    [Header("Circular Attack Settings")]
    [SerializeField] private GameObject[] projectilePrefabs;
    [SerializeField] private float[] projectileSpeeds;
    [SerializeField] private int minProjectiles = 6;
    [SerializeField] private int maxProjectiles = 12;
    [SerializeField] private float minIntervalBetweenProjectiles = 0.1f;
    [SerializeField] private float maxIntervalBetweenProjectiles = 0.4f;
    [SerializeField] private float attackDuration = 3f;
    private EnemyMovement movement;

    private void Awake()
    {
        movement = GetComponent<EnemyMovement>();
    }

    // Public method for BossScriptedAttackController to call
    public void ExecuteCircularAttack()
    {
        StartCoroutine(CircularAttackCoroutine());
    }

    private IEnumerator CircularAttackCoroutine()
    {
        
        bool wasWalking = movement.canWalk;
        if (movement != null)
            movement.SetCanWalk(false);
        int totalProjectiles = Random.Range(minProjectiles, maxProjectiles + 1);
        
        for (int i = 0; i < totalProjectiles; i++)
        {
            float randomAngle = Random.Range(0f, 360f);
            Vector2 direction = new Vector2(Mathf.Cos(randomAngle * Mathf.Deg2Rad), Mathf.Sin(randomAngle * Mathf.Deg2Rad));
            
            GameObject projectilePrefab = GetRandomProjectilePrefab();
            float speed = GetRandomProjectileSpeed();

            if (projectilePrefab != null)
            {
                SpawnProjectile(projectilePrefab, direction, speed);
            }

            float randomInterval = Random.Range(minIntervalBetweenProjectiles, maxIntervalBetweenProjectiles);
            if (i < totalProjectiles - 1)
            {
                yield return new WaitForSeconds(randomInterval);
            }
        }

        yield return new WaitForSeconds(0.5f);
        
        if (movement != null)
            movement.SetCanWalk(wasWalking);
    }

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
        
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        projectile.transform.rotation = Quaternion.Euler(0, 0, angle);
    }
}