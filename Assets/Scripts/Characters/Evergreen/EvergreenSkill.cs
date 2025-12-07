using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EvergreenSkill : MonoBehaviour
{
    [Header("Reflection Settings")]
    [SerializeField] private float _reflectionAngle = 90f;
    [SerializeField] private float _reflectionRadius = 5f;
    [SerializeField] private float _skillDuration = 3f;
    
    [Header("Sprite Transitions")]
    [SerializeField] private Transform _katanaIdleTransform;
    [SerializeField] private Transform _katanaActionTransform;
    [SerializeField] private Transform[] _katanaReflectTransforms;
    [SerializeField] private Transform _shurikenTransform;
    [SerializeField] private float _transitionDuration = 0.2f;
    [SerializeField] private float _reflectFlashDuration = 0.15f;
    
    [Header("Cooldown")]
    [SerializeField] private float _cooldown = 8f;
    
    [Header("Direction Indicator")]
    [SerializeField] private GameObject _directionIndicatorPrefab;
    [SerializeField] private float _indicatorFadeOutDuration = 0.3f;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _skillActivateSound;
    [SerializeField] private AudioClip _projectileReflectSound;
    [SerializeField] private AudioSource _audioSource;
    
    // Runtime variables
    private bool _isBlockedByUltimate = false;
    private bool _isSkillActive = false;
    private bool _isOnCooldown = false;
    private float _cooldownTimer = 0f;
    
    // Sprite management
    private SpriteRenderer _katanaIdleSprite;
    private SpriteRenderer _katanaActionSprite;
    private SpriteRenderer _shurikenSprite;
    private List<SpriteRenderer> _katanaReflectSprites = new List<SpriteRenderer>();
    private Coroutine _currentTransitionCoroutine;
    private Coroutine _skillDurationCoroutine;
    
    // Direction indicator
    private GameObject _directionIndicatorInstance;
    private SpriteRenderer _indicatorSpriteRenderer;
    
    // Queue for managing reflect flashes to prevent overlaps
    private Queue<IEnumerator> _reflectFlashQueue = new Queue<IEnumerator>();
    private Coroutine _currentReflectFlashProcessor;
    
    // Reflection tracking
    private HashSet<GameObject> _reflectedProjectiles = new HashSet<GameObject>();
    private LayerMask _projectileLayerMask;

    // Reference to other ability components for cancellation
    private EvergreenShoot _shootComponent;
    private EvergreenAltFire _altFireComponent;

    // Track Shuriken clones
    private List<GameObject> _shurikenClones = new List<GameObject>();

    private void Awake()
    {
        InitializeSpriteReferences();
        InitializeAudioSource();
        InitializeAbilityComponents();
        
        // Set up projectile layer mask (assuming enemy projectiles are on layer 8 based on prefab)
        _projectileLayerMask = 1 << 8;
    }

    private void InitializeSpriteReferences()
    {
        // Get sprite renderers for all katana states
        if (_katanaIdleTransform != null)
        {
            _katanaIdleSprite = _katanaIdleTransform.GetComponentInChildren<SpriteRenderer>();
        }
        
        if (_katanaActionTransform != null)
        {
            _katanaActionSprite = _katanaActionTransform.GetComponentInChildren<SpriteRenderer>();
            
            // Start with action sprite hidden
            if (_katanaActionSprite != null)
            {
                Color transparent = _katanaActionSprite.color;
                transparent.a = 0f;
                _katanaActionSprite.color = transparent;
            }
        }
        
        // Get shuriken sprite
        if (_shurikenTransform != null)
        {
            _shurikenSprite = _shurikenTransform.GetComponentInChildren<SpriteRenderer>();
        }
        
        // Get all reflect sprites
        foreach (Transform reflectTransform in _katanaReflectTransforms)
        {
            if (reflectTransform != null)
            {
                SpriteRenderer sprite = reflectTransform.GetComponentInChildren<SpriteRenderer>();
                if (sprite != null)
                {
                    _katanaReflectSprites.Add(sprite);
                    
                    // Start with reflect sprites hidden
                    Color transparent = sprite.color;
                    transparent.a = 0f;
                    sprite.color = transparent;
                }
            }
        }
        
        // Log warnings for missing references
        if (_katanaIdleSprite == null) Debug.LogWarning("[EvergreenSkill] KatanaIdle sprite not found!");
        if (_katanaActionSprite == null) Debug.LogWarning("[EvergreenSkill] KatanaAction sprite not found!");
        if (_shurikenSprite == null) Debug.LogWarning("[EvergreenSkill] Shuriken sprite not found!");
        if (_katanaReflectSprites.Count == 0) Debug.LogWarning("[EvergreenSkill] No KatanaReflect sprites found!");
    }

    private void InitializeAudioSource()
    {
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

    private void InitializeAbilityComponents()
    {
        _shootComponent = GetComponent<EvergreenShoot>();
        _altFireComponent = GetComponent<EvergreenAltFire>();
    }

    private void Update()
    {
        // Update cooldown timer
        if (_isOnCooldown)
        {
            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer <= 0f)
            {
                _isOnCooldown = false;
            }
        }
        
        // Check for projectiles to reflect while skill is active
        if (_isSkillActive)
        {
            CheckForProjectiles();
            UpdateDirectionIndicator();
        }
    }

    private void OnSkill(InputValue inputValue)
{
    if (inputValue.isPressed && !_isOnCooldown && !_isSkillActive && !_isBlockedByUltimate)
    {
        ActivateSkill();
    }
}

    // Handle cancellation when other abilities are used
    private void OnFire(InputValue inputValue)
    {
        if (inputValue.isPressed && _isSkillActive)
        {
            CancelSkill();
        }
    }

    private void OnAltFire(InputValue inputValue)
    {
        if (inputValue.isPressed && _isSkillActive)
        {
            CancelSkill();
        }
    }

    // You can add OnUltimate similarly when you implement ultimate ability
    private void OnUltimate(InputValue inputValue)
    {
        if (inputValue.isPressed && _isSkillActive)
        {
            CancelSkill();
        }
    }

    private void ActivateSkill()
    {
        _isSkillActive = true;
        _isOnCooldown = true;
        _cooldownTimer = _cooldown;
        _reflectedProjectiles.Clear();
        
        // Clear any queued reflect flashes
        _reflectFlashQueue.Clear();
        
        // Play activation sound
        if (_skillActivateSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_skillActivateSound);
        }
        
        // Create direction indicator
        CreateDirectionIndicator();
        
        // Disable shuriken and its clones
        SetShurikenEnabled(false);
        DisableShurikenClones();
        
        // Start sprite transition
        StartSpriteTransition();
        
        // Start skill duration timer
        if (_skillDurationCoroutine != null)
        {
            StopCoroutine(_skillDurationCoroutine);
        }
        _skillDurationCoroutine = StartCoroutine(SkillDurationCoroutine());
    }

    private void CreateDirectionIndicator()
    {
        if (_directionIndicatorPrefab != null && _directionIndicatorInstance == null)
        {
            _directionIndicatorInstance = Instantiate(_directionIndicatorPrefab, transform.position, Quaternion.identity);
            _directionIndicatorInstance.transform.SetParent(transform);
            
            // Get the sprite renderer from the child object
            Transform childWithSprite = _directionIndicatorInstance.transform.GetChild(0);
            if (childWithSprite != null)
            {
                _indicatorSpriteRenderer = childWithSprite.GetComponent<SpriteRenderer>();
            }
            
            // If we couldn't find it in the first child, search all children
            if (_indicatorSpriteRenderer == null)
            {
                _indicatorSpriteRenderer = _directionIndicatorInstance.GetComponentInChildren<SpriteRenderer>();
            }
            
            // Set initial transparency if found
            if (_indicatorSpriteRenderer != null)
            {
                Color indicatorColor = _indicatorSpriteRenderer.color;
                indicatorColor.a = 0.7f; // Semi-transparent
                _indicatorSpriteRenderer.color = indicatorColor;
            }
            
            UpdateDirectionIndicator();
        }
    }

    private void UpdateDirectionIndicator()
    {
        if (_directionIndicatorInstance == null) return;
        
        // Update position to match player
        _directionIndicatorInstance.transform.position = transform.position;
        
        // Get mouse position for direction
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mousePosition.z = 0f;
        Vector2 direction = (mousePosition - transform.position).normalized;
        
        // Rotate indicator to face mouse direction
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        _directionIndicatorInstance.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // DO NOT scale the indicator - keep original scale from prefab
        // The VFX should maintain its original appearance, just rotated
    }

    private void DestroyDirectionIndicator()
    {
        if (_directionIndicatorInstance != null)
        {
            StartCoroutine(FadeOutAndDestroyIndicator());
        }
    }

    private IEnumerator FadeOutAndDestroyIndicator()
    {
        if (_indicatorSpriteRenderer == null)
        {
            Destroy(_directionIndicatorInstance);
            yield break;
        }
        
        float elapsedTime = 0f;
        Color startColor = _indicatorSpriteRenderer.color;
        Color targetColor = startColor;
        targetColor.a = 0f;
        
        while (elapsedTime < _indicatorFadeOutDuration)
        {
            if (_indicatorSpriteRenderer != null)
            {
                _indicatorSpriteRenderer.color = Color.Lerp(startColor, targetColor, elapsedTime / _indicatorFadeOutDuration);
            }
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        if (_indicatorSpriteRenderer != null)
        {
            _indicatorSpriteRenderer.color = targetColor;
        }
        
        Destroy(_directionIndicatorInstance);
        _directionIndicatorInstance = null;
        _indicatorSpriteRenderer = null;
    }

    private void CancelSkill()
    {
        if (!_isSkillActive) return;

        // Stop all coroutines
        if (_skillDurationCoroutine != null)
        {
            StopCoroutine(_skillDurationCoroutine);
            _skillDurationCoroutine = null;
        }
        
        if (_currentTransitionCoroutine != null)
        {
            StopCoroutine(_currentTransitionCoroutine);
            _currentTransitionCoroutine = null;
        }
        
        if (_currentReflectFlashProcessor != null)
        {
            StopCoroutine(_currentReflectFlashProcessor);
            _currentReflectFlashProcessor = null;
        }
        
        // Clear the flash queue
        _reflectFlashQueue.Clear();
        
        _isSkillActive = false;
        
        // Destroy direction indicator with fade out
        DestroyDirectionIndicator();
        
        // Re-enable shuriken and its clones
        SetShurikenEnabled(true);
        EnableShurikenClones();
        
        // Transition back to idle immediately
        TransitionToIdleImmediate();
    }

    private IEnumerator SkillDurationCoroutine()
    {
        yield return new WaitForSeconds(_skillDuration);
        
        _isSkillActive = false;
        
        // Destroy direction indicator with fade out
        DestroyDirectionIndicator();
        
        // Re-enable shuriken and its clones
        SetShurikenEnabled(true);
        EnableShurikenClones();
        
        // Transition back to idle state with fallback to ensure all sprites are properly hidden
        TransitionToIdleWithFallback();
    }

    // ... (rest of the methods remain exactly the same as in the previous version)
    // The only changes are in UpdateDirectionIndicator() where I removed the scaling code

    private void SetShurikenEnabled(bool enabled)
    {
        if (_shurikenSprite != null)
        {
            _shurikenSprite.enabled = enabled;
        }
    }

    private void DisableShurikenClones()
    {
        // Find all shuriken clones by checking for duplicated shurikens in the same parent
        if (_shurikenTransform != null && _shurikenTransform.parent != null)
        {
            _shurikenClones.Clear();
            
            // Get all children of the shuriken's parent
            foreach (Transform child in _shurikenTransform.parent)
            {
                // Check if this is a shuriken clone (same name pattern or has specific components removed)
                if (child != _shurikenTransform && child.name.Contains("Shuriken"))
                {
                    SpriteRenderer cloneSprite = child.GetComponentInChildren<SpriteRenderer>();
                    if (cloneSprite != null)
                    {
                        cloneSprite.enabled = false;
                        _shurikenClones.Add(child.gameObject);
                    }
                }
            }
        }
        
        // Alternative method: Use EvergreenShoot component if available
        if (_shootComponent != null)
        {
            // Use reflection to access the private _duplicatedShurikens field
            System.Type shootType = _shootComponent.GetType();
            var duplicatedShurikensField = shootType.GetField("_duplicatedShurikens", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (duplicatedShurikensField != null)
            {
                List<GameObject> duplicatedShurikens = duplicatedShurikensField.GetValue(_shootComponent) as List<GameObject>;
                if (duplicatedShurikens != null)
                {
                    foreach (GameObject shuriken in duplicatedShurikens)
                    {
                        if (shuriken != null)
                        {
                            SpriteRenderer sprite = shuriken.GetComponentInChildren<SpriteRenderer>();
                            if (sprite != null)
                            {
                                sprite.enabled = false;
                                _shurikenClones.Add(shuriken);
                            }
                        }
                    }
                }
            }
        }
    }

    private void EnableShurikenClones()
    {
        // Re-enable all tracked shuriken clones
        foreach (GameObject shurikenClone in _shurikenClones)
        {
            if (shurikenClone != null)
            {
                SpriteRenderer sprite = shurikenClone.GetComponentInChildren<SpriteRenderer>();
                if (sprite != null)
                {
                    sprite.enabled = true;
                }
            }
        }
        _shurikenClones.Clear();
    }

    private void StartSpriteTransition()
    {
        // Stop any ongoing transitions
        if (_currentTransitionCoroutine != null)
        {
            StopCoroutine(_currentTransitionCoroutine);
        }
        
        _currentTransitionCoroutine = StartCoroutine(TransitionToAction());
    }

    private IEnumerator TransitionToAction()
    {
        // Fade out idle, fade in action simultaneously
        float elapsedTime = 0f;
        Color idleStartColor = _katanaIdleSprite.color;
        Color actionStartColor = _katanaActionSprite.color;
        Color idleTargetColor = new Color(idleStartColor.r, idleStartColor.g, idleStartColor.b, 0f);
        Color actionTargetColor = new Color(actionStartColor.r, actionStartColor.g, actionStartColor.b, 1f);
        
        while (elapsedTime < _transitionDuration)
        {
            if (_katanaIdleSprite != null)
            {
                _katanaIdleSprite.color = Color.Lerp(idleStartColor, idleTargetColor, elapsedTime / _transitionDuration);
            }
            
            if (_katanaActionSprite != null)
            {
                _katanaActionSprite.color = Color.Lerp(actionStartColor, actionTargetColor, elapsedTime / _transitionDuration);
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // Ensure final state
        if (_katanaIdleSprite != null) _katanaIdleSprite.color = idleTargetColor;
        if (_katanaActionSprite != null) _katanaActionSprite.color = actionTargetColor;
    }

    private void TransitionToIdleWithFallback()
    {
        if (_currentTransitionCoroutine != null)
        {
            StopCoroutine(_currentTransitionCoroutine);
        }
        
        _currentTransitionCoroutine = StartCoroutine(TransitionToIdleCoroutine());
    }

    private void TransitionToIdleImmediate()
    {
        // Immediately set sprites to idle state without animation
        ForceAllKatanasToIdleState();
    }

    private IEnumerator TransitionToIdleCoroutine()
    {
        // Fade out action, fade in idle simultaneously
        float elapsedTime = 0f;
        Color idleStartColor = _katanaIdleSprite.color;
        Color actionStartColor = _katanaActionSprite.color;
        Color idleTargetColor = new Color(idleStartColor.r, idleStartColor.g, idleStartColor.b, 1f);
        Color actionTargetColor = new Color(actionStartColor.r, actionStartColor.g, actionStartColor.b, 0f);
        
        // Also ensure all reflect sprites are hidden at the start
        ForceAllReflectSpritesHidden();
        
        while (elapsedTime < _transitionDuration)
        {
            if (_katanaIdleSprite != null)
            {
                _katanaIdleSprite.color = Color.Lerp(idleStartColor, idleTargetColor, elapsedTime / _transitionDuration);
            }
            
            if (_katanaActionSprite != null)
            {
                _katanaActionSprite.color = Color.Lerp(actionStartColor, actionTargetColor, elapsedTime / _transitionDuration);
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // Ensure final state with fallback
        ForceAllKatanasToIdleState();
    }

    private void ForceAllKatanasToIdleState()
    {
        // Force KatanaIdle to be visible
        if (_katanaIdleSprite != null)
        {
            Color idleColor = _katanaIdleSprite.color;
            idleColor.a = 1f;
            _katanaIdleSprite.color = idleColor;
        }
        
        // Force KatanaAction to be hidden
        if (_katanaActionSprite != null)
        {
            Color actionColor = _katanaActionSprite.color;
            actionColor.a = 0f;
            _katanaActionSprite.color = actionColor;
        }
        
        // Force all reflect sprites to be hidden
        ForceAllReflectSpritesHidden();
        
        // Additional safety: Check for any other katana sprites that might be visible
        KatanaSprite[] allKatanas = GetComponentsInChildren<KatanaSprite>(true);
        foreach (KatanaSprite katana in allKatanas)
        {
            if (katana.transform != _katanaIdleTransform)
            {
                SpriteRenderer sprite = katana.GetComponent<SpriteRenderer>();
                if (sprite != null)
                {
                    Color color = sprite.color;
                    color.a = 0f;
                    sprite.color = color;
                }
            }
        }
    }

    private void ForceAllReflectSpritesHidden()
    {
        // Hide all reflect sprites
        foreach (SpriteRenderer reflectSprite in _katanaReflectSprites)
        {
            if (reflectSprite != null)
            {
                Color reflectColor = reflectSprite.color;
                reflectColor.a = 0f;
                reflectSprite.color = reflectColor;
            }
        }
        
        // Additional safety: Find any reflect sprites we might have missed
        foreach (Transform reflectTransform in _katanaReflectTransforms)
        {
            if (reflectTransform != null)
            {
                SpriteRenderer[] sprites = reflectTransform.GetComponentsInChildren<SpriteRenderer>();
                foreach (SpriteRenderer sprite in sprites)
                {
                    Color color = sprite.color;
                    color.a = 0f;
                    sprite.color = color;
                }
            }
        }
    }

    private void CheckForProjectiles()
    {
        // Get mouse position for reflection direction
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mousePosition.z = 0f;
        Vector2 reflectionDirection = (mousePosition - transform.position).normalized;
        
        // Find all projectiles in radius
        Collider2D[] nearbyColliders = Physics2D.OverlapCircleAll(transform.position, _reflectionRadius, _projectileLayerMask);
        
        foreach (Collider2D collider in nearbyColliders)
        {
            if (collider.CompareTag("EnemyProjectile") && !_reflectedProjectiles.Contains(collider.gameObject))
            {
                // Check if projectile is within the cone angle
                Vector2 toProjectile = (collider.transform.position - transform.position).normalized;
                float angleToProjectile = Vector2.Angle(reflectionDirection, toProjectile);
                
                if (angleToProjectile <= _reflectionAngle * 0.5f)
                {
                    ReflectProjectile(collider.gameObject, reflectionDirection);
                }
            }
        }
    }

    private void ReflectProjectile(GameObject projectile, Vector2 reflectionDirection)
    {
        // Mark as reflected
        _reflectedProjectiles.Add(projectile);
        
        // Get EnemyProjectile component and set reflected
        EnemyProjectile enemyProjectile = projectile.GetComponent<EnemyProjectile>();
        if (enemyProjectile != null)
        {
            enemyProjectile.SetReflected(true);
        }
        
        // Reverse velocity towards mouse direction with some randomness for spread
        Rigidbody2D rb = projectile.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            // Add some random spread to make it look more natural
            float randomSpread = Random.Range(-10f, 10f);
            Vector2 finalDirection = RotateVector(reflectionDirection, randomSpread);
            
            // Maintain original speed but in new direction
            float originalSpeed = rb.linearVelocity.magnitude;
            rb.linearVelocity = finalDirection * originalSpeed;
            
            // Rotate projectile to face new direction
            float angle = Mathf.Atan2(finalDirection.y, finalDirection.x) * Mathf.Rad2Deg;
            projectile.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
        
        // Play reflect sound
        if (_projectileReflectSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_projectileReflectSound);
        }
        
        // Trigger reflect flash animation
        TriggerReflectFlash();
    }

    private void TriggerReflectFlash()
    {
        // Create a new flash coroutine
        IEnumerator newFlash = ReflectFlashCoroutine();
        
        // Add to queue
        _reflectFlashQueue.Enqueue(newFlash);
        
        // If no processor is running, start processing the queue
        if (_currentReflectFlashProcessor == null)
        {
            _currentReflectFlashProcessor = StartCoroutine(ProcessReflectFlashQueue());
        }
    }

    private IEnumerator ProcessReflectFlashQueue()
    {
        while (_reflectFlashQueue.Count > 0)
        {
            // Get the next flash from the queue
            IEnumerator flashCoroutine = _reflectFlashQueue.Dequeue();
            
            // Immediately hide any previous reflect sprites and show action sprite
            ResetToActionState();
            
            // Run the flash coroutine to completion
            yield return StartCoroutine(flashCoroutine);
            
            // Small delay between flashes to make them distinguishable
            if (_reflectFlashQueue.Count > 0)
            {
                yield return new WaitForSeconds(0.05f);
            }
        }
        
        _currentReflectFlashProcessor = null;
    }

    private void ResetToActionState()
    {
        // Immediately hide all reflect sprites
        foreach (SpriteRenderer reflectSprite in _katanaReflectSprites)
        {
            if (reflectSprite != null)
            {
                Color reflectColor = reflectSprite.color;
                reflectColor.a = 0f;
                reflectSprite.color = reflectColor;
            }
        }
        
        // Immediately show action sprite
        if (_katanaActionSprite != null)
        {
            Color actionColor = _katanaActionSprite.color;
            actionColor.a = 1f;
            _katanaActionSprite.color = actionColor;
        }
    }

    private IEnumerator ReflectFlashCoroutine()
    {
        // Hide action sprite
        if (_katanaActionSprite != null)
        {
            Color actionColor = _katanaActionSprite.color;
            actionColor.a = 0f;
            _katanaActionSprite.color = actionColor;
        }
        
        // Show random reflect sprite
        if (_katanaReflectSprites.Count > 0)
        {
            int randomIndex = Random.Range(0, _katanaReflectSprites.Count);
            SpriteRenderer randomReflectSprite = _katanaReflectSprites[randomIndex];
            
            if (randomReflectSprite != null)
            {
                // Show reflect sprite
                Color reflectColor = randomReflectSprite.color;
                reflectColor.a = 1f;
                randomReflectSprite.color = reflectColor;
                
                // Wait for flash duration
                yield return new WaitForSeconds(_reflectFlashDuration);
                
                // Hide reflect sprite
                reflectColor.a = 0f;
                randomReflectSprite.color = reflectColor;
            }
        }
        
        // Show action sprite again
        if (_katanaActionSprite != null)
        {
            Color actionColor = _katanaActionSprite.color;
            actionColor.a = 1f;
            _katanaActionSprite.color = actionColor;
        }
    }

    private Vector2 RotateVector(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);
        
        float x = vector.x * cos - vector.y * sin;
        float y = vector.x * sin + vector.y * cos;
        
        return new Vector2(x, y).normalized;
    }

    // Public methods for UI and other systems
    public bool IsSkillActive() => _isSkillActive;
    public bool IsOnCooldown() => _isOnCooldown;
    public float GetCooldownProgress() => Mathf.Clamp01(1f - (_cooldownTimer / _cooldown));

    // Debug visualization
    private void OnDrawGizmosSelected()
    {
        if (_isSkillActive)
        {
            // Draw reflection radius
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, _reflectionRadius);

            // Draw reflection cone
            Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            mousePosition.z = 0f;
            Vector2 direction = (mousePosition - transform.position).normalized;

            Vector2 coneLeft = RotateVector(direction, -_reflectionAngle * 0.5f) * _reflectionRadius;
            Vector2 coneRight = RotateVector(direction, _reflectionAngle * 0.5f) * _reflectionRadius;

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, (Vector2)transform.position + coneLeft);
            Gizmos.DrawLine(transform.position, (Vector2)transform.position + coneRight);
            Gizmos.DrawLine((Vector2)transform.position + coneLeft, (Vector2)transform.position + coneRight);
        }
    }
    // Add this method to your EvergreenSkill.cs script
public void SetSkillBlocked(bool blocked)
{
    _isBlockedByUltimate = blocked;
    
    if (blocked && _isSkillActive)
    {
        CancelSkill();
    }
}
}

// Helper component to identify katana sprites
public class KatanaSprite : MonoBehaviour { }