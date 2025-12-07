using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EvergreenAltFire : MonoBehaviour
{
    [Header("Dash Settings")]
    [SerializeField] private float _dashDistance = 5f;
    [SerializeField] private float _dashTime = 0.2f;
    [SerializeField] private float _damage = 15f;
    
    [Header("Cooldown & Stacks")]
    [SerializeField] private float _cooldown = 3f;
    [SerializeField] private int _maxStacks = 2;
    
    [Header("Visual Effects")]
    [SerializeField] private Transform _katanaIdleTransform;
    [SerializeField] private float _katanaFadeDuration = 0.3f;
    [SerializeField] private GameObject _dashVFXPrefab;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _dashSound;
    [SerializeField] private AudioSource _audioSource;
    
    [Header("Collision Detection")]
    [SerializeField] private LayerMask _enemyLayerMask;
    [SerializeField] private LayerMask _projectileLayerMask;
    [SerializeField] private LayerMask _obstacleLayerMask;
    
    // Runtime variables
    private int _currentStacks;
    private float[] _cooldownTimers;
    private bool _isDashing = false;
    private Vector2 _dashDirection;
    private Vector2 _dashTarget;
    private SpriteRenderer _katanaSpriteRenderer;
    private Rigidbody2D _rb;
    private Collider2D _playerCollider;
    private List<GameObject> _hitEnemies = new List<GameObject>();
    
    // Properties
    public int CurrentStacks => _currentStacks;
    public float[] CooldownTimers => _cooldownTimers;
    public bool IsDashing => _isDashing;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _playerCollider = GetComponent<Collider2D>();
        
        // Initialize stacks and cooldowns
        _currentStacks = _maxStacks;
        _cooldownTimers = new float[_maxStacks];
        
        // Find KatanaIdle transform if not assigned
        if (_katanaIdleTransform == null)
        {
            _katanaIdleTransform = transform.Find("KatanaIdle");
            if (_katanaIdleTransform == null)
            {
                // Search in children
                _katanaIdleTransform = GetComponentInChildren<Transform>().Find("KatanaIdle");
            }
        }
        
        // Get katana sprite renderer
        if (_katanaIdleTransform != null)
        {
            _katanaSpriteRenderer = _katanaIdleTransform.GetComponentInChildren<SpriteRenderer>();
        }
        
        // Audio source setup
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = GetComponentInChildren<AudioSource>();
                if (_audioSource == null)
                {
                    _audioSource = gameObject.AddComponent<AudioSource>();
                    _audioSource.playOnAwake = false;
                    _audioSource.spatialBlend = 0;
                }
            }
        }
    }

    private void Update()
    {
        // Update cooldown timers
        for (int i = 0; i < _cooldownTimers.Length; i++)
        {
            if (_cooldownTimers[i] > 0)
            {
                _cooldownTimers[i] -= Time.deltaTime;
                if (_cooldownTimers[i] <= 0 && _currentStacks < _maxStacks)
                {
                    _currentStacks++;
                }
            }
        }
    }

    private void OnAltFire(InputValue inputValue)
    {
        if (inputValue.isPressed && !_isDashing && _currentStacks > 0)
        {
            StartDash();
        }
    }

    private void StartDash()
    {
        // Consume a stack
        _currentStacks--;
        
        // Find the first available cooldown slot and start cooldown
        for (int i = 0; i < _cooldownTimers.Length; i++)
        {
            if (_cooldownTimers[i] <= 0)
            {
                _cooldownTimers[i] = _cooldown;
                break;
            }
        }
        
        // Calculate dash direction towards mouse
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mousePosition.z = 0f;
        _dashDirection = (mousePosition - transform.position).normalized;
        
        // Calculate target position - fixed distance towards mouse, not all the way to mouse
        Vector2 startPosition = transform.position;
        _dashTarget = startPosition + _dashDirection * _dashDistance;
        
        // Check for obstacles and adjust target if needed
        RaycastHit2D hit = Physics2D.Raycast(startPosition, _dashDirection, _dashDistance, _obstacleLayerMask);
        if (hit.collider != null && hit.collider != _playerCollider)
        {
            _dashTarget = hit.point - (_dashDirection * 0.5f); // Stop slightly before the obstacle
        }
        
        // Start dash coroutine
        StartCoroutine(PerformDash());
        
        // Play sound
        if (_dashSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_dashSound);
        }
        
        // Hide katana during dash
        if (_katanaSpriteRenderer != null)
        {
            StartCoroutine(HideKatanaDuringDash());
        }
    }

    private IEnumerator PerformDash()
    {
        _isDashing = true;
        _hitEnemies.Clear();
        
        // Store original velocity and disable movement input
        Vector2 originalVelocity = _rb.linearVelocity;
        EvergreenShoot shoot = GetComponent<EvergreenShoot>();
        MovementBase movement = GetComponent<MovementBase>();
        
        // Disable shooting during dash
        if (shoot != null)
        {
            shoot.SetCanShoot(false);
        }
        
        // Optional: Disable movement during dash
        if (movement != null)
        {
            movement.SetCanMove(false);
        }
        
        // Create dash VFX if available
        GameObject vfxInstance = null;
        if (_dashVFXPrefab != null)
        {
            vfxInstance = Instantiate(_dashVFXPrefab, transform.position, Quaternion.identity);
            vfxInstance.transform.SetParent(transform);
            
            // Rotate VFX to face dash direction
            float angle = Mathf.Atan2(_dashDirection.y, _dashDirection.x) * Mathf.Rad2Deg;
            vfxInstance.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
        
        // Perform dash movement
        Vector2 startPosition = transform.position;
        float elapsedTime = 0f;
        
        while (elapsedTime < _dashTime)
        {
            if (_rb != null)
            {
                // Smooth interpolation using ease-out curve
                float t = elapsedTime / _dashTime;
                t = 1f - Mathf.Pow(1f - t, 3); // Cubic ease-out
                
                Vector2 newPosition = Vector2.Lerp(startPosition, _dashTarget, t);
                _rb.MovePosition(newPosition);
                
                // Check for collisions during dash
                CheckDashCollisions();
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // Ensure final position
        if (_rb != null)
        {
            _rb.MovePosition(_dashTarget);
        }
        
        // Clean up VFX
        if (vfxInstance != null)
        {
            Destroy(vfxInstance);
        }
        
        // Re-enable shooting and movement
        if (shoot != null)
        {
            shoot.SetCanShoot(true);
        }
        
        if (movement != null)
        {
            movement.SetCanMove(true);
        }
        
        _isDashing = false;
    }

    private void CheckDashCollisions()
    {
        // Check for enemy collisions
        Collider2D[] enemyHits = Physics2D.OverlapCircleAll(transform.position, 1f, _enemyLayerMask);
        
        foreach (Collider2D hit in enemyHits)
        {
            if (hit.gameObject != gameObject && !_hitEnemies.Contains(hit.gameObject))
            {
                HealthController health = hit.GetComponent<HealthController>();
                if (health != null)
                {
                    health.TakeDamage(_damage);
                    _hitEnemies.Add(hit.gameObject);
                    
                    // Notify ultimate charge system
                    UltimateCharge ultimateCharge = GetComponent<UltimateCharge>();
                    if (ultimateCharge == null)
                    {
                        ultimateCharge = GetComponentInParent<UltimateCharge>();
                    }
                    if (ultimateCharge != null)
                    {
                        ultimateCharge.AddChargeFromDamageDealt(_damage);
                    }
                }
            }
        }
        
        // Check for projectile collisions (destroy them)
        Collider2D[] projectileHits = Physics2D.OverlapCircleAll(transform.position, 1.5f, _projectileLayerMask);
        
        foreach (Collider2D hit in projectileHits)
        {
            if (hit.CompareTag("EnemyProjectile"))
            {
                // Optional: Add reflection logic here if you want projectiles to be reflected instead of destroyed
                Destroy(hit.gameObject);
            }
        }
    }

    private IEnumerator HideKatanaDuringDash()
    {
        if (_katanaSpriteRenderer == null) yield break;
        
        // Immediately make katana transparent
        Color transparent = _katanaSpriteRenderer.color;
        transparent.a = 0f;
        _katanaSpriteRenderer.color = transparent;
        
        // Wait for dash to complete plus a small buffer
        yield return new WaitForSeconds(_dashTime + 0.1f);
        
        // Fade katana back in
        float fadeTime = 0f;
        Color currentColor = _katanaSpriteRenderer.color;
        Color targetColor = currentColor;
        targetColor.a = 1f;
        
        while (fadeTime < _katanaFadeDuration)
        {
            if (_katanaSpriteRenderer != null)
            {
                _katanaSpriteRenderer.color = Color.Lerp(currentColor, targetColor, fadeTime / _katanaFadeDuration);
            }
            fadeTime += Time.deltaTime;
            yield return null;
        }
        
        if (_katanaSpriteRenderer != null)
        {
            _katanaSpriteRenderer.color = targetColor;
        }
    }
    
    // Public methods for UI and other systems
    public bool CanUseAltFire()
    {
        return !_isDashing && _currentStacks > 0;
    }
    
    public float GetCooldownPercentage(int stackIndex)
    {
        if (stackIndex < 0 || stackIndex >= _cooldownTimers.Length)
            return 0f;
            
        return Mathf.Clamp01(1f - (_cooldownTimers[stackIndex] / _cooldown));
    }
    
    public void ResetCooldowns()
    {
        _currentStacks = _maxStacks;
        for (int i = 0; i < _cooldownTimers.Length; i++)
        {
            _cooldownTimers[i] = 0f;
        }
    }
    
    // Debug visualization
    private void OnDrawGizmosSelected()
    {
        if (_isDashing)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, _dashTarget);
            Gizmos.DrawWireSphere(transform.position, 1.5f);
        }
    }
}