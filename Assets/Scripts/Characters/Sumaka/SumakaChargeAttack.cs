using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class SumakaChargeAttack : MonoBehaviour
{
    [Header("Charge Settings")]
    [SerializeField] private float _maxChargeTime = 2.5f;
    [SerializeField] private float _minDamage = 1f;
    [SerializeField] private float _maxDamage = 8f;
    [SerializeField] private float _cooldownTime = 5f;
    
    [Header("Movement Settings")]
    [SerializeField] private float _lungeDistance = 5f;
    [SerializeField] private float _lungeDuration = 0.3f;
    [SerializeField] private float _chargeSlowdownFactor = 0.3f;
    [SerializeField] private float _punchDistance = 2f; // Base distance fist extends
    [Tooltip("Scales the base punch distance everywhere (during lunge and finisher). Lower this to reduce overall reach.")]
    [SerializeField, Range(0.1f, 2f)] private float _punchBaseMultiplier = 0.6f;
    
    [Header("Knockback Settings")]
    [SerializeField] private float _minKnockback = 2f;
    [SerializeField] private float _maxKnockback = 8f;
    [SerializeField] private float _knockbackDuration = 0.3f;
    
    [Header("Attack Detection")]
    [SerializeField] private Transform _attackPoint;
    [SerializeField] private float _attackRange = 1.5f;
    [SerializeField] private LayerMask _enemyLayers = 1 << 7; // Enemy layer
    
    [Header("Fist References")]
    [SerializeField] private Transform _leftFist;
    [SerializeField] private Transform _rightFist;
    [SerializeField] private SpriteRenderer _leftFistRenderer;
    [SerializeField] private SpriteRenderer _rightFistRenderer;
    
    [Header("Visual Effects")]
    [SerializeField] private SpriteRenderer _characterRenderer;
    [SerializeField] private Color _chargeColor = Color.yellow;
    [SerializeField] private ParticleSystem _chargeEffect;
    [SerializeField] private ParticleSystem _lungeEffect;
    
    [Header("Finisher Punch (end-of-lunge)")]
    [Tooltip("How far beyond the normal lunge extension the fist pushes at the finish (1 = no extra).")]
    [SerializeField, Range(1f, 2.5f)] private float _finisherExtensionMultiplier = 1.15f;
    [Tooltip("Time to extend the finisher push forward.")]
    [SerializeField] private float _finisherExtendDuration = 0.08f;
    [Tooltip("Time to retract the finisher back to the original position.")]
    [SerializeField] private float _finisherRetractDuration = 0.16f;
    
    [Header("Audio")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("Looped charging sound while holding Alt-Fire")]
    [SerializeField] private AudioClip _chargingLoopClip;
    [Tooltip("One-shot sound played right when releasing the charge before lunging")]
    [SerializeField] private AudioClip _releaseClip;
    
    // Components
    private Camera _camera;
    private Rigidbody2D _rigidbody;
    private HealthController _healthController;
    private PlayerMelee _playerMelee;
    private MovementBase _movementBase;
    // Dedicated loop source so one-shots can overlap
    private AudioSource _chargingLoopSource;
    
    // State tracking
    private bool _isCharging = false;
    private bool _isLunging = false;
    private bool _isOnCooldown = false;
    private float _currentChargeTime = 0f;
    private Vector3 _chargeDirection;
    private Color _originalColor;
    private float _originalTimeScale = 1f;
    private float _originalMoveSpeed = 0f;
    private bool _movementSlowed = false;
    
    // Charge visual effects
    private Transform _chargingFist;
    private Transform _hiddenFist;
    private Vector3 _originalChargingFistScale;
    private Vector3 _originalChargingFistPosition;
    private Vector3 _originalHiddenFistPosition;
    private SpriteRenderer _chargingFistRenderer;
    private SpriteRenderer _hiddenFistRenderer;
    // Track enemies damaged in the current lunge to avoid multi-hit stacking
    private HashSet<HealthController> _damagedThisLunge = new HashSet<HealthController>();
    
    // Input handling
    private bool _altFirePressed = false;
    private bool _altFireHeld = false;
    
    private void Start()
    {
        SetupComponents();
        StoreOriginalValues();
    }
    
    private void SetupComponents()
    {
        _camera = Camera.main;
        _rigidbody = GetComponent<Rigidbody2D>();
        _healthController = GetComponent<HealthController>();
        _playerMelee = GetComponent<PlayerMelee>();
        _movementBase = GetComponent<MovementBase>();
        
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
        // Ensure loop source exists
        if (_chargingLoopSource == null)
        {
            _chargingLoopSource = gameObject.AddComponent<AudioSource>();
            _chargingLoopSource.playOnAwake = false;
            _chargingLoopSource.loop = true;
            _chargingLoopSource.spatialBlend = 0f; // 2D
            _chargingLoopSource.volume = 1f;
        }
            
        if (_characterRenderer == null)
            _characterRenderer = GetComponent<SpriteRenderer>();
            
        // Try to find fists if not assigned
        if (_leftFist == null)
            _leftFist = transform.Find("LeftFist");
        if (_rightFist == null)
            _rightFist = transform.Find("RightFist");
            
        // Try to get fist renderers
        if (_leftFist != null && _leftFistRenderer == null)
            _leftFistRenderer = _leftFist.GetComponent<SpriteRenderer>();
        if (_rightFist != null && _rightFistRenderer == null)
            _rightFistRenderer = _rightFist.GetComponent<SpriteRenderer>();
            
        if (_attackPoint == null)
        {
            // Try to find attack point from PlayerMelee if it exists
            if (_playerMelee != null)
            {
                var attackPointField = typeof(PlayerMelee).GetField("attackPoint", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (attackPointField != null)
                    _attackPoint = (Transform)attackPointField.GetValue(_playerMelee);
            }
        }
    }
    
    private void StoreOriginalValues()
    {
        if (_characterRenderer != null)
            _originalColor = _characterRenderer.color;
            
        _originalTimeScale = Time.timeScale;
        
        // Store original movement speed from MovementBase
        if (_movementBase != null)
        {
            _originalMoveSpeed = _movementBase.GetSpeed();
        }
        else
        {
            _originalMoveSpeed = 5f; // Default fallback if no MovementBase found
        }
    }
    
    private void Update()
    {
        if (_isOnCooldown || _isLunging) return;
        
        HandleChargeInput();
        
        if (_isCharging)
        {
            UpdateCharge();
        }
    }
    
    private void HandleChargeInput()
    {
        // Start charging when alt fire is pressed
        if (_altFirePressed && !_isCharging)
        {
            StartCharging();
            _altFirePressed = false; // Reset flag after processing
        }
        
        // Release charge when alt fire is released
        if (!_altFireHeld && _isCharging)
        {
            ReleaseCharge();
        }
    }
    
    private void StartCharging()
    {
        _isCharging = true;
        _currentChargeTime = 0f;
        
        // Slow down movement speed
        ApplyChargeSlowdown();
        
        // Set up visual effects - choose which fist to use for charging
        SetupChargingVisuals();
        
        // Audio: start charging loop if provided
        if (_chargingLoopClip != null && _chargingLoopSource != null)
        {
            _chargingLoopSource.clip = _chargingLoopClip;
            if (!_chargingLoopSource.isPlaying)
                _chargingLoopSource.Play();
        }
        
        // Prevent other abilities
        SetAbilityConflicts(true);
    }
    
    private void UpdateCharge()
    {
        _currentChargeTime += Time.deltaTime; // Changed from unscaledDeltaTime
        
        // Clamp to max charge time
        _currentChargeTime = Mathf.Min(_currentChargeTime, _maxChargeTime);
        
        // Update charge direction towards cursor continuously
        _chargeDirection = GetChargeDirection(transform);
        
        // Update visual effects based on charge level
        UpdateChargeEffects();
        
        // Update charging fist position and scale
        UpdateChargingFistVisuals();
    }
    
    private void ReleaseCharge()
    {
        _isCharging = false;
        
        // Remove slowdown
        RemoveChargeSlowdown();
        
    // Stop charge effects
        StopChargeEffects();
        
        // Audio: stop charging loop and play release sound
        if (_chargingLoopSource != null && _chargingLoopSource.isPlaying)
        {
            _chargingLoopSource.Stop();
            _chargingLoopSource.clip = null;
        }
        if (_audioSource != null && _releaseClip != null)
        {
            _audioSource.PlayOneShot(_releaseClip);
        }

        // Get final charge direction
        _chargeDirection = GetChargeDirection(transform);
        
        // Perform lunge
        StartCoroutine(PerformLunge());
    }
    
    private Vector3 GetChargeDirection(Transform referenceTransform)
    {
        if (_camera != null)
        {
            Vector3 mousePos = Input.mousePosition;
            Vector3 worldPos = _camera.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, -_camera.transform.position.z));
            worldPos.z = 0f;
            
            Vector3 refPos = referenceTransform.position;
            refPos.z = 0f;
            
            return (worldPos - refPos).normalized;
        }
        
        return transform.right;
    }
    
    private IEnumerator PerformLunge()
    {
        _isLunging = true;
        _damagedThisLunge.Clear();
        
        // Calculate damage and knockback based on charge time
        float chargeRatio = _currentChargeTime / _maxChargeTime;
        float damage = Mathf.Lerp(_minDamage, _maxDamage, chargeRatio);
        float knockback = Mathf.Lerp(_minKnockback, _maxKnockback, chargeRatio);
        
        // Start lunge effects
        StartLungeEffects();
        
        // Store original position
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = startPosition + (_chargeDirection * _lungeDistance);
        
        // Animate both player lunge AND fist extension simultaneously
        float elapsed = 0f;
        while (elapsed < _lungeDuration)
        {
            float t = elapsed / _lungeDuration;
            
            // Apply easing curve for more impactful feeling
            // Using ease-out-back for a punchy feel with slight overshoot
            float easedT = EaseOutBack(t);
            
            // Move player
            Vector3 currentPos = Vector3.Lerp(startPosition, targetPosition, easedT);
            transform.position = currentPos;
            
            // Animate fist extension during lunge
            AnimateFistDuringLunge(easedT);
            
            // Check for enemies during lunge (each enemy damaged at most once per lunge)
            CheckForEnemiesAndDamage(damage, knockback);
            
            elapsed += Time.deltaTime;
            yield return null;
        }
        
    // Final position and damage check
        transform.position = targetPosition;
        CheckForEnemiesAndDamage(damage, knockback);
        
    // At end of lunge, extend fist forward briefly, then retract
    yield return StartCoroutine(EndPunchExtensionAndRetraction());
        
        // Stop lunge effects
        StopLungeEffects();
        
    _isLunging = false;
    _damagedThisLunge.Clear();
        
        // Start cooldown
        StartCoroutine(Cooldown());
        
        // Re-enable other abilities
        SetAbilityConflicts(false);
        
        // Cleanup visuals now that everything is done
        CleanupChargingVisuals();
    }

    private IEnumerator EndPunchExtensionAndRetraction()
    {
        if (_chargingFist == null) yield break;
        
        // Compute local direction based on current charge direction
        Vector3 localDirection = transform.InverseTransformDirection(_chargeDirection).normalized;
        
        // Starting from current lunge end extension (≈ at _punchDistance), push a bit further then retract to original
        Vector3 startLocal = _chargingFist.localPosition;
        float mul = Mathf.Max(1f, _finisherExtensionMultiplier);
        // Respect the global punch base multiplier here as well so finisher scales with overall reach
        Vector3 extraEndLocal = _originalChargingFistPosition + localDirection * (_punchDistance * _punchBaseMultiplier * mul);
        
        float extendDuration = Mathf.Max(0.01f, _finisherExtendDuration);
        float retractDuration = Mathf.Max(0.01f, _finisherRetractDuration);
        
        // Ensure scale stays as charged (no scaling changes here)
        float t = 0f;
        while (t < extendDuration)
        {
            float p = t / extendDuration;
            _chargingFist.localPosition = Vector3.Lerp(startLocal, extraEndLocal, p);
            t += Time.deltaTime;
            yield return null;
        }
        _chargingFist.localPosition = extraEndLocal;
        
        // Retract back to original local position
        t = 0f;
        while (t < retractDuration)
        {
            float p = t / retractDuration;
            _chargingFist.localPosition = Vector3.Lerp(extraEndLocal, _originalChargingFistPosition, p);
            t += Time.deltaTime;
            yield return null;
        }
        _chargingFist.localPosition = _originalChargingFistPosition;
    }
    
    private void CheckForEnemiesAndDamage(float damage, float knockbackForce)
    {
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(_attackPoint.position, _attackRange, _enemyLayers);
        
        foreach (Collider2D enemy in hitEnemies)
        {
            // Deal damage
            HealthController enemyHealth = enemy.GetComponent<HealthController>();
            if (enemyHealth != null && !_damagedThisLunge.Contains(enemyHealth))
            {
                enemyHealth.TakeDamage(damage);
                _damagedThisLunge.Add(enemyHealth);
                
                // Build ultimate charge
                // TODO: Uncomment when ultimateCharge is available in HealthController
                // if (_healthController != null && _healthController.ultimateCharge != null)
                // {
                //     _healthController.ultimateCharge.AddCharge(damage * 2f);
                // }
                
                // Apply knockback once when damage is applied
                ApplyKnockback(enemy, knockbackForce);
            }
        }
    }
    
    private void ApplyKnockback(Collider2D target, float force)
    {
        Rigidbody2D targetRb = target.GetComponent<Rigidbody2D>();
        if (targetRb != null)
        {
            Vector2 knockbackDirection = (target.transform.position - transform.position).normalized;
            targetRb.AddForce(knockbackDirection * force, ForceMode2D.Impulse);
            
            // Optional: Add a coroutine to reduce knockback over time
            StartCoroutine(ReduceKnockbackOverTime(targetRb));
        }
    }
    
    private IEnumerator ReduceKnockbackOverTime(Rigidbody2D targetRb)
    {
        float elapsed = 0f;
        while (elapsed < _knockbackDuration && targetRb != null)
        {
            targetRb.linearVelocity *= 0.95f; // Gradually reduce velocity
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
    
    private IEnumerator Cooldown()
    {
        _isOnCooldown = true;
        yield return new WaitForSeconds(_cooldownTime);
        _isOnCooldown = false;
    }
    
    private void ApplyChargeSlowdown()
    {
        _movementSlowed = true;
        
        // Slow down movement speed through MovementBase
        if (_movementBase != null && _originalMoveSpeed > 0)
        {
            float slowedSpeed = _originalMoveSpeed * _chargeSlowdownFactor;
            _movementBase.SetSpeed(slowedSpeed);
        }
    }
    
    private void SetupChargingVisuals()
    {
        // Choose right fist as the charging fist (you can change this logic)
        _chargingFist = _rightFist;
        _hiddenFist = _leftFist;
        _chargingFistRenderer = _rightFistRenderer;
        _hiddenFistRenderer = _leftFistRenderer;
        
        if (_chargingFist != null)
        {
            _originalChargingFistScale = _chargingFist.localScale;
            _originalChargingFistPosition = _chargingFist.localPosition;
        }
        
        if (_hiddenFist != null)
        {
            _originalHiddenFistPosition = _hiddenFist.localPosition;
            // Hide the other fist by making it transparent
            if (_hiddenFistRenderer != null)
            {
                Color color = _hiddenFistRenderer.color;
                color.a = 0f;
                _hiddenFistRenderer.color = color;
            }
        }
        
        // Store original color from the charging fist renderer
        if (_chargingFistRenderer != null)
        {
            _originalColor = _chargingFistRenderer.color;
        }
    }
    
    private void UpdateChargingFistVisuals()
    {
        if (_chargingFist == null) return;
        
        float chargeRatio = _currentChargeTime / _maxChargeTime;
        
        // Scale the charging fist based on damage (1x to 2x scale)
        float scaleMultiplier = Mathf.Lerp(1f, 2f, chargeRatio);
        Vector3 newScale = _originalChargingFistScale * scaleMultiplier;
        _chargingFist.localScale = newScale;
        
        // Keep fist in original position during charging (no forward movement yet)
        _chargingFist.localPosition = _originalChargingFistPosition;
        
        // Optional: Add some pulsing or energy effect
        if (_chargingFistRenderer != null)
        {
            float pulseIntensity = 0.3f + 0.3f * Mathf.Sin(Time.time * 8f); // Pulse between 0.3 and 0.6
            Color pulseColor = Color.Lerp(_originalColor, _chargeColor, pulseIntensity * chargeRatio);
            _chargingFistRenderer.color = pulseColor;
        }
    }
    
    private void AnimateFistDuringLunge(float lungeProgress)
    {
        if (_chargingFist == null) return;
        
        // Extend the fist forward during the lunge based on lunge progress
        float extensionDistance = lungeProgress * _punchDistance * _punchBaseMultiplier;
        
        // Convert world direction to local space for fist positioning
        Vector3 localDirection = transform.InverseTransformDirection(_chargeDirection);
        Vector3 extendedPosition = _originalChargingFistPosition + (localDirection * extensionDistance);
        
        _chargingFist.localPosition = extendedPosition;
    }
    
    private void CleanupChargingVisuals()
    {
        // Restore charging fist scale and position
        if (_chargingFist != null)
        {
            _chargingFist.localScale = _originalChargingFistScale;
            _chargingFist.localPosition = _originalChargingFistPosition;
        }
        
        // Restore hidden fist visibility and position
        if (_hiddenFist != null)
        {
            _hiddenFist.localPosition = _originalHiddenFistPosition;
            if (_hiddenFistRenderer != null)
            {
                Color color = _hiddenFistRenderer.color;
                color.a = 1f; // Restore full visibility
                _hiddenFistRenderer.color = color;
            }
        }
        
        // Reset charging fist color
        if (_chargingFistRenderer != null)
        {
            _chargingFistRenderer.color = _originalColor;
        }
        
        // Clear references
        _chargingFist = null;
        _hiddenFist = null;
        _chargingFistRenderer = null;
        _hiddenFistRenderer = null;
    }
    
    private void RemoveChargeSlowdown()
    {
        _movementSlowed = false;
        
        // Restore original movement speed through MovementBase
        if (_movementBase != null && _originalMoveSpeed > 0)
        {
            _movementBase.SetSpeed(_originalMoveSpeed);
        }
    }
    
    private void StartChargeEffects()
    {
        // Change character color
        if (_characterRenderer != null)
        {
            _characterRenderer.color = Color.Lerp(_originalColor, _chargeColor, 0.5f);
        }
        
        // Start particle effect
        if (_chargeEffect != null)
        {
            _chargeEffect.Play();
        }
    }
    
    private void UpdateChargeEffects()
    {
        float chargeRatio = _currentChargeTime / _maxChargeTime;
        
        // Update character color based on charge level
        if (_characterRenderer != null)
        {
            Color currentColor = Color.Lerp(_originalColor, _chargeColor, chargeRatio);
            _characterRenderer.color = currentColor;
        }
        
        // Update particle effects
        if (_chargeEffect != null && _chargeEffect.isPlaying)
        {
            var main = _chargeEffect.main;
            main.startSpeed = chargeRatio * 5f; // Increase particle speed with charge
        }
    }
    
    private void StopChargeEffects()
    {
        // Reset character color
        if (_characterRenderer != null)
        {
            _characterRenderer.color = _originalColor;
        }
        
        // Stop charge particle effect
        if (_chargeEffect != null)
        {
            _chargeEffect.Stop();
        }
    }
    
    private void StartLungeEffects()
    {
        if (_lungeEffect != null)
        {
            _lungeEffect.Play();
        }
    }
    
    private void StopLungeEffects()
    {
        if (_lungeEffect != null)
        {
            _lungeEffect.Stop();
        }
    }
    
    private void SetAbilityConflicts(bool disable)
    {
        // Disable/enable other Sumaka abilities to prevent conflicts
        var basicAttack = GetComponent<SumakaBasicAttack>();
        if (basicAttack != null)
        {
            basicAttack.enabled = !disable;
        }
        
        // Will add other abilities as they're created
        // var leapAttack = GetComponent<SumakaLeapAttack>();
        // if (leapAttack != null)
        //     leapAttack.enabled = !disable;
        
        // var ultimate = GetComponent<SumakaUltimate>();
        // if (ultimate != null)
        //     ultimate.enabled = !disable;
    }
    
    // Input System event handlers
    public void OnAltFire(InputValue value)
    {
        if (value.isPressed)
        {
            _altFirePressed = true;
            _altFireHeld = true;
        }
        else
        {
            _altFirePressed = false;
            _altFireHeld = false;
        }
    }
    
    // Public properties for UI/status display
    public bool IsCharging => _isCharging;
    public bool IsOnCooldown => _isOnCooldown;
    public float ChargeProgress => _currentChargeTime / _maxChargeTime;
    public float CooldownProgress
    {
        get
        {
            if (!_isOnCooldown) return 1f;
            // This would need a cooldown timer to calculate properly
            return 0f; // Placeholder
        }
    }
    
    // Easing functions for smooth animations
    private float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
    
    private float EaseOutQuad(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }
    
    private void OnDrawGizmosSelected()
    {
        // Draw attack range
        if (_attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(_attackPoint.position, _attackRange);
        }
        
        // Draw lunge distance
        Gizmos.color = Color.blue;
        Vector3 lungeEnd = transform.position + (transform.right * _lungeDistance);
        Gizmos.DrawLine(transform.position, lungeEnd);
        
        // Draw charge direction if charging
        if (_isCharging)
        {
            Gizmos.color = Color.yellow;
            Vector3 chargeEnd = transform.position + (_chargeDirection * _lungeDistance);
            Gizmos.DrawLine(transform.position, chargeEnd);
        }
    }
}