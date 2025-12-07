using System.Collections;
using UnityEngine;

public class OrbProjectile : MonoBehaviour
{
    [Header("Damage Settings")]
    [SerializeField] private float damageRadius = 3f;
    [SerializeField] private float damagePerTick = 5f;
    [SerializeField] private float damageTickInterval = 0.2f;
    [SerializeField] private LayerMask enemyLayerMask;
    
    [Header("Movement Settings")]
    [SerializeField] private float hoverSpeed = 10f;
    [SerializeField] private LayerMask bounceLayerMask;
    [SerializeField] private float lifetime = 3f;
    
    private Vector2 throwDirection;
    private Rigidbody2D rb;
    private Collider2D orbCollider;
    private bool isDamaging = false;
    private float currentSpeed;
    private Vector2 currentVelocity;
    
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        orbCollider = GetComponent<Collider2D>();
        
        // Configure Rigidbody2D for proper bouncing
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        
        currentSpeed = hoverSpeed;
        
        // Start lifetime countdown
        if (lifetime > 0)
        {
            Destroy(gameObject, lifetime);
        }
    }
    
    private void Start()
    {
        if (rb != null)
        {
            rb.linearVelocity = throwDirection * currentSpeed;
            currentVelocity = rb.linearVelocity;
        }
        
        // Start damage routine
        StartCoroutine(DamageRoutine());
    }
    
    private void FixedUpdate()
    {
        // Track current velocity for consistent movement
        if (rb != null && rb.linearVelocity.magnitude > 0.1f)
        {
            currentVelocity = rb.linearVelocity;
        }
    }
    
    private IEnumerator DamageRoutine()
    {
        isDamaging = true;
        
        while (isDamaging)
        {
            // Damage enemies in radius
            DamageEnemiesInRadius();
            
            // Wait for next damage tick
            yield return new WaitForSeconds(damageTickInterval);
        }
    }
    
    private void DamageEnemiesInRadius()
    {
        Collider2D[] enemiesInRange = Physics2D.OverlapCircleAll(transform.position, damageRadius, enemyLayerMask);
        
        foreach (Collider2D enemyCollider in enemiesInRange)
        {
            HealthController enemyHealth = enemyCollider.GetComponent<HealthController>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(damagePerTick);
            }
        }
    }
    
    private void OnCollisionEnter2D(Collision2D collision)
    {
        // Check if we should bounce off this object
        if (((1 << collision.gameObject.layer) & bounceLayerMask) != 0)
        {
            Bounce(collision.contacts[0].normal);
        }
    }
    
    private void Bounce(Vector2 surfaceNormal)
    {
        if (rb == null) return;
        
        // Get the current velocity direction
        Vector2 incomingDirection = currentVelocity.normalized;
        
        // Calculate the reflection (angle of incidence = angle of reflection)
        Vector2 reflection = Vector2.Reflect(incomingDirection, surfaceNormal.normalized);
        
        // Apply the new velocity with the same speed
        rb.linearVelocity = reflection * currentSpeed;
        currentVelocity = rb.linearVelocity;
        
        // Rotate orb to face new direction
        float angle = Mathf.Atan2(reflection.y, reflection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        Debug.Log($"Bounced! Incoming: {incomingDirection}, Surface Normal: {surfaceNormal}, Reflection: {reflection}");
    }
    
    public void SetDamageRadius(float radius)
    {
        damageRadius = radius;
    }
    
    public void SetDamagePerTick(float damage)
    {
        damagePerTick = damage;
    }
    
    public void SetDamageTickInterval(float interval)
    {
        damageTickInterval = interval;
    }
    
    public void SetHoverSpeed(float speed)
    {
        hoverSpeed = speed;
        currentSpeed = speed;
        
        // Update current velocity if we already have a direction
        if (rb != null && currentVelocity.magnitude > 0)
        {
            rb.linearVelocity = currentVelocity.normalized * currentSpeed;
        }
    }
    
    public void SetThrowDirection(Vector2 direction)
    {
        throwDirection = direction.normalized;
        currentVelocity = throwDirection * currentSpeed;
        
        // Rotate orb to face throw direction
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
    
    public void SetBounceLayerMask(LayerMask mask)
    {
        bounceLayerMask = mask;
    }
    
    public void SetLifetime(float life)
    {
        lifetime = life;
    }
    
    public void IgnoreCollisionWith(Collider2D collider)
    {
        if (orbCollider != null && collider != null)
        {
            Physics2D.IgnoreCollision(orbCollider, collider);
        }
    }
    
    private void OnDestroy()
    {
        isDamaging = false;
    }
    
    // Visualize damage radius in editor
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, damageRadius);
        
        // Draw current velocity direction
        if (Application.isPlaying && rb != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawRay(transform.position, currentVelocity.normalized * 2f);
        }
    }
}