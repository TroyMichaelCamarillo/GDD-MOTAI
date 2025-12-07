using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sumakabilandalampasigan's basic knuckle attacks
/// Rapid-fire melee attacks: 2 damage, 10 attacks per second
/// Simple approach - uses existing weapon sprites directly
/// </summary>
public class SumakaBasicAttack : MonoBehaviour
{
    [Header("Basic Attack Settings")]
    [SerializeField] private float _damage = 2f;
    [SerializeField] private float _attacksPerSecond = 10f;
    [SerializeField] private float _attackRadius = 0.8f;
    [SerializeField] private float _attackRange = 1.5f; // How far the attack can reach
    [SerializeField] private Transform _attackPoint;
    
    [Header("Animation Settings")]
    [SerializeField] private float _punchDistance = 0.3f; // Visual animation distance
    [SerializeField] private float _punchDuration = 0.05f;
    [SerializeField] private float _returnDuration = 0.05f;
    
    [Header("Visual Feedback")]
    [SerializeField] private Transform _leftFist;
    [SerializeField] private Transform _rightFist;
    [SerializeField] private SpriteRenderer _leftFistRenderer;
    [SerializeField] private SpriteRenderer _rightFistRenderer;
    [SerializeField] private Color _attackColor = Color.yellow;
    [SerializeField] private float _flashDuration = 0.08f;
    
    [Header("Audio")]
    [SerializeField] private AudioClip[] _punchSounds;
    [SerializeField, Range(0f, 1f)] private float _punchVolume = 0.7f;
    [SerializeField] private AudioSource _audioSource;
    
    // Internal state
    private float _nextAttackTime = 0f;
    private bool _canAttack = true;
    private bool _isAttacking = false;
    private bool _fireContinuously = false;
    private bool _useLeftFist = true;
    
    // Original states
    private Vector3 _originalLeftPosition;
    private Vector3 _originalRightPosition;
    private Color _originalLeftColor;
    private Color _originalRightColor;
    
    // Camera reference for cursor detection
    private Camera _camera;
    // Other abilities for gating basic attack during skills
    private SumakaChargeAttack _chargeAttack;
    private SumakaLeapAttack _leapAttack;
    private SumakaUltimate _ultimate;
    // SumakaUltimate disables this component itself during ult

    private void Awake()
    {
        // Auto-find components if not assigned
        SetupComponents();
        // Cache other abilities
        _chargeAttack = GetComponent<SumakaChargeAttack>();
        _leapAttack = GetComponent<SumakaLeapAttack>();
    _ultimate = GetComponent<SumakaUltimate>();
        
        // Store original positions and colors
        if (_leftFist != null)
        {
            _originalLeftPosition = _leftFist.localPosition;
            if (_leftFistRenderer != null)
            {
                _originalLeftColor = _leftFistRenderer.color;
            }
        }
        
        if (_rightFist != null)
        {
            _originalRightPosition = _rightFist.localPosition;
            if (_rightFistRenderer != null)
            {
                _originalRightColor = _rightFistRenderer.color;
            }
        }
        
        // Setup audio
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f;
            }
        }
        
        // Get camera reference
        _camera = Camera.main;
        
        // Disable any cursor-following scripts on the fists
        DisableCursorFollowing();
    }
    
    private void DisableCursorFollowing()
    {
        // Disable cursor following on left fist
        if (_leftFist != null)
        {
            var scripts = _leftFist.GetComponents<MonoBehaviour>();
            foreach (var script in scripts)
            {
                if (script != null && script != this && script.GetType().Name.ToLower().Contains("melee"))
                {
                    script.enabled = false;
                }
            }
        }
        
        // Disable cursor following on right fist
        if (_rightFist != null)
        {
            var scripts = _rightFist.GetComponents<MonoBehaviour>();
            foreach (var script in scripts)
            {
                if (script != null && script != this && script.GetType().Name.ToLower().Contains("melee"))
                {
                    script.enabled = false;
                }
            }
        }
    }
    
    private void SetupComponents()
    {
        // Auto-find attack point
        if (_attackPoint == null)
        {
            _attackPoint = transform.Find("AttackPoint");
        }
        
        // Auto-find fists
        if (_leftFist == null)
        {
            _leftFist = transform.Find("LeftFist");
        }
        if (_rightFist == null)
        {
            _rightFist = transform.Find("RightFist");
        }
        
        // Get sprite renderers
        if (_leftFist != null && _leftFistRenderer == null)
        {
            _leftFistRenderer = _leftFist.GetComponent<SpriteRenderer>();
            if (_leftFistRenderer == null)
            {
                _leftFistRenderer = _leftFist.GetComponentInChildren<SpriteRenderer>();
            }
        }
        
        if (_rightFist != null && _rightFistRenderer == null)
        {
            _rightFistRenderer = _rightFist.GetComponent<SpriteRenderer>();
            if (_rightFistRenderer == null)
            {
                _rightFistRenderer = _rightFist.GetComponentInChildren<SpriteRenderer>();
            }
        }
    }

    private void Update()
    {
        // Block basic attack logic entirely while other skills are in use
        if (IsOtherSkillActive())
        {
            _fireContinuously = false;
            return;
        }
        // Make both fists face the cursor when not attacking
        if (!_isAttacking)
        {
            UpdateFistRotations();
        }
        
        // Handle rapid fire when input is held
        if (_fireContinuously && _canAttack && Time.time >= _nextAttackTime && !_isAttacking)
        {
            StartCoroutine(PerformAttack());
            _nextAttackTime = Time.time + (1f / _attacksPerSecond);
        }
    }

    private void UpdateFistRotations()
    {
        if (_camera == null) return;

        // Get cursor world position
        Vector3 mousePos = Input.mousePosition;
        Vector3 worldPos = _camera.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, -_camera.transform.position.z));
        worldPos.z = 0f;

        // Rotate left fist to face cursor
        if (_leftFist != null)
        {
            Vector3 leftDirection = (worldPos - _leftFist.position).normalized;
            float leftAngle = Mathf.Atan2(leftDirection.y, leftDirection.x) * Mathf.Rad2Deg;
            _leftFist.rotation = Quaternion.AngleAxis(leftAngle, Vector3.forward);
        }

        // Rotate right fist to face cursor
        if (_rightFist != null)
        {
            Vector3 rightDirection = (worldPos - _rightFist.position).normalized;
            float rightAngle = Mathf.Atan2(rightDirection.y, rightDirection.x) * Mathf.Rad2Deg;
            _rightFist.rotation = Quaternion.AngleAxis(rightAngle, Vector3.forward);
        }
    }

    private void OnFire(InputValue inputValue)
    {
        // Ignore fire input while other skills are active
        if (IsOtherSkillActive())
        {
            _fireContinuously = false;
            return;
        }
        _fireContinuously = inputValue.isPressed;
        
        if (inputValue.isPressed && _canAttack && Time.time >= _nextAttackTime && !_isAttacking)
        {
            StartCoroutine(PerformAttack());
            _nextAttackTime = Time.time + (1f / _attacksPerSecond);
        }
    }

    private IEnumerator PerformAttack()
    {
        // Safety: do not start an attack if other skills became active
        if (IsOtherSkillActive()) yield break;
        _isAttacking = true;
        
        // Choose which fist to use
        Transform currentFist = _useLeftFist ? _leftFist : _rightFist;
        SpriteRenderer currentRenderer = _useLeftFist ? _leftFistRenderer : _rightFistRenderer;
        Vector3 originalPosition = _useLeftFist ? _originalLeftPosition : _originalRightPosition;
        Color originalColor = _useLeftFist ? _originalLeftColor : _originalRightColor;
        
        // Play sound
        PlayPunchSound();
        
        // Flash effect
        if (currentRenderer != null)
        {
            StartCoroutine(FlashFist(currentRenderer, originalColor));
        }
        
        // Animate punch if we have a fist transform
        if (currentFist != null)
        {
            yield return StartCoroutine(AnimatePunch(currentFist, originalPosition));
        }
        else
        {
            // No animation, just wait briefly
            yield return new WaitForSeconds(_punchDuration + _returnDuration);
        }
        
        // Deal damage
        DealDamage();
        
        // Alternate fist for next attack
        _useLeftFist = !_useLeftFist;
        _isAttacking = false;
    }

    private bool IsOtherSkillActive()
    {
        // Charge or Leap in progress blocks basic attack; Ultimate disables this component entirely
        if (_chargeAttack != null && _chargeAttack.IsCharging) return true;
        if (_leapAttack != null && _leapAttack.IsLeaping) return true;
        if (_ultimate != null && _ultimate.IsUltimateActive) return true;
        return false;
    }
    
    private IEnumerator AnimatePunch(Transform fist, Vector3 originalPosition)
    {
        // Calculate punch direction towards cursor
        Vector3 punchDirection = GetPunchDirection(fist);
        Vector3 targetPosition = originalPosition + (punchDirection * _punchDistance);
        
        // Punch forward
        float elapsed = 0f;
        while (elapsed < _punchDuration)
        {
            float t = elapsed / _punchDuration;
            Vector3 currentPos = Vector3.Lerp(originalPosition, targetPosition, t);
            fist.localPosition = currentPos;
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        fist.localPosition = targetPosition;
        
        // Return to original position
        elapsed = 0f;
        while (elapsed < _returnDuration)
        {
            float t = elapsed / _returnDuration;
            Vector3 currentPos = Vector3.Lerp(targetPosition, originalPosition, t);
            fist.localPosition = currentPos;
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        fist.localPosition = originalPosition;
    }
    
    private Vector3 GetPunchDirection(Transform fist)
    {
        // Try to get cursor world position
        if (_camera != null)
        {
            Vector3 mousePos = Input.mousePosition;
            // Use proper z-distance for 2D camera
            Vector3 worldPos = _camera.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, -_camera.transform.position.z));
            worldPos.z = 0f; // Ensure 2D plane
            
            // Calculate direction from fist world position to cursor
            Vector3 fistWorldPos = fist.position;
            fistWorldPos.z = 0f;
            
            Vector3 direction = (worldPos - fistWorldPos).normalized;
            
            // Debug to see if direction is calculated correctly
            Debug.DrawLine(fistWorldPos, worldPos, fist == _leftFist ? Color.blue : Color.green, 0.5f);
            
            return direction;
        }
        
        // Fallback to attack point direction or right
        if (_attackPoint != null)
        {
            return _attackPoint.right;
        }
        
        return transform.right;
    }
    
    private IEnumerator FlashFist(SpriteRenderer renderer, Color originalColor)
    {
        renderer.color = _attackColor;
        yield return new WaitForSeconds(_flashDuration);
        renderer.color = originalColor;
    }
    
    private void PlayPunchSound()
    {
        if (_punchSounds != null && _punchSounds.Length > 0 && _audioSource != null)
        {
            AudioClip randomClip = _punchSounds[Random.Range(0, _punchSounds.Length)];
            _audioSource.PlayOneShot(randomClip, _punchVolume);
        }
    }
    
    private void DealDamage()
    {
        // Use cursor direction for attack positioning
        Vector3 attackDirection = Vector3.zero;

        // Determine active fist and direction
        Transform activeFist = null;
        if (_useLeftFist && _leftFist != null)
        {
            activeFist = _leftFist;
            attackDirection = GetPunchDirection(_leftFist);
        }
        else if (!_useLeftFist && _rightFist != null)
        {
            activeFist = _rightFist;
            attackDirection = GetPunchDirection(_rightFist);
        }
        else
        {
            // Fallback direction
            attackDirection = _attackPoint != null ? _attackPoint.right : transform.right;
        }

        // Calculate attack sweep origin from the active fist (prefer) or fallback to attackPoint/transform
        Vector2 basePos;
        if (activeFist != null)
        {
            basePos = (Vector2)activeFist.position;
        }
        else
        {
            basePos = _attackPoint != null ? (Vector2)_attackPoint.position : (Vector2)transform.position;
        }

        // Ensure direction is valid and normalized for physics cast
        Vector2 dir = ((Vector2)attackDirection).sqrMagnitude > 0.0001f ? ((Vector2)attackDirection).normalized : Vector2.right;
        Vector2 endPos = basePos + dir * _attackRange;

        // Debug visualization of the sweep
        Debug.DrawLine(basePos, endPos, Color.red, 0.2f);

        // De-duplicate enemies so we only apply once per attack
        var hitSet = new HashSet<HealthController>();

        // 1) Include anything already overlapping at the base position
        var startOverlaps = Physics2D.OverlapCircleAll(basePos, _attackRadius);
        foreach (var col in startOverlaps)
        {
            if (col != null && col.CompareTag("Enemy"))
            {
                var health = col.GetComponent<HealthController>();
                if (health != null && hitSet.Add(health))
                {
                    ApplyBasicHit(col, health);
                }
            }
        }

    // 2) Sweep a circle along the attack path to catch everything in between
    var castHits = Physics2D.CircleCastAll(basePos, _attackRadius, dir, _attackRange);
        foreach (var hit in castHits)
        {
            var col = hit.collider;
            if (col != null && col.CompareTag("Enemy"))
            {
                var health = col.GetComponent<HealthController>();
                if (health != null && hitSet.Add(health))
                {
                    ApplyBasicHit(col, health);
                }
            }
        }
    }

    private void ApplyBasicHit(Collider2D enemyCol, HealthController health)
    {
        // Damage
        health.TakeDamage(_damage);

        // Light knockback
        var rb = enemyCol.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            Vector2 knockDir = (enemyCol.transform.position - transform.position).normalized;
            rb.AddForce(knockDir * 2f, ForceMode2D.Impulse);
        }

        // Ultimate charge gain
        var ultimateCharge = GetComponent<UltimateCharge>();
        if (ultimateCharge != null)
        {
            ultimateCharge.AddChargeFromDamageDealt(_damage);
        }
    }
    
    // Public interface
    public bool IsAttacking() => _isAttacking;
    public void SetCanAttack(bool canAttack) => _canAttack = canAttack;
    
    // Debug visualization
    private void OnDrawGizmosSelected()
    {
        Vector3 pos = _attackPoint != null ? _attackPoint.position : transform.position;
        
        // Show attack radius at different ranges
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(pos, _attackRadius);
        
        // Show attack range
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(pos, _attackRange);
        
        // Show punch directions towards cursor (animation range)
        if (_leftFist != null)
        {
            Gizmos.color = Color.blue;
            Vector3 leftDir = GetPunchDirection(_leftFist);
            Gizmos.DrawLine(_leftFist.position, _leftFist.position + leftDir * _punchDistance);
            
            // Show actual attack range from left fist
            Gizmos.color = Color.cyan;
            Vector3 attackPos = _leftFist.position + leftDir * _attackRange;
            Gizmos.DrawWireSphere(attackPos, _attackRadius);
        }
        
        if (_rightFist != null)
        {
            Gizmos.color = Color.green;
            Vector3 rightDir = GetPunchDirection(_rightFist);
            Gizmos.DrawLine(_rightFist.position, _rightFist.position + rightDir * _punchDistance);
            
            // Show actual attack range from right fist
            Gizmos.color = Color.magenta;
            Vector3 attackPos = _rightFist.position + rightDir * _attackRange;
            Gizmos.DrawWireSphere(attackPos, _attackRadius);
        }
    }
}