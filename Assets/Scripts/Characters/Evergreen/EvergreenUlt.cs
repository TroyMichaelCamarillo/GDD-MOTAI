using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class EvergreenUlt : MonoBehaviour
{
    [Header("Ultimate Settings")]
    [SerializeField] private float _duration = 7f;
    [SerializeField] private float _reflectionRadius = 5f;
    
    [Header("VFX Settings")]
    [SerializeField] private GameObject _vfxPrefab;
    [SerializeField] private float _vfxSpawnInterval = 0.3f;
    [SerializeField] private float _vfxLifetime = 1.5f;
    
    [Header("Sprite Override")]
    [SerializeField] private Sprite _ultimatePlayerSprite;
    [SerializeField] private bool _restoreSpriteOnEnd = true;
    
    [Header("Audio")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _ultimateActivationClip;
    [SerializeField] private AudioClip _vfxSpawnClip;
    [SerializeField] private AudioClip _ultimateEndClip;
    
    [Header("Katana References")]
    [SerializeField] private Transform _katanaIdleTransform;
    [SerializeField] private Transform _katanaActionTransform;
    
    // Runtime variables
    private SpriteRenderer _playerSpriteRenderer;
    private Sprite _originalPlayerSprite;
    private UltimateCharge _ultimateCharge;
    private bool _isActive = false;
    private Coroutine _ultimateCoroutine;
    private Coroutine _vfxSpawnCoroutine;
    
    // Reflection tracking
    private HashSet<GameObject> _reflectedProjectiles = new HashSet<GameObject>();
    private LayerMask _projectileLayerMask;
    
    // Reference to skill component for blocking
    private EvergreenSkill _skillComponent;

    private void Awake()
    {
        _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        _skillComponent = GetComponent<EvergreenSkill>();
        
        // Get player sprite renderer
        _playerSpriteRenderer = GetComponent<SpriteRenderer>();
        if (_playerSpriteRenderer == null)
        {
            _playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        
        if (_playerSpriteRenderer != null)
        {
            _originalPlayerSprite = _playerSpriteRenderer.sprite;
        }
        
        if (_ultimateCharge == null)
            Debug.LogWarning("EvergreenUlt: UltimateCharge not found in scene.");
            
        // Set up projectile layer mask (enemy projectiles on layer 8)
        _projectileLayerMask = 1 << 8;
        
        // Initialize audio source if not set
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
        }
    }

    private void OnUltimate()
    {
        if (!_isActive && _ultimateCharge != null && _ultimateCharge.IsUltimateReady())
        {
            StartCoroutine(ActivateUltimate());
        }
    }

    private IEnumerator ActivateUltimate()
    {
        _isActive = true;
        _reflectedProjectiles.Clear();
        
        // Block skill usage during ultimate
        if (_skillComponent != null)
        {
            _skillComponent.SetSkillBlocked(true);
        }
        
        // Play activation sound
        if (_ultimateActivationClip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_ultimateActivationClip);
        }
        
        // Change player sprite
        if (_ultimatePlayerSprite != null && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _ultimatePlayerSprite;
        }
        
        // Disable katana sprites
        SetKatanasEnabled(false);
        
        // Start VFX spawning
        if (_vfxSpawnCoroutine != null)
            StopCoroutine(_vfxSpawnCoroutine);
        _vfxSpawnCoroutine = StartCoroutine(SpawnVFXCoroutine());
        
        // Start reflection logic
        StartCoroutine(ReflectionCoroutine());
        
        // Wait for duration
        yield return new WaitForSeconds(_duration);
        
        // End ultimate
        EndUltimate();
    }

    private IEnumerator ReflectionCoroutine()
    {
        while (_isActive)
        {
            ReflectProjectilesInRadius();
            yield return new WaitForSeconds(0.1f); // Check every 0.1 seconds for performance
        }
    }

    private void ReflectProjectilesInRadius()
    {
        Collider2D[] nearbyColliders = Physics2D.OverlapCircleAll(transform.position, _reflectionRadius, _projectileLayerMask);
        
        foreach (Collider2D collider in nearbyColliders)
        {
            if (collider.CompareTag("EnemyProjectile") && !_reflectedProjectiles.Contains(collider.gameObject))
            {
                ReflectProjectile(collider.gameObject);
            }
        }
    }

    private void ReflectProjectile(GameObject projectile)
    {
        // Mark as reflected
        _reflectedProjectiles.Add(projectile);
        
        // Get EnemyProjectile component and set reflected
        EnemyProjectile enemyProjectile = projectile.GetComponent<EnemyProjectile>();
        if (enemyProjectile != null)
        {
            enemyProjectile.SetReflected(true);
        }
        
        // Calculate reflection direction (away from player)
        Vector2 toProjectile = (projectile.transform.position - transform.position).normalized;
        Vector2 reflectionDirection = toProjectile; // Reflect away from player
        
        // Reverse velocity
        Rigidbody2D rb = projectile.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            float originalSpeed = rb.linearVelocity.magnitude;
            rb.linearVelocity = reflectionDirection * originalSpeed;
            
            // Rotate projectile to face new direction
            float angle = Mathf.Atan2(reflectionDirection.y, reflectionDirection.x) * Mathf.Rad2Deg;
            projectile.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private IEnumerator SpawnVFXCoroutine()
    {
        while (_isActive)
        {
            SpawnVFX();
            yield return new WaitForSeconds(_vfxSpawnInterval);
        }
    }

    private void SpawnVFX()
    {
        if (_vfxPrefab == null) return;
        
        // Calculate random position within reflection radius
        Vector2 randomDirection = Random.insideUnitCircle.normalized;
        float randomDistance = Random.Range(0f, _reflectionRadius);
        Vector3 spawnPosition = transform.position + (Vector3)(randomDirection * randomDistance);
        
        // Spawn VFX with random rotation
        GameObject vfxInstance = Instantiate(_vfxPrefab, spawnPosition, Quaternion.identity);
        vfxInstance.transform.Rotate(0f, 0f, Random.Range(0f, 360f));
        
        // Play VFX spawn sound
        if (_vfxSpawnClip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_vfxSpawnClip);
        }
        
        // Start fade out and destroy coroutine
        StartCoroutine(FadeOutAndDestroyVFX(vfxInstance));
    }

    private IEnumerator FadeOutAndDestroyVFX(GameObject vfxInstance)
    {
        SpriteRenderer vfxRenderer = vfxInstance.GetComponentInChildren<SpriteRenderer>();
        Color originalColor = vfxRenderer != null ? vfxRenderer.color : Color.white;
        
        float elapsedTime = 0f;
        
        while (elapsedTime < _vfxLifetime)
        {
            if (vfxRenderer != null)
            {
                float alpha = Mathf.Lerp(1f, 0f, elapsedTime / _vfxLifetime);
                Color newColor = originalColor;
                newColor.a = alpha;
                vfxRenderer.color = newColor;
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        Destroy(vfxInstance);
    }

    private void EndUltimate()
    {
        _isActive = false;
        
        // Stop coroutines
        if (_vfxSpawnCoroutine != null)
        {
            StopCoroutine(_vfxSpawnCoroutine);
            _vfxSpawnCoroutine = null;
        }
        
        // Play end sound
        if (_ultimateEndClip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_ultimateEndClip);
        }
        
        // Restore original sprite
        if (_restoreSpriteOnEnd && _ultimatePlayerSprite != null && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _originalPlayerSprite;
        }
        
        // Re-enable katanas
        SetKatanasEnabled(true);
        
        // Unblock skill usage
        if (_skillComponent != null)
        {
            _skillComponent.SetSkillBlocked(false);
        }
        
        // Reset ultimate charge
        _ultimateCharge?.ResetCharge();
    }

    private void SetKatanasEnabled(bool enabled)
    {
        // Disable/Enable KatanaIdle and KatanaAction transforms
        if (_katanaIdleTransform != null)
            _katanaIdleTransform.gameObject.SetActive(enabled);
        
        if (_katanaActionTransform != null)
            _katanaActionTransform.gameObject.SetActive(enabled);
    }

    public bool IsUltimateActive()
    {
        return _isActive;
    }

    // Debug visualization
    private void OnDrawGizmosSelected()
    {
        if (_isActive)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, _reflectionRadius);
        }
    }
}