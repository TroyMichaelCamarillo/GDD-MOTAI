using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider2D), typeof(Rigidbody2D))]
public class GrenadeProjectile : MonoBehaviour
{
    [Header("Grenade Settings")]
    [SerializeField] private float explosionRadius = 1.2f;
    [SerializeField] private GameObject explosionVfx;
    [SerializeField] private LayerMask collisionLayers; // Layers the grenade should collide with
    [SerializeField] private LayerMask damageLayers; // Layers that should take damage from explosion
    [SerializeField] private float lifetime = 5f;
    
    [SerializeField] private float grenadeDamage = 10f; // Changed to float to match HealthController
    private bool hasExploded = false;
    private Collider2D grenadeCollider;
    
    private void Start()
    {
        grenadeCollider = GetComponent<Collider2D>();
        
        // Start lifetime countdown
        StartCoroutine(LifetimeCountdown());
    }
    
    // Method to ignore collision with specific collider (e.g., player who threw it)
    public void IgnoreCollisionWith(Collider2D otherCollider)
    {
        if (grenadeCollider != null && otherCollider != null)
        {
            Physics2D.IgnoreCollision(grenadeCollider, otherCollider);
        }
    }
    
    private void OnCollisionEnter2D(Collision2D collision)
    {
        // Only explode if we hit a layer we care about
        if (!hasExploded && (collisionLayers.value & (1 << collision.gameObject.layer)) != 0)
        {
            Explode(collision.contacts[0].point);
        }
    }
    
    private IEnumerator LifetimeCountdown()
    {
        // Grenade will explode after lifetime expires
        yield return new WaitForSeconds(lifetime);
        if (!hasExploded)
        {
            Explode(transform.position);
        }
    }

    private void Explode(Vector2 pos)
    {
        hasExploded = true;
        
        // Spawn explosion VFX
        if (explosionVfx != null)
        {
            Instantiate(explosionVfx, pos, Quaternion.identity);
        }

    // (AOE visual removed) If needed, handle visuals in a separate system/VFX prefab.

        // Apply damage to everything in radius on damage layers
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, explosionRadius, damageLayers);
        foreach (Collider2D col in hits)
        {
            // Try to get HealthController component
            HealthController healthController = col.GetComponent<HealthController>();
            if (healthController != null)
            {
                healthController.TakeDamage(grenadeDamage);
            }
        }

        // Destroy the grenade
        Destroy(gameObject);
    }

    // AOE indicator visuals removed from projectile

    // Method to set damage from outside (changed to float)
    public void SetGrenadeDamage(float newDamage)
    {
        grenadeDamage = newDamage;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}