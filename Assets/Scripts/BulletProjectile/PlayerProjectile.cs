using UnityEngine;

public class PlayerProjectile : MonoBehaviour
{
    [SerializeField] private float damageAmount = 10f;
    [SerializeField] private LayerMask enemyLayer;
    
    // Allow external scripts (e.g., Alt-Fire) to override damage in a controlled way
    public float DamageAmount
    {
        get => damageAmount;
        set => damageAmount = value;
    }
    
    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Check if the collided object is in the Enemies layer
        if (((1 << collision.gameObject.layer) & enemyLayer) != 0)
        {
            // Try to get the HealthController component from the enemy or its parent
            HealthController enemyHealth = collision.GetComponent<HealthController>();
            if (enemyHealth == null)
            {
                enemyHealth = collision.GetComponentInParent<HealthController>();
            }

            if (enemyHealth != null)
            {
                // Deal damage to the enemy
                enemyHealth.TakeDamage(damageAmount);
            }
        }
    }

    private void Awake()
    {
        // If the enemyLayer wasn't configured in the prefab, try to default to a sensible mask.
        // Prefer a named layer "Enemies" if present; otherwise fall back to all layers so damage still applies.
        if (enemyLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Enemies");
            if (mask == 0)
            {
                // fallback to everything
                enemyLayer = ~0;
            }
            else
            {
                enemyLayer = mask;
            }
        }
    }
}