using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    [SerializeField] private float damageAmount = 10f;
    [SerializeField] private LayerMask playerLayer;
    [Tooltip("Layer mask for enemies (used when projectile has been reflected).")]
    [SerializeField] private LayerMask enemyLayerAfterReflect;
    
    [Header("Explosion Settings")]
    [SerializeField] private bool explosive = false;
    [SerializeField] private float explosionRadius = 2.5f;
    [SerializeField] private float explosionDamage = 7f;
    [SerializeField] private LayerMask damageableLayers;
    [SerializeField] private GameObject explosionEffect;
    [SerializeField] private bool hasDirectHitDamage = true;
    [SerializeField] private float directHitDamageMultiplier = 1.5f;

    [Header("Bounce Settings")]
    [Tooltip("Sound to play when bouncing")]
    [SerializeField] private AudioClip bounceSound;
    [Tooltip("Particle effect to play when bouncing")]
    [SerializeField] private GameObject bounceEffect;

    [Header("Lifetime")]
    [SerializeField] private float lifetime = 10f;
    
    [Header("On Reflect Visual/Physics")]
    [Tooltip("Layer name to switch this projectile to after it gets reflected, so it collides with enemies.")]
    [SerializeField] private string reflectedLayerName = "Projectiles";
    [Tooltip("Tint to apply to all SpriteRenderers on this projectile when reflected.")]
    [SerializeField] private Color reflectedTint = new Color(0.4f, 0.9f, 1f, 1f);
    [SerializeField] private bool tintChildren = true;
    [Tooltip("When reflected, destroy this projectile on contact with any of these layers (e.g., Walls).")]
    [SerializeField] private LayerMask destroyOnLayerAfterReflect;
    
    private bool _reflected = false;
    private bool _hasHit = false;
    private float _spawnTime;
    private float _ignoreCollisionTime = 0.1f;
    private AudioSource _audioSource;

    private void Start()
    {
        _spawnTime = Time.time;
        _audioSource = GetComponent<AudioSource>();
    }

    private void Update()
    {
        // Handle lifetime expiration
        if (lifetime > 0 && Time.time - _spawnTime >= lifetime)
        {
            if (explosive)
            {
                Explode();
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }

    public void SetReflected(bool reflected)
    {
        if (_reflected == reflected) return;
        _reflected = reflected;
        if (_reflected)
        {
            // Switch layer for physics matrix so we can hit enemies
            int layer = LayerMask.NameToLayer(reflectedLayerName);
            if (layer != -1)
            {
                gameObject.layer = layer;
            }
            // Tint sprite(s) to indicate reflection
            var srs = tintChildren ? GetComponentsInChildren<SpriteRenderer>(true) : GetComponents<SpriteRenderer>();
            foreach (var sr in srs)
            {
                if (sr == null) continue;
                var c = sr.color; 
                c = new Color(reflectedTint.r, reflectedTint.g, reflectedTint.b, c.a); 
                sr.color = c;
            }
        }
    }
    
    // Handle trigger collisions for damage (walls are handled in base Projectile class)
    private void OnTriggerEnter2D(Collider2D other) => HandleHit(other.gameObject);

    private void HandleHit(GameObject other)
    {
        // Prevent multiple hits
        if (_hasHit) return;
        
        // Ignore collisions for a brief moment after spawn to prevent immediate destruction
        if (Time.time - _spawnTime < _ignoreCollisionTime) return;

        // Skip wall collisions (they're handled by the base Projectile class for bouncing)
        Projectile baseProjectile = GetComponent<Projectile>();
        if (baseProjectile != null && baseProjectile.IsInWallLayer(other.layer))
        {
            return; // Let base class handle wall collisions
        }

        if (_reflected)
        {
            // If we hit an enemy, apply damage first, then check for explosion
            if (((1 << other.layer) & enemyLayerAfterReflect) != 0)
            {
                _hasHit = true;
                var hc = other.GetComponent<HealthController>();
                if (hc != null)
                {
                    float finalDamage = explosive && hasDirectHitDamage ? 
                        damageAmount * directHitDamageMultiplier : damageAmount;
                    hc.TakeDamage(finalDamage);
                }
                
                if (explosive)
                {
                    Explode();
                }
                else
                {
                    Destroy(gameObject);
                }
                return;
            }
        }
        else
        {
            // Not reflected yet: hit player if in mask
            if (((1 << other.layer) & playerLayer) != 0)
            {
                _hasHit = true;
                var hc = other.GetComponent<HealthController>();
                if (hc != null)
                {
                    float finalDamage = explosive && hasDirectHitDamage ? 
                        damageAmount * directHitDamageMultiplier : damageAmount;
                    hc.TakeDamage(finalDamage);
                }
                
                if (explosive)
                {
                    Explode();
                }
                else
                {
                    Destroy(gameObject);
                }
                return;
            }
        }
        
        // Check for other destruction layers (non-wall)
        Projectile projectile = GetComponent<Projectile>();
        if (projectile != null && projectile.IsInDestroyLayer(other.layer))
        {
            _hasHit = true;
            if (explosive)
            {
                Explode();
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }

    public void PlayBounceEffects()
    {
        // Play bounce sound
        if (bounceSound != null)
        {
            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(bounceSound);
            }
            else
            {
                AudioSource.PlayClipAtPoint(bounceSound, transform.position);
            }
        }
        
        // Spawn bounce particles
        if (bounceEffect != null)
        {
            Instantiate(bounceEffect, transform.position, Quaternion.identity);
        }
    }

    private void Explode()
    {
        // Create explosion effect if assigned
        if (explosionEffect != null)
        {
            Instantiate(explosionEffect, transform.position, Quaternion.identity);
        }

        // Find all damageable objects in explosion radius
        Collider2D[] hitColliders = Physics2D.OverlapCircleAll(transform.position, explosionRadius, damageableLayers);
        
        foreach (Collider2D hitCollider in hitColliders)
        {
            // Skip if it's the direct hit target (they already took damage) or the projectile itself
            if (hitCollider.gameObject == gameObject) continue;
            
            HealthController hc = hitCollider.GetComponent<HealthController>();
            if (hc != null)
            {
                hc.TakeDamage(explosionDamage);
            }
        }

        // Destroy the projectile after explosion
        Destroy(gameObject);
    }

    // Visualize explosion radius in editor
    private void OnDrawGizmosSelected()
    {
        if (explosive)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, explosionRadius);
        }
    }
}