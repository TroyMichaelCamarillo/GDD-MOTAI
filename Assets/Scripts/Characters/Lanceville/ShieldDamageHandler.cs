// Add this script to the shield to handle projectile collisions
using UnityEngine;

public class ShieldDamageHandler : MonoBehaviour
{
    private HealthController shieldHealth;
    
    void Start()
    {
        shieldHealth = GetComponent<HealthController>();
    }
    
    void OnCollisionEnter2D(Collision2D collision)
    {
        HandleProjectileCollision(collision.gameObject);
    }
    
    void OnTriggerEnter2D(Collider2D other)
    {
        HandleProjectileCollision(other.gameObject);
    }
    
    void HandleProjectileCollision(GameObject projectile)
    {
        // Check if it's an enemy projectile
        if (projectile.CompareTag("EnemyProjectile"))
        {
            // Get damage amount from projectile (you'll need to implement this)
            int damage = projectile.GetComponent<ProjectileDamage>().damageAmount;
            
            // Apply damage to shield
            shieldHealth.TakeDamage(damage);
            
            // Destroy the projectile
            Destroy(projectile);
        }
    }
}