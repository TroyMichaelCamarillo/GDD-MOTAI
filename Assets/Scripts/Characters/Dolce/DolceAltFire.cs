// DolceAltFire.cs
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class DolceAltFire : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private GameObject _projectilePrefab;
    [SerializeField] private float _projectileSpeed = 10f;
    [SerializeField] private float _damage = 15f;
    [SerializeField] private float _cooldownTime = 5f;
    [SerializeField] private Transform _firePoint;
    
    [Header("Stack Settings")]
    [SerializeField] private int _maxStacks = 2;
    [SerializeField] private int _currentStacks = 2;
    
    [Header("Animation Settings")]
    [SerializeField] private float _altFireLungeDistance = 0.7f;
    [SerializeField] private float _altFireLungeDuration = 0.3f;
    [SerializeField] private float _altFireReturnDuration = 0.3f;
    [SerializeField] private AnimationCurve _lungeEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private AnimationCurve _returnEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    
    [Header("Visual Feedback")]
    [SerializeField] private SpriteRenderer _abilityIndicator;
    [SerializeField] private Color _cooldownColor = Color.gray;
    [SerializeField] private Color _readyColor = Color.white;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _altFireSound;
    [SerializeField] private AudioClip _projectileSound;
    [SerializeField] private AudioSource _audioSource;
    
    private bool _isCooldownActive = false;
    private bool _isAltFiring = false;
    private Color _originalIndicatorColor;
    private PlayerMelee _meleeComponent;
    private Vector3 _originalWeaponPosition;
    private float _cooldownTimer = 0f;
    
    // Events for UI updates
    public System.Action<int, int> OnStacksChanged; // current, max
    public System.Action<float> OnCooldownUpdate; // cooldown progress (0-1)
    
    private void Awake()
    {
        if (_firePoint == null)
        {
            // Try to find a fire point automatically
            _firePoint = transform.Find("FirePoint");
            if (_firePoint == null)
            {
                Debug.LogWarning("[DolceAltFire] No fire point assigned. Using player position.");
            }
        }
        
        if (_abilityIndicator != null)
        {
            _originalIndicatorColor = _abilityIndicator.color;
            _originalWeaponPosition = _abilityIndicator.transform.localPosition;
            _abilityIndicator.color = _readyColor;
        }
        
        // Set up audio source
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0; // 2D sound
            }
        }
        
        // Try to get the PlayerMelee component to check for conflicts
        _meleeComponent = GetComponent<PlayerMelee>();
        
        // Set up default ease curves if not set
        if (_lungeEaseCurve == null || _lungeEaseCurve.length == 0)
        {
            _lungeEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }
        if (_returnEaseCurve == null || _returnEaseCurve.length == 0)
        {
            _returnEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }
        
        // Initialize stacks
        _currentStacks = _maxStacks;
        OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
    }
    
    private void Update()
    {
        // Handle cooldown timer
        if (_isCooldownActive && _currentStacks < _maxStacks)
        {
            _cooldownTimer += Time.deltaTime;
            OnCooldownUpdate?.Invoke(_cooldownTimer / _cooldownTime);
            
            if (_cooldownTimer >= _cooldownTime)
            {
                AddStack();
                
                // Reset timer and check if we need to continue cooldown
                _cooldownTimer = 0f;
                if (_currentStacks < _maxStacks)
                {
                    // Continue cooldown for next stack
                    StartCoroutine(CooldownCoroutine());
                }
                else
                {
                    _isCooldownActive = false;
                    OnCooldownUpdate?.Invoke(0f);
                }
            }
        }
    }
    
    private void OnAltFire(InputValue inputValue)
    {
        if (inputValue.isPressed && _currentStacks > 0 && !_isAltFiring)
        {
            // Check if melee attack animation is active
            if (_meleeComponent != null && _meleeComponent.IsAttacking())
                return;
                
            StartCoroutine(PerformAltFire());
        }
    }
    
    private IEnumerator PerformAltFire()
    {
        _isAltFiring = true;
        
        // Consume a stack
        _currentStacks--;
        OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
        
        // Play alt fire sound
        if (_altFireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_altFireSound);
        }
        
        // Start cooldown if not already active and not at max stacks
        if (!_isCooldownActive && _currentStacks < _maxStacks)
        {
            StartCoroutine(CooldownCoroutine());
        }
        
        // Visual feedback
        if (_abilityIndicator != null)
        {
            // Store original position
            Vector3 originalPosition = _abilityIndicator.transform.localPosition;
            
            // Calculate lunge target position
            Vector3 lungeDirection = _firePoint != null ? _firePoint.right : transform.right;
            Vector3 lungeTarget = originalPosition + (lungeDirection * _altFireLungeDistance);
            
            // Lunge forward with easing
            float elapsedTime = 0f;
            while (elapsedTime < _altFireLungeDuration)
            {
                float t = elapsedTime / _altFireLungeDuration;
                float easedT = _lungeEaseCurve.Evaluate(t);
                
                _abilityIndicator.transform.localPosition = Vector3.Lerp(
                    originalPosition, 
                    lungeTarget, 
                    easedT
                );
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure we're exactly at the target position
            _abilityIndicator.transform.localPosition = lungeTarget;
            
            // Launch projectile at the peak of the lunge
            LaunchProjectile();
            
            // Return to original position with easing
            elapsedTime = 0f;
            while (elapsedTime < _altFireReturnDuration)
            {
                float t = elapsedTime / _altFireReturnDuration;
                float easedT = _returnEaseCurve.Evaluate(t);
                
                _abilityIndicator.transform.localPosition = Vector3.Lerp(
                    lungeTarget, 
                    originalPosition, 
                    easedT
                );
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure we're exactly at the original position
            _abilityIndicator.transform.localPosition = originalPosition;
        }
        else
        {
            // If no ability indicator, just launch the projectile
            LaunchProjectile();
        }
        
        // Animation complete, allow melee attacks again
        _isAltFiring = false;
    }
    
    private IEnumerator CooldownCoroutine()
    {
        _isCooldownActive = true;
        _cooldownTimer = 0f;
        
        // Visual feedback for cooldown
        if (_abilityIndicator != null)
        {
            _abilityIndicator.color = _cooldownColor;
        }
        
        // The actual cooldown is now handled in Update()
        yield return null;
    }
    
    private void LaunchProjectile()
    {
        // Play projectile sound
        if (_projectileSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_projectileSound);
        }
        
        // Determine spawn position and direction
        Vector3 spawnPosition = _firePoint != null ? _firePoint.position : transform.position;
        Vector2 fireDirection = _firePoint != null ? _firePoint.right : transform.right;
        
        // Instantiate projectile
        GameObject projectile = Instantiate(_projectilePrefab, spawnPosition, Quaternion.identity);
        
        // Apply velocity
        Rigidbody2D rb = projectile.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = fireDirection * _projectileSpeed;
        }
        
        // Rotate projectile to face fire direction
        float angle = Mathf.Atan2(fireDirection.y, fireDirection.x) * Mathf.Rad2Deg;
        projectile.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // Add a projectile component to handle damage
        DolceProjectile dolceProjectile = projectile.AddComponent<DolceProjectile>();
        dolceProjectile.SetDamage(_damage);
        dolceProjectile.SetShooter(gameObject);
        
        // Ignore collision with the player who shot it
        Collider2D playerCollider = GetComponent<Collider2D>();
        if (playerCollider != null)
        {
            Collider2D projectileCollider = projectile.GetComponent<Collider2D>();
            if (projectileCollider != null)
            {
                Physics2D.IgnoreCollision(projectileCollider, playerCollider);
            }
        }
        
        // Notify ultimate charge systems
        var ult = GetComponent<UltimateCharge>();
        if (ult == null) ult = GetComponentInParent<UltimateCharge>();
        if (ult != null)
        {
            ult.AddChargeFromDamageDealt(1f); // Add charge for using the ability
        }
    }
    
    private void AddStack()
    {
        if (_currentStacks < _maxStacks)
        {
            _currentStacks++;
            OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
            
            // Update visual feedback when we reach max stacks
            if (_currentStacks == _maxStacks && _abilityIndicator != null)
            {
                _abilityIndicator.color = _readyColor;
            }
        }
    }
    
    // Accessor methods
    public float GetDamage() => _damage;
    public void SetDamage(float damage) => _damage = damage;
    
    public float GetProjectileSpeed() => _projectileSpeed;
    public void SetProjectileSpeed(float speed) => _projectileSpeed = speed;
    
    public float GetCooldownTime() => _cooldownTime;
    public void SetCooldownTime(float cooldown) => _cooldownTime = cooldown;
    
    public int GetCurrentStacks() => _currentStacks;
    public int GetMaxStacks() => _maxStacks;
    public void SetMaxStacks(int maxStacks) 
    { 
        _maxStacks = maxStacks;
        if (_currentStacks > _maxStacks)
        {
            _currentStacks = _maxStacks;
        }
        OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
    }
    
    public bool IsOnCooldown() => _isCooldownActive;
    
    // Method to check if currently alt firing (animation in progress)
    public bool IsAltFiring()
    {
        return _isAltFiring;
    }
    
    // Method to add stacks (for power-ups or other effects)
    public void AddStacks(int amount)
    {
        _currentStacks = Mathf.Clamp(_currentStacks + amount, 0, _maxStacks);
        OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
        
        // Update visual feedback
        if (_currentStacks == _maxStacks && _abilityIndicator != null)
        {
            _abilityIndicator.color = _readyColor;
        }
    }
    
    // Method to reset cooldown and stacks (for respawn, etc.)
    public void ResetCooldown()
    {
        _currentStacks = _maxStacks;
        _isCooldownActive = false;
        _cooldownTimer = 0f;
        
        if (_abilityIndicator != null)
        {
            _abilityIndicator.color = _readyColor;
        }
        
        OnStacksChanged?.Invoke(_currentStacks, _maxStacks);
        OnCooldownUpdate?.Invoke(0f);
    }
}

// Projectile component for Dolce's alt fire
public class DolceProjectile : MonoBehaviour
{
    private float _damage;
    private GameObject _shooter;
    
    public void SetDamage(float damage)
    {
        _damage = damage;
    }
    
    public void SetShooter(GameObject shooter)
    {
        _shooter = shooter;
    }
    
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Enemy"))
        {
            HealthController health = collision.gameObject.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
                
                // Notify ultimate charge systems
                if (_shooter != null)
                {
                    UltimateCharge ultimateCharge = _shooter.GetComponent<UltimateCharge>();
                    if (ultimateCharge == null) ultimateCharge = _shooter.GetComponentInParent<UltimateCharge>();
                    if (ultimateCharge != null)
                    {
                        ultimateCharge.AddChargeFromDamageDealt(_damage);
                    }
                }
            }
        }
        
        // Don't destroy on collision with player (we're ignoring those collisions anyway)
        if (!collision.gameObject.CompareTag("Player"))
        {
            Destroy(gameObject);
        }
    }
}