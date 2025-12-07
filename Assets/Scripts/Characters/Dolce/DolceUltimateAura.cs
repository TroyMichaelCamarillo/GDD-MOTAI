using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class DolceUltimateAura : MonoBehaviour
{
    [Header("Aura Settings")]
    [SerializeField] private float _damagePerTick = 5f;
    [SerializeField] private float _tickInterval = 0.5f;
    [SerializeField] private float _fadeInDuration = 0.5f;
    [SerializeField] private float _fadeOutDuration = 1f;
    [SerializeField] private float _fadeSmoothness = 2f;
    
    [Header("VFX Settings")]
    [SerializeField] private GameObject[] _vfxPrefabs;
    [SerializeField] private float _vfxSpawnInterval = 0.2f;
    [SerializeField] private float _vfxDuration = 1f;
    [SerializeField] private float _vfxFadeDuration = 0.5f;
    [SerializeField] private int _maxVfxInstances = 20;
    
    [Header("Audio Settings")]
    [SerializeField] private AudioClip _startClip;
    [SerializeField] private AudioClip _attackTickClip;
    [SerializeField] private AudioClip _enemyDamageClip;
    [SerializeField] private AudioClip _endClip;
    [SerializeField] private float _audioVolume = 1f;
    
    private Transform _target;
    private float _duration;
    private bool _isActive = true;
    private float _damageTimer = 0f;
    private float _vfxSpawnTimer = 0f;
    
    // Component references
    private SpriteRenderer _spriteRenderer;
    private CircleCollider2D _collider;
    private AudioSource _audioSource;
    private Color _originalColor;
    private Vector3 _originalScale;
    
    // VFX management
    private List<GameObject> _activeVfxInstances = new List<GameObject>();

    public void Initialize(Transform target, float duration)
    {
        _target = target;
        _duration = duration;
        
        // Get components
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _collider = GetComponent<CircleCollider2D>();
        _audioSource = GetComponent<AudioSource>();
        
        // Ensure we have an AudioSource
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.volume = _audioVolume;
            _audioSource.spatialBlend = 1f; // 3D audio
        }
        
        if (_spriteRenderer != null)
        {
            _originalColor = _spriteRenderer.color;
            _originalScale = transform.localScale;
            
            // Start fade in
            StartCoroutine(FadeIn());
        }
        
        // Play start audio clip
        PlayAudioClip(_startClip);
        
        // Start the ultimate timer
        StartCoroutine(UltimateTimer());
    }

    private void Update()
    {
        if (_target != null && _isActive)
        {
            // Follow the target
            transform.position = _target.position;
            
            // Handle damage ticks
            _damageTimer += Time.deltaTime;
            if (_damageTimer >= _tickInterval)
            {
                ProcessTick();
                _damageTimer = 0f;
            }
            
            // Handle VFX spawning with separate timer
            _vfxSpawnTimer += Time.deltaTime;
            if (_vfxSpawnTimer >= _vfxSpawnInterval)
            {
                SpawnRandomVFX();
                _vfxSpawnTimer = 0f;
            }
        }
    }

    private void ProcessTick()
    {
        // Play attack tick audio
        PlayAudioClip(_attackTickClip);
        
        if (_collider == null) return;
        
        float radius = _collider.radius * transform.localScale.x;
        Collider2D[] hitObjects = Physics2D.OverlapCircleAll(transform.position, radius);
        
        List<GameObject> enemies = new List<GameObject>();
        List<GameObject> projectiles = new List<GameObject>();
        
        // Categorize hit objects
        foreach (Collider2D obj in hitObjects)
        {
            if (obj.CompareTag("Enemy"))
            {
                enemies.Add(obj.gameObject);
            }
            else if (obj.CompareTag("EnemyProjectile"))
            {
                projectiles.Add(obj.gameObject);
            }
        }
        
        // Randomly select one action
        bool actionTaken = false;
        bool enemyDamaged = false;
        
        if (enemies.Count > 0 || projectiles.Count > 0)
        {
            int randomChoice = Random.Range(0, 2); // 0 for enemy, 1 for projectile
            
            if (randomChoice == 0 && enemies.Count > 0)
            {
                // Damage random enemy
                GameObject randomEnemy = enemies[Random.Range(0, enemies.Count)];
                HealthController enemyHealth = randomEnemy.GetComponent<HealthController>();
                if (enemyHealth != null)
                {
                    enemyHealth.TakeDamage(_damagePerTick);
                    actionTaken = true;
                    enemyDamaged = true;
                }
            }
            else if (projectiles.Count > 0)
            {
                // Destroy random projectile
                GameObject randomProjectile = projectiles[Random.Range(0, projectiles.Count)];
                Destroy(randomProjectile);
                actionTaken = true;
            }
            
            // If preferred choice wasn't available, try the other
            if (!actionTaken)
            {
                if (enemies.Count > 0)
                {
                    GameObject randomEnemy = enemies[Random.Range(0, enemies.Count)];
                    HealthController enemyHealth = randomEnemy.GetComponent<HealthController>();
                    if (enemyHealth != null)
                    {
                        enemyHealth.TakeDamage(_damagePerTick);
                        actionTaken = true;
                        enemyDamaged = true;
                    }
                }
                else if (projectiles.Count > 0)
                {
                    GameObject randomProjectile = projectiles[Random.Range(0, projectiles.Count)];
                    Destroy(randomProjectile);
                    actionTaken = true;
                }
            }
        }
        
        // Play enemy damage audio if an enemy was damaged
        if (enemyDamaged)
        {
            PlayAudioClip(_enemyDamageClip);
        }
    }

    private void SpawnRandomVFX()
    {
        if (_vfxPrefabs == null || _vfxPrefabs.Length == 0) return;
        
        // Clean up destroyed VFX instances
        _activeVfxInstances.RemoveAll(item => item == null);
        
        // Limit maximum VFX instances
        if (_activeVfxInstances.Count >= _maxVfxInstances) return;
        
        // Select random VFX prefab
        GameObject vfxPrefab = _vfxPrefabs[Random.Range(0, _vfxPrefabs.Length)];
        if (vfxPrefab == null) return;
        
        // Calculate random position within aura bounds
        float radius = _collider.radius * transform.localScale.x * 0.8f; // Slightly smaller than aura
        Vector2 randomOffset = Random.insideUnitCircle * radius;
        Vector3 spawnPosition = transform.position + new Vector3(randomOffset.x, randomOffset.y, 0);
        
        // Instantiate VFX without parenting to avoid transform issues
        GameObject vfxInstance = Instantiate(vfxPrefab, spawnPosition, Quaternion.identity);
        
        // Add to active instances
        _activeVfxInstances.Add(vfxInstance);
        
        // Start VFX lifecycle coroutine
        StartCoroutine(VFXLifecycle(vfxInstance));
    }

    private IEnumerator VFXLifecycle(GameObject vfxInstance)
    {
        // Get all SpriteRenderers in the VFX instance and its children
        SpriteRenderer[] vfxRenderers = vfxInstance.GetComponentsInChildren<SpriteRenderer>();
        
        if (vfxRenderers.Length > 0)
        {
            // Store original colors and set initial alpha to 1
            Color[] originalColors = new Color[vfxRenderers.Length];
            for (int i = 0; i < vfxRenderers.Length; i++)
            {
                originalColors[i] = vfxRenderers[i].color;
                Color startColor = originalColors[i];
                startColor.a = 1f;
                vfxRenderers[i].color = startColor;
            }
            
            // Wait for main duration
            yield return new WaitForSeconds(_vfxDuration);
            
            // Fade out
            float elapsedTime = 0f;
            while (elapsedTime < _vfxFadeDuration)
            {
                float t = elapsedTime / _vfxFadeDuration;
                float smoothT = Mathf.Pow(t, _fadeSmoothness);
                
                for (int i = 0; i < vfxRenderers.Length; i++)
                {
                    Color newColor = originalColors[i];
                    newColor.a = Mathf.Lerp(1f, 0f, smoothT);
                    vfxRenderers[i].color = newColor;
                }
                
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            
            // Ensure complete transparency
            for (int i = 0; i < vfxRenderers.Length; i++)
            {
                Color finalColor = vfxRenderers[i].color;
                finalColor.a = 0f;
                vfxRenderers[i].color = finalColor;
            }
        }
        else
        {
            // If no SpriteRenderer found, just wait and destroy
            yield return new WaitForSeconds(_vfxDuration + _vfxFadeDuration);
        }
        
        // Remove from active instances and destroy
        _activeVfxInstances.Remove(vfxInstance);
        Destroy(vfxInstance);
    }

    private IEnumerator FadeIn()
    {
        float elapsedTime = 0f;
        
        while (elapsedTime < _fadeInDuration)
        {
            if (_spriteRenderer != null)
            {
                float t = elapsedTime / _fadeInDuration;
                float smoothT = Mathf.Pow(t, _fadeSmoothness);
                
                // Fade alpha
                float alpha = Mathf.Lerp(0f, _originalColor.a, smoothT);
                Color newColor = _originalColor;
                newColor.a = alpha;
                _spriteRenderer.color = newColor;
                
                // Scale up
                float scale = Mathf.Lerp(0f, 1f, smoothT);
                transform.localScale = _originalScale * scale;
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // Ensure final values
        if (_spriteRenderer != null)
        {
            _spriteRenderer.color = _originalColor;
            transform.localScale = _originalScale;
        }
    }

    private IEnumerator UltimateTimer()
    {
        // Wait for the ultimate duration (excluding fade in/out times)
        yield return new WaitForSeconds(_duration - _fadeInDuration - _fadeOutDuration);
        
        // Deactivate damaging and VFX spawning
        _isActive = false;
        
        // Play end audio clip
        PlayAudioClip(_endClip);
        
        // Start fade out animation
        yield return StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        float elapsedTime = 0f;
        
        while (elapsedTime < _fadeOutDuration)
        {
            if (_spriteRenderer != null)
            {
                float t = elapsedTime / _fadeOutDuration;
                float smoothT = Mathf.Pow(t, _fadeSmoothness);
                
                // Fade alpha
                float alpha = Mathf.Lerp(_originalColor.a, 0f, smoothT);
                Color newColor = _originalColor;
                newColor.a = alpha;
                _spriteRenderer.color = newColor;
                
                // Shrink scale
                float scale = Mathf.Lerp(1f, 0f, smoothT);
                transform.localScale = _originalScale * scale;
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        // Clean up any remaining VFX instances
        foreach (GameObject vfx in _activeVfxInstances)
        {
            if (vfx != null)
                Destroy(vfx);
        }
        _activeVfxInstances.Clear();
        
        // Destroy the aura
        Destroy(gameObject);
    }

    private void PlayAudioClip(AudioClip clip)
    {
        if (clip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(clip, _audioVolume);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (_collider != null && _isActive)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _collider.radius * transform.localScale.x);
        }
    }
}