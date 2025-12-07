using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class DolceDash : MonoBehaviour
{
    [Header("Dash Settings")]
    [SerializeField, Min(0f)] private float _dashDistance = 5f;
    [SerializeField, Min(0f)] private float _dashDamage = 10f;
    [SerializeField, Min(0f)] private float _cooldown = 5f;
    [SerializeField] private float _dashDuration = 0.2f;
    
    [Header("Collision Detection")]
    [SerializeField] private float _detectionRadius = 1f;
    [SerializeField] private LayerMask _enemyLayerMask;
    [SerializeField] private LayerMask _projectileLayerMask;
    [SerializeField] private LayerMask _wallLayerMask; // New: Layer mask for walls
    
    [Header("Wall Collision")]
    [SerializeField] private float _wallCheckDistance = 0.2f;
    [SerializeField] private float _playerRadius = 0.5f;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _dashSound;
    [SerializeField, Range(0f, 1f)] private float _dashVolume = 1f;
    
    [Header("Visual Effects")]
    [SerializeField] private GameObject _dashEffectPrefab;
    
    // Internal state
    private bool _isDashing = false;
    private bool _canDash = true;
    private Vector2 _dashDirection;
    
    // Component references
    private Rigidbody2D _rb;
    private MovementBase _movement;
    private HealthController _healthController;
    private AudioSource _audio;
    private Camera _cam;
    private Collider2D _playerCollider;
    
    // Input
    private Vector2 _movementInput;
    private Vector2 _lastMovementInput;

    // Track damaged enemies to prevent multiple hits
    private HashSet<HealthController> _damagedEnemies = new HashSet<HealthController>();
    private HashSet<Collider2D> _destroyedProjectiles = new HashSet<Collider2D>();

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _movement = GetComponent<MovementBase>();
        _healthController = GetComponent<HealthController>();
        _playerCollider = GetComponent<Collider2D>();
        _audio = GetComponent<AudioSource>();
        
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }
        
        _cam = Camera.main;
    }

    private void Update()
    {
        // Cache the last movement input for dash direction
        if (_movementInput.magnitude > 0.1f)
        {
            _lastMovementInput = _movementInput;
        }
    }

    private void OnMove(InputValue inputValue)
    {
        _movementInput = inputValue.Get<Vector2>();
    }

    public void OnSkill()
    {
        if (!_canDash || _isDashing) return;
        
        StartCoroutine(PerformDash());
    }

    private IEnumerator PerformDash()
    {
        _isDashing = true;
        _canDash = false;
        
        // Clear previous damage tracking
        _damagedEnemies.Clear();
        _destroyedProjectiles.Clear();
        
        // Determine dash direction
        DetermineDashDirection();
        
        // Check for walls and adjust dash distance
        float actualDashDistance = GetAdjustedDashDistance();
        
        // Play dash sound
        if (_dashSound != null)
        {
            _audio.PlayOneShot(_dashSound, _dashVolume);
        }
        
        // Create visual effect
        if (_dashEffectPrefab != null)
        {
            Instantiate(_dashEffectPrefab, transform.position, Quaternion.identity);
        }
        
        // Enable invincibility by disabling collider
        SetInvincibility(true);
        
        // Store original speed and set to 0 during dash
        float originalSpeed = _movement.GetSpeed();
        _movement.SetSpeed(0f);
        
        // Calculate target position
        Vector2 startPosition = _rb.position;
        Vector2 targetPosition = startPosition + (_dashDirection * actualDashDistance);
        
        // Perform initial damage detection at the start of dash
        DetectAndDamageAlongPath();
        
        // Perform dash movement
        float elapsedTime = 0f;
        
        while (elapsedTime < _dashDuration)
        {
            // Smooth dash movement using easing for better feel
            float t = elapsedTime / _dashDuration;
            // Use ease-out for smoother stop
            t = 1f - Mathf.Pow(1f - t, 3); // Cubic ease out
            _rb.MovePosition(Vector2.Lerp(startPosition, targetPosition, t));
            
            elapsedTime += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        
        // Perform final damage detection at the end of dash
        DetectAndDamageAlongPath();
        
        // Ensure final position
        _rb.MovePosition(targetPosition);
        
        // Restore movement speed
        _movement.SetSpeed(originalSpeed);
        
        // Disable invincibility
        SetInvincibility(false);
        
        _isDashing = false;
        
        // Start cooldown
        StartCoroutine(StartCooldown());
    }

    private float GetAdjustedDashDistance()
    {
        // Check for walls in the dash direction
        RaycastHit2D hit = Physics2D.CircleCast(
            _rb.position, 
            _playerRadius, 
            _dashDirection, 
            _dashDistance, 
            _wallLayerMask
        );
        
        if (hit.collider != null)
        {
            // We hit a wall, adjust the dash distance to stop before the wall
            float distanceToWall = hit.distance - _wallCheckDistance;
            
            // Ensure we don't dash backwards or have negative distance
            return Mathf.Max(0f, distanceToWall);
        }
        
        // No wall hit, use full dash distance
        return _dashDistance;
    }

    private void DetermineDashDirection()
    {
        // Priority 1: Use movement input if available
        if (_lastMovementInput.magnitude > 0.1f)
        {
            _dashDirection = _lastMovementInput.normalized;
            return;
        }
        
        // Priority 2: Use cursor position
        Vector2 mousePosition = GetMouseWorldPosition();
        _dashDirection = (mousePosition - _rb.position).normalized;
        
        // Default to right if no direction can be determined
        if (_dashDirection.magnitude < 0.1f)
        {
            _dashDirection = Vector2.right;
        }
    }

    private Vector2 GetMouseWorldPosition()
    {
        if (_cam == null) 
        {
            _cam = Camera.main;
            if (_cam == null) return _rb.position + Vector2.right;
        }
        
        Vector3 mouseScreenPos = Mouse.current?.position.ReadValue() ?? Vector2.zero;
        Vector3 mouseWorldPos = _cam.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, _cam.nearClipPlane));
        return new Vector2(mouseWorldPos.x, mouseWorldPos.y);
    }

    private void DetectAndDamageAlongPath()
    {
        // Detect enemies in radius
        Collider2D[] enemies = Physics2D.OverlapCircleAll(_rb.position, _detectionRadius, _enemyLayerMask);
        
        foreach (Collider2D enemyCollider in enemies)
        {
            HealthController enemyHealth = enemyCollider.GetComponent<HealthController>();
            if (enemyHealth != null && enemyHealth != _healthController && !_damagedEnemies.Contains(enemyHealth))
            {
                enemyHealth.TakeDamage(_dashDamage);
                _damagedEnemies.Add(enemyHealth); // Mark as damaged
                
                // Optional: Add knockback or other effects
                Rigidbody2D enemyRb = enemyCollider.GetComponent<Rigidbody2D>();
                if (enemyRb != null)
                {
                    Vector2 knockbackDir = (enemyRb.position - _rb.position).normalized;
                    enemyRb.AddForce(knockbackDir * 5f, ForceMode2D.Impulse);
                }
            }
        }
        
        // Detect and destroy projectiles
        Collider2D[] projectiles = Physics2D.OverlapCircleAll(_rb.position, _detectionRadius, _projectileLayerMask);
        
        foreach (Collider2D projectile in projectiles)
        {
            if (!_destroyedProjectiles.Contains(projectile))
            {
                // Optional: Play destruction effect
                Destroy(projectile.gameObject);
                _destroyedProjectiles.Add(projectile); // Mark as destroyed
            }
        }
    }

    private void SetInvincibility(bool invincible)
    {
        if (_playerCollider != null)
        {
            _playerCollider.enabled = !invincible;
        }
        
        // Visual feedback for invincibility
        SpriteRenderer spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            Color color = spriteRenderer.color;
            color.a = invincible ? 0.7f : 1f;
            spriteRenderer.color = color;
        }
    }

    private IEnumerator StartCooldown()
    {
        yield return new WaitForSeconds(_cooldown);
        _canDash = true;
    }

    // Visual debugging in editor
    private void OnDrawGizmosSelected()
    {
        if (_isDashing)
        {
            // Draw dash direction and distance
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)_dashDirection * _dashDistance);
            
            // Draw detection radius
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _detectionRadius);
            
            // Draw wall check
            Gizmos.color = Color.yellow;
            float adjustedDistance = GetAdjustedDashDistance();
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)_dashDirection * adjustedDistance);
            Gizmos.DrawWireSphere(transform.position + (Vector3)_dashDirection * adjustedDistance, _playerRadius);
        }
        else
        {
            // Show detection radius even when not dashing (for setup)
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, _detectionRadius);
            
            // Show player radius
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, _playerRadius);
        }
    }
    
    // Public methods for UI/other systems
    public bool IsDashing() => _isDashing;
    public bool CanDash() => _canDash;
    public float GetCooldownProgress() => _canDash ? 1f : 0f;

    // Safety check to ensure collider is re-enabled if script is disabled during dash
    private void OnDisable()
    {
        if (_isDashing)
        {
            SetInvincibility(false);
            _isDashing = false;
        }
    }
}