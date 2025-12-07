using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    [Header("Wall Collision")]
    [Tooltip("Layers that the projectile can bounce off of.")]
    [SerializeField] private LayerMask _wallLayers;
    
    [Header("Destruction")]
    [Tooltip("Layers that will destroy the projectile on contact (set this to your Wall layer).")]
    [SerializeField] private LayerMask _destroyOnLayers;

    [Tooltip("Optional lifetime (seconds). Projectile will be destroyed after this time even if it doesn't hit anything. Set <= 0 to disable.")]
    [SerializeField] private float _lifetime = 5f;

    [Header("Bounce Settings")]
    [Tooltip("Number of times the projectile can bounce off walls before being destroyed. Set to 0 for no bouncing.")]
    [SerializeField] private int _maxBounces = 0;
    
    [Tooltip("Minimum velocity magnitude required to continue bouncing. If velocity drops below this, projectile is destroyed.")]
    [SerializeField] private float _minBounceVelocity = 0.1f;
    
    [Tooltip("Velocity multiplier applied after each bounce (1.0 = no change, 0.9 = 10% reduction)")]
    [SerializeField] private float _bounceVelocityMultiplier = 1.0f;

    [Header("Collision Safety / Filtering")] 
    [Tooltip("Ignore collisions with the owner collider (assign via Init()).")] 
    [SerializeField] private Collider2D _ownerCollider;
    [Tooltip("Seconds after spawn to ignore destroy layers (avoids instant self-destroy if spawning overlapped).")]
    [SerializeField] private float _spawnGraceTime = 0.03f;
    [Tooltip("Enable verbose collision logging.")]
    [SerializeField] private bool _debug = false;

    private float _spawnTime;
    private int _currentBounces = 0;
    private Rigidbody2D _rb;
    private Vector2 _lastVelocity;
    private Vector2 _lastPosition;

    private void Start()
    {
        _spawnTime = Time.time;
        _rb = GetComponent<Rigidbody2D>();
        _lastPosition = transform.position;
        
        if (_lifetime > 0f)
            Destroy(gameObject, _lifetime);
    }

    private void Update()
    {
        // Store velocity for bounce calculations
        if (_rb != null)
        {
            _lastVelocity = _rb.linearVelocity;
        }
        else
        {
            // Calculate velocity based on position change if no Rigidbody
            Vector2 currentPosition = transform.position;
            _lastVelocity = (currentPosition - _lastPosition) / Time.deltaTime;
            _lastPosition = currentPosition;
        }
    }

    // For trigger colliders with bounce calculation:
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!ShouldProcessCollision(other)) return;
        
        // Check if it's a wall layer for bouncing
        if (IsInWallLayer(other.gameObject.layer))
        {
            if (_maxBounces > 0 && _currentBounces < _maxBounces)
            {
                // Handle bounce with trigger
                HandleTriggerBounce(other);
                _currentBounces++;
                
                if (_debug) Debug.Log($"[Projectile] Bounce {_currentBounces}/{_maxBounces} with {other.name}", this);
            }
            else
            {
                // No bounces left or bouncing disabled, destroy projectile
                if (_debug) Debug.Log($"[Projectile] Destroy via OnTrigger with {other.name} layer={LayerMask.LayerToName(other.gameObject.layer)}", this);
                Destroy(gameObject);
            }
        }
        // Check if it's in destroy layers (non-wall destruction)
        else if (IsInDestroyLayer(other.gameObject.layer))
        {
            if (_debug) Debug.Log($"[Projectile] Destroy via OnTrigger with {other.name} layer={LayerMask.LayerToName(other.gameObject.layer)}", this);
            Destroy(gameObject);
        }
    }

    private void HandleTriggerBounce(Collider2D wallCollider)
    {
        if (_rb == null) return;
        
        // Calculate bounce direction by estimating the wall normal
        Vector2 wallNormal = CalculateWallNormal(wallCollider);
        Vector2 reflectedVelocity = Vector2.Reflect(_lastVelocity, wallNormal);
        
        // Apply velocity multiplier
        reflectedVelocity *= _bounceVelocityMultiplier;
        
        // Set new velocity
        _rb.linearVelocity = reflectedVelocity;
        
        // Move projectile slightly away from the wall to prevent getting stuck
        Vector2 newPosition = (Vector2)transform.position + wallNormal * 0.1f;
        transform.position = newPosition;
        
        // Check if velocity is too low after bounce
        if (reflectedVelocity.magnitude < _minBounceVelocity)
        {
            if (_debug) Debug.Log($"[Projectile] Velocity too low after bounce ({reflectedVelocity.magnitude}), destroying", this);
            Destroy(gameObject);
            return;
        }
        
        // Rotate projectile to face new direction
        if (reflectedVelocity != Vector2.zero)
        {
            float angle = Mathf.Atan2(reflectedVelocity.y, reflectedVelocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }
        
        // Notify EnemyProjectile component about the bounce
        var enemyProjectile = GetComponent<EnemyProjectile>();
        if (enemyProjectile != null)
        {
            enemyProjectile.PlayBounceEffects();
        }
    }

    private Vector2 CalculateWallNormal(Collider2D wallCollider)
    {
        // Get the closest point on the wall collider to our projectile
        Vector2 closestPoint = wallCollider.ClosestPoint(transform.position);
        
        // Calculate normal from the wall to the projectile
        Vector2 normal = ((Vector2)transform.position - closestPoint).normalized;
        
        // If the normal is too small (direct hit on center), use velocity direction to determine normal
        if (normal.magnitude < 0.1f)
        {
            // Use perpendicular to velocity as normal approximation
            normal = new Vector2(-_lastVelocity.y, _lastVelocity.x).normalized;
        }
        
        return normal;
    }

    // CHANGED: Made public so EnemyProjectile can access it
    public bool IsInDestroyLayer(int layer)
    {
        return (_destroyOnLayers.value & (1 << layer)) != 0;
    }
    
    // NEW: Check if layer is in wall layers for bouncing
    public bool IsInWallLayer(int layer)
    {
        return (_wallLayers.value & (1 << layer)) != 0;
    }

    private bool ShouldProcessCollision(Collider2D other)
    {
        // Grace period
        if (Time.time - _spawnTime < _spawnGraceTime) return false;
        if (other == null) return false;
        if (_ownerCollider != null && (other == _ownerCollider || other.transform.IsChildOf(_ownerCollider.transform)))
            return false;
        return true;
    }

    // Call this right after Instantiate
    public void Init(Collider2D owner)
    {
        _ownerCollider = owner;
    }

    // Public method to check bounce status
    public int GetRemainingBounces()
    {
        return Mathf.Max(0, _maxBounces - _currentBounces);
    }
}