using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sumaka Leap Attack:
/// - Leap into the air and deal 6 damage to enemies within a small radius
/// - Uses SpriteArcAnimator for visual arc animation
/// - Player becomes airborne unit during leap (3 second cooldown)
/// - Opposite of FC ability - deals damage while airborne instead of on ground explosion
/// </summary>
public class SumakaLeapAttack : MonoBehaviour
{
    [Header("Leap Settings")]
    [SerializeField] private float _cooldownTime = 3f;
    [SerializeField] private float _leapDuration = 0.8f;
    [SerializeField] private float _leapHeight = 2f;
    [SerializeField] private float _damage = 6f;
    
    [Header("Attack Detection")]
    [SerializeField] private float _attackRange = 1.5f;
    [SerializeField] private LayerMask _enemyLayers = 1 << 7; // Enemy layer
    
    [Header("AOE Indicator")]
    [SerializeField] private GameObject _aoeIndicatorPrefab; // AOE indicator prefab to spawn at landing
    [SerializeField] private float _indicatorDuration = 0.5f;
    [SerializeField] private Color _indicatorColor = new Color(1f, 0.3f, 0.8f, 0.9f); // Pinkish color
    [SerializeField] private int _indicatorSortingOrder = 5;
    
    [Header("Movement & Physics")]
    [SerializeField] private float _upwardForce = 8f;
    [SerializeField] private bool _disableMovementDuringLeap = true;
    [SerializeField] private string _airborneLayerName = "UtilsOfPlayer"; // Layer for airborne immunity
    
    [Header("Cursor Targeting")]
    [SerializeField] private bool _aimTowardsCursor = true;
    [SerializeField] private float _maxCursorDistance = 4f;
    [SerializeField] private bool _clampTargetToMaxDistance = true;
    
    [Header("Ballistic Jump")]
    [SerializeField] private bool _useTimeOfFlight = true;
    [SerializeField] private float _flightTime = 0.6f;
    [SerializeField] private float _maxFlightTime = 1f;
    [SerializeField] private bool _autoAdjustTimeForSpeedLimit = true;
    [SerializeField] private float _maxLaunchSpeed = 15f;
    [SerializeField] private bool _zeroVelocityBeforeLaunch = true;
    [SerializeField] private bool _ballisticUseDirectVelocity = true;
    [SerializeField] private float _bumpUpOffset = 0.08f;
    
    [Header("Visual Effects")]
    [SerializeField] private SpriteRenderer _characterRenderer;
    [SerializeField] private Color _leapColor = Color.cyan;
    [SerializeField] private ParticleSystem _leapEffect;
    [SerializeField] private ParticleSystem _landEffect;
    
    [Header("Audio")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("One-shot sound for jump start; if set, used instead of _leapSounds array")]
    [SerializeField] private AudioClip _jumpClip;
    [Tooltip("One-shot sound for landing; if set, used instead of _landSounds array")]
    [SerializeField] private AudioClip _landClip;
    
    // Components
    private Rigidbody2D _rigidbody;
    private HealthController _healthController;
    private MovementBase _movementBase;
    private SpriteArcAnimator _spriteArcAnimator;
    private Camera _camera;
    
    // State tracking
    private bool _isLeaping = false;
    private bool _isOnCooldown = false;
    private int _originalLayer;
    private Color _originalColor;
    private RigidbodyConstraints2D _originalConstraints;
    private RigidbodyType2D _originalBodyType;
    private bool _movementWasEnabled = false;
    
    private void Start()
    {
        SetupComponents();
        StoreOriginalValues();
    }
    
    private void SetupComponents()
    {
        _rigidbody = GetComponent<Rigidbody2D>();
        _healthController = GetComponent<HealthController>();
        _movementBase = GetComponent<MovementBase>();
        _spriteArcAnimator = GetComponent<SpriteArcAnimator>();
        _camera = Camera.main;
        
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f; // 2D by default
            }
        }
            
        if (_characterRenderer == null)
            _characterRenderer = GetComponent<SpriteRenderer>();
            
        // Add SpriteArcAnimator if missing
        if (_spriteArcAnimator == null)
            _spriteArcAnimator = gameObject.AddComponent<SpriteArcAnimator>();
    }
    
    private void StoreOriginalValues()
    {
        if (_characterRenderer != null)
            _originalColor = _characterRenderer.color;
            
        _originalLayer = gameObject.layer;
        
        if (_rigidbody != null)
        {
            _originalConstraints = _rigidbody.constraints;
            _originalBodyType = _rigidbody.bodyType;
        }
    }
    
    // Input System event handlers (Leap bound to Skill only)
    public void OnSkill(InputValue value)
    {
        if (value.isPressed && !_isOnCooldown && !_isLeaping)
        {
            StartCoroutine(PerformLeap());
        }
    }
    
    public void OnSkill()
    {
        if (!_isOnCooldown && !_isLeaping)
        {
            StartCoroutine(PerformLeap());
        }
    }
    
    private IEnumerator PerformLeap()
    {
        _isLeaping = true;
        _isOnCooldown = true;
        
        // Get cursor target position
        Vector3 center = transform.position;
        Vector3 targetPosition = center;
        float actualFlightTime = _flightTime;
        
        // Determine cursor target
        if (_aimTowardsCursor && _camera != null && UnityEngine.InputSystem.Mouse.current != null)
        {
            Vector3 mouseWorld = _camera.ScreenToWorldPoint(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            mouseWorld.z = center.z;
            Vector2 toCursor = (mouseWorld - center);
            float cursorDist = toCursor.magnitude;
            
            if (_clampTargetToMaxDistance && _maxCursorDistance > 0f && cursorDist > _maxCursorDistance)
            {
                targetPosition = center + (Vector3)(toCursor.normalized * _maxCursorDistance);
            }
            else
            {
                targetPosition = mouseWorld;
            }
        }
        
        // Prepare physics for leap
        PrepareForLeap();
        
        // Visual and audio effects
        StartLeapEffects();
        
        // Calculate ballistic trajectory toward target
        if (_rigidbody != null && _useTimeOfFlight)
        {
            float g = Physics2D.gravity.y * _rigidbody.gravityScale; // negative in Unity default
            float T = Mathf.Max(0.05f, _flightTime);
            Vector2 delta = (Vector2)(targetPosition - center);
            
            // Optionally adjust T to respect max speed
            if (_autoAdjustTimeForSpeedLimit && _maxLaunchSpeed > 0.1f)
            {
                for (int i = 0; i < 5; i++)
                {
                    float vxTry = delta.x / T;
                    float vyTry = (delta.y - 0.5f * g * T * T) / T;
                    float speedTry = Mathf.Sqrt(vxTry * vxTry + vyTry * vyTry);
                    if (speedTry <= _maxLaunchSpeed || T >= _maxFlightTime - 0.0001f)
                        break;
                    T = Mathf.Min(_maxFlightTime, T * 1.25f);
                }
            }
            
            actualFlightTime = T;
            
            float vx = delta.x / T;
            float vy = (delta.y - 0.5f * g * T * T) / T;
            Vector2 launchVelocity = new Vector2(vx, vy);
            
            // Nudge upward slightly to avoid immediate ground re-collision
            if (_bumpUpOffset > 0f)
            {
                transform.position += Vector3.up * _bumpUpOffset;
            }
            
            if (_zeroVelocityBeforeLaunch)
                _rigidbody.linearVelocity = Vector2.zero;
            
            if (_ballisticUseDirectVelocity)
            {
                _rigidbody.linearVelocity = launchVelocity;
            }
            else
            {
                _rigidbody.AddForce(launchVelocity * _rigidbody.mass, ForceMode2D.Impulse);
            }
        }
        else
        {
            // Fallback: simple upward jump
            if (_bumpUpOffset > 0f)
            {
                transform.position += Vector3.up * _bumpUpOffset;
            }
            _rigidbody.AddForce(Vector2.up * _upwardForce, ForceMode2D.Impulse);
            actualFlightTime = _leapDuration;
        }
        
        // Start sprite arc animation
        if (_spriteArcAnimator != null)
        {
            // No horizontal offset, just vertical arc
            _spriteArcAnimator.PlayArc(
                Vector2.zero, 
                actualFlightTime, 
                SpriteArcAnimator.ArcMode.Projectile, 
                _leapHeight, 
                null, 
                null, 
                true, 
                0.2f
            );
        }
        
        // Switch to airborne layer for immunity
        int airborneLayer = LayerMask.NameToLayer(_airborneLayerName);
        if (airborneLayer >= 0)
        {
            gameObject.layer = airborneLayer;
        }
        
        // Wait for flight duration
        yield return new WaitForSeconds(actualFlightTime);
        
        // Spawn AOE indicator at landing position
        SpawnAOEIndicator();
        
        // Deal damage at landing
        DealDamageToEnemies();
        
        // Landing effects
        StartLandEffects();
        
        // Restore original states
        RestoreFromLeap();
        
        _isLeaping = false;
        
        // Start cooldown
        StartCoroutine(Cooldown());
        
        // Re-enable other abilities
        SetAbilityConflicts(false);
    }
    
    private void PrepareForLeap()
    {
        // Temporarily relax physics constraints
        if (_rigidbody != null)
        {
            if ((_originalConstraints & RigidbodyConstraints2D.FreezePositionY) != 0)
            {
                _rigidbody.constraints = _originalConstraints & ~RigidbodyConstraints2D.FreezePositionY;
            }
            
            if (_originalBodyType != RigidbodyType2D.Dynamic)
            {
                _rigidbody.bodyType = RigidbodyType2D.Dynamic;
            }
        }
        
        // Disable movement during leap
        if (_disableMovementDuringLeap && _movementBase != null && _movementBase.enabled)
        {
            _movementWasEnabled = true;
            _movementBase.enabled = false;
        }
        
        // Prevent other abilities
        SetAbilityConflicts(true);
    }
    
    private void RestoreFromLeap()
    {
        // Restore layer
        gameObject.layer = _originalLayer;
        
        // Restore physics
        if (_rigidbody != null)
        {
            _rigidbody.constraints = _originalConstraints;
            _rigidbody.bodyType = _originalBodyType;
        }
        
        // Restore movement
        if (_disableMovementDuringLeap && _movementBase != null && _movementWasEnabled)
        {
            _movementBase.enabled = true;
            _movementWasEnabled = false;
        }
        
        // Restore color
        if (_characterRenderer != null)
        {
            _characterRenderer.color = _originalColor;
        }
    }
    
    private void DealDamageToEnemies()
    {
        // Find enemies in attack range centered on player
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(transform.position, _attackRange, _enemyLayers);
        
        foreach (Collider2D enemy in hitEnemies)
        {
            // Deal damage
            HealthController enemyHealth = enemy.GetComponent<HealthController>();
            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(_damage);
                
                // Build ultimate charge if available
                if (_healthController != null)
                {
                    // TODO: Add ultimate charge building when available
                    // _healthController.ultimateCharge.AddCharge(_damage);
                }
            }
        }
    }
    
    private void StartLeapEffects()
    {
        // Play leap sound
        PlayLeapSound();
        
        // Change character color
        if (_characterRenderer != null)
        {
            _characterRenderer.color = Color.Lerp(_originalColor, _leapColor, 0.7f);
        }
        
        // Start leap particle effect
        if (_leapEffect != null)
        {
            _leapEffect.Play();
        }
    }
    
    private void StartLandEffects()
    {
        // Play land sound
        PlayLandSound();
        
        // Start land particle effect
        if (_landEffect != null)
        {
            _landEffect.Play();
        }
    }
    
    private void PlayLeapSound()
    {
        if (_audioSource == null) return;
        if (_jumpClip != null)
        {
            _audioSource.PlayOneShot(_jumpClip);
            return;
        }
    }
    
    private void PlayLandSound()
    {
        if (_audioSource == null) return;
        if (_landClip != null)
        {
            _audioSource.PlayOneShot(_landClip);
            return;
        }
    }
    
    private void SpawnAOEIndicator()
    {
        if (_aoeIndicatorPrefab != null)
        {
            Vector3 landingPosition = transform.position;
            var indicatorObj = Instantiate(_aoeIndicatorPrefab, landingPosition, Quaternion.identity);
            
            // Try to configure with AoeIndicatorSpawner component
            var spawner = indicatorObj.GetComponent<AoeIndicatorSpawner>();
            if (spawner != null)
            {
                spawner.radius = _attackRange;
                spawner.duration = _indicatorDuration;
                spawner.sortingOrder = _indicatorSortingOrder;
                spawner.color = _indicatorColor;
                spawner.spawnOnStart = true;
            }
            else
            {
                // Fallback: configure manually with SpriteRenderer
                var sr = indicatorObj.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    var c = sr.color;
                    c.r = _indicatorColor.r;
                    c.g = _indicatorColor.g;
                    c.b = _indicatorColor.b;
                    c.a = _indicatorColor.a;
                    sr.color = c;
                    sr.sortingOrder = _indicatorSortingOrder;
                    
                    // Scale to match attack range
                    float diameter = _attackRange * 2f;
                    float spriteWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
                    float targetScale = spriteWidth > 0.0001f ? (diameter / spriteWidth) : 1f;
                    indicatorObj.transform.localScale = Vector3.one * targetScale;
                    
                    // Add fade and destroy component if not present
                    var fade = indicatorObj.GetComponent<SpriteFadeAndDestroy>();
                    if (fade == null) fade = indicatorObj.AddComponent<SpriteFadeAndDestroy>();
                    fade.duration = _indicatorDuration;
                }
            }
        }
    }
    
    private IEnumerator Cooldown()
    {
        yield return new WaitForSeconds(_cooldownTime);
        _isOnCooldown = false;
    }
    
    private void SetAbilityConflicts(bool disable)
    {
        // Disable/enable other Sumaka abilities to prevent conflicts
        var basicAttack = GetComponent<SumakaBasicAttack>();
        if (basicAttack != null)
        {
            basicAttack.enabled = !disable;
        }
        
        var chargeAttack = GetComponent<SumakaChargeAttack>();
        if (chargeAttack != null)
        {
            chargeAttack.enabled = !disable;
        }
        
        // Will add other abilities as they're created
        // var ultimate = GetComponent<SumakaUltimate>();
        // if (ultimate != null)
        //     ultimate.enabled = !disable;
    }
    
    // Public properties for UI/status display
    public bool IsLeaping => _isLeaping;
    public bool IsOnCooldown => _isOnCooldown;
    
    private void OnDrawGizmosSelected()
    {
        // Draw attack range
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, _attackRange);
        
        // Draw leap height
        Gizmos.color = Color.blue;
        Vector3 peakPosition = transform.position + Vector3.up * _leapHeight;
        Gizmos.DrawLine(transform.position, peakPosition);
        Gizmos.DrawWireSphere(peakPosition, 0.2f);
    }
}