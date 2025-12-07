// PlayerMelee.cs
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMelee : MonoBehaviour
{
    [Header("Melee Attack Settings")]
    [SerializeField] private float _damage = 10f;
    [SerializeField] private float _attackSpeed = 1f;
    [SerializeField] private float _attackRadius = 1f;
    [SerializeField] private Transform _firePoint;
    
    [SerializeField] private Transform _attackPoint;
    
    [Header("Animation Settings")]
    [SerializeField] private float _lungeDistance = 0.5f;
    [SerializeField] private float _lungeDuration = 0.2f;
    [SerializeField] private float _returnDuration = 0.2f;
    [SerializeField] private AnimationCurve _lungeEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private AnimationCurve _returnEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    
    [Header("Visual Feedback")]
    [SerializeField] private SpriteRenderer _weaponSpriteRenderer;
    [SerializeField] private Color _attackColor = Color.red;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _attackSound;
    [SerializeField] private AudioSource _audioSource;
    
    private float _nextAttackTime = 0f;
    private Color _originalWeaponColor;
    private bool _canAttack = true;
    private bool _isAttacking = false;
    private bool _fireContinuously = false;
    private Vector3 _originalWeaponPosition;
    private DolceAltFire _altFireComponent;

    private void Awake()
    {
        if (_weaponSpriteRenderer != null)
        {
            _originalWeaponColor = _weaponSpriteRenderer.color;
            _originalWeaponPosition = _weaponSpriteRenderer.transform.localPosition;
        }
        
        if (_firePoint == null)
        {
            // Try to find a fire point automatically
            _firePoint = transform.Find("FirePoint");
            if (_firePoint == null)
            {
                Debug.LogWarning("[PlayerMelee] No fire point assigned. Using player position.");
            }
        }
        if (_attackPoint == null)
        {
            // Try to find a fire point automatically
            _attackPoint = transform.Find("AttackPoint");
            if (_attackPoint == null)
            {
                Debug.LogWarning("[PlayerMelee] No fire point assigned. Using player position.");
            }
        }
        
        // Try to get the DolceAltFire component to check for conflicts
        _altFireComponent = GetComponent<DolceAltFire>();
        
        // Set up default ease curves if not set
        if (_lungeEaseCurve == null || _lungeEaseCurve.length == 0)
        {
            _lungeEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        }
        if (_returnEaseCurve == null || _returnEaseCurve.length == 0)
        {
            _returnEaseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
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
    }

    private void Update()
    {
        // Handle continuous firing if input is held down
        if (_fireContinuously && _canAttack && Time.time >= _nextAttackTime && !_isAttacking)
        {
            // Check if alt fire animation is active
            if (_altFireComponent != null && _altFireComponent.IsAltFiring())
                return;
                
            StartCoroutine(PerformMeleeAttack());
            _nextAttackTime = Time.time + (1f / _attackSpeed);
        }
    }

    private void OnFire(InputValue inputValue)
    {
        _fireContinuously = inputValue.isPressed;
        
        if (inputValue.isPressed && _canAttack && Time.time >= _nextAttackTime && !_isAttacking)
        {
            // Check if alt fire animation is active
            if (_altFireComponent != null && _altFireComponent.IsAltFiring())
                return;
                
            StartCoroutine(PerformMeleeAttack());
            _nextAttackTime = Time.time + (1f / _attackSpeed);
        }
    }

    private IEnumerator PerformMeleeAttack()
    {
        _isAttacking = true;
        
        // Play attack sound
        if (_attackSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_attackSound);
        }
        
        // Visual feedback
        if (_weaponSpriteRenderer != null)
        {
            StartCoroutine(FlashWeapon());
            
            // Store original position
            Vector3 originalPosition = _weaponSpriteRenderer.transform.localPosition;
            
            // Calculate lunge target position
            Vector3 lungeDirection = _firePoint != null ? _firePoint.right : transform.right;
            Vector3 lungeTarget = originalPosition + (lungeDirection * _lungeDistance);
            
            // Lunge forward with easing
            float elapsedTime = 0f;
            while (elapsedTime < _lungeDuration)
            {
                float t = elapsedTime / _lungeDuration;
                float easedT = _lungeEaseCurve.Evaluate(t);
                
                _weaponSpriteRenderer.transform.localPosition = Vector3.Lerp(
                    originalPosition, 
                    lungeTarget, 
                    easedT
                );
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure we're exactly at the target position
            _weaponSpriteRenderer.transform.localPosition = lungeTarget;
            
            // Detect enemies at the peak of the lunge
            Vector2 attackPosition = _attackPoint != null ? _attackPoint.position : transform.position;
            Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPosition, _attackRadius);
            
            bool hitEnemy = false;
            
            foreach (Collider2D enemy in hitEnemies)
            {
                if (enemy.CompareTag("Enemy"))
                {
                    // Apply damage to enemy using HealthController
                    HealthController enemyHealth = enemy.GetComponent<HealthController>();
                    if (enemyHealth != null)
                    {
                        enemyHealth.TakeDamage(_damage);
                        hitEnemy = true;
                        
                        // Notify ultimate charge systems
                        var ult = GetComponent<UltimateCharge>();
                        if (ult == null) ult = GetComponentInParent<UltimateCharge>();
                        if (ult != null)
                        {
                            ult.AddChargeFromDamageDealt(_damage);
                        }
                    }
                }
            }
            
            // Return to original position with easing
            elapsedTime = 0f;
            while (elapsedTime < _returnDuration)
            {
                float t = elapsedTime / _returnDuration;
                float easedT = _returnEaseCurve.Evaluate(t);
                
                _weaponSpriteRenderer.transform.localPosition = Vector3.Lerp(
                    lungeTarget, 
                    originalPosition, 
                    easedT
                );
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure we're exactly at the original position
            _weaponSpriteRenderer.transform.localPosition = originalPosition;
        }
        else
        {
            // If no weapon sprite, just detect enemies without animation
            Vector2 attackPosition = _attackPoint != null ? _attackPoint.position : transform.position;
            Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(attackPosition, _attackRadius);
            
            foreach (Collider2D enemy in hitEnemies)
            {
                if (enemy.CompareTag("Enemy"))
                {
                    HealthController enemyHealth = enemy.GetComponent<HealthController>();
                    if (enemyHealth != null)
                    {
                        enemyHealth.TakeDamage(_damage);
                        
                        var ult = GetComponent<UltimateCharge>();
                        if (ult == null) ult = GetComponentInParent<UltimateCharge>();
                        if (ult != null)
                        {
                            ult.AddChargeFromDamageDealt(_damage);
                        }
                    }
                }
            }
            
            // Brief delay before allowing next attack
            yield return new WaitForSeconds(0.1f);
        }
        
        _isAttacking = false;
    }
    
    private IEnumerator FlashWeapon()
    {
        if (_weaponSpriteRenderer != null)
        {
            _weaponSpriteRenderer.color = _attackColor;
            yield return new WaitForSeconds(0.1f);
            _weaponSpriteRenderer.color = _originalWeaponColor;
        }
    }
    
    public void SetCanAttack(bool canAttack)
    {
        _canAttack = canAttack;
    }
    
    // Gizmos to visualize attack radius in the editor
    private void OnDrawGizmosSelected()
    {
        if (_attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(_attackPoint.position, _attackRadius);
        }
        else if (Application.isPlaying)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _attackRadius);
        }
    }
    
    // Accessor methods
    public float GetDamage() => _damage;
    public void SetDamage(float damage) => _damage = damage;
    
    public float GetAttackSpeed() => _attackSpeed;
    public void SetAttackSpeed(float speed)
    {
        _attackSpeed = speed;
        // Adjust animation speed based on attack speed
        float totalAnimationTime = 1f / _attackSpeed;
        _lungeDuration = totalAnimationTime * 0.4f;
        _returnDuration = totalAnimationTime * 0.6f;
    }
    
    public float GetAttackRadius() => _attackRadius;
    public void SetAttackRadius(float radius) => _attackRadius = radius;
    
    // Method to check if currently attacking
    public bool IsAttacking()
    {
        return _isAttacking;
    }
}