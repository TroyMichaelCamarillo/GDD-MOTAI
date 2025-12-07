using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class DolceUltimate : MonoBehaviour
{
    [Header("Ultimate Settings")]
    [SerializeField] private float _duration = 7f;
    [SerializeField] private float _slowFactor = 0.5f; // Speed multiplier during ultimate
    
    [Header("Ultimate Prefab")]
    [SerializeField] private GameObject _auraPrefab;
    
    [Header("Ultimate Player Sprite Override")]
    [SerializeField] private Sprite _ultimatePlayerSprite;
    [SerializeField] private bool _restoreSpriteOnEnd = true;
    [SerializeField, Range(0f, 60f)] private float _ultimateSpriteDuration = 0f;

    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _ultimateActivationClip;
    
    private SpriteRenderer _playerSpriteRenderer;
    private Sprite _originalPlayerSprite;
    private bool _spriteOverrideActive = false;

    private MovementBase _movement;
    private UltimateCharge _ultimateCharge;
    private HealthController _healthController;
    private Collider2D _playerCollider;
    
    private GameObject _activeAura;
    private bool _isUltimateActive = false;
    private float _originalSpeed;

    private void Awake()
    {
        _movement = GetComponent<MovementBase>();
        _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        _healthController = GetComponent<HealthController>();
        _playerCollider = GetComponent<Collider2D>();
        
        // Get player sprite renderer
        _playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (_playerSpriteRenderer != null)
        {
            _originalPlayerSprite = _playerSpriteRenderer.sprite;
        }

        if (_ultimateCharge == null)
        {
            Debug.LogError("UltimateCharge component not found in scene.");
        }
    }

    private void OnUltimate(InputValue inputValue)
    {
        if (inputValue.isPressed && !_isUltimateActive && _ultimateCharge != null && _ultimateCharge.IsUltimateReady())
        {
            StartCoroutine(ActivateUltimate());
        }
    }

    private IEnumerator ActivateUltimate()
    {
        _isUltimateActive = true;
        
        // Play activation sound
        if (_ultimateActivationClip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_ultimateActivationClip);
        }
        
        // Store original values
        _originalSpeed = _movement.GetSpeed();
        
        // Apply slow effect
        _movement.SetSpeed(_originalSpeed * _slowFactor);
        
        // Make player invisible and invulnerable
        SetPlayerVisibility(false);
        SetPlayerInvulnerability(true);
        
        // Spawn aura
        if (_auraPrefab != null)
        {
            _activeAura = Instantiate(_auraPrefab, transform.position, Quaternion.identity);
            DolceUltimateAura auraComponent = _activeAura.GetComponent<DolceUltimateAura>();
            if (auraComponent != null)
            {
                auraComponent.Initialize(transform, _duration);
            }
        }
        
        // Optional sprite override
        if (_ultimatePlayerSprite != null && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _ultimatePlayerSprite;
            _spriteOverrideActive = true;
        }
        
        // Wait for ultimate duration
        yield return new WaitForSeconds(_duration);
        
        // End ultimate
        yield return StartCoroutine(EndUltimate());
    }

    private IEnumerator EndUltimate()
    {
        // Restore speed
        _movement.SetSpeed(_originalSpeed);
        
        // Make player visible and vulnerable again
        SetPlayerVisibility(true);
        SetPlayerInvulnerability(false);
        
        // Restore original sprite if needed
        if (_spriteOverrideActive && _restoreSpriteOnEnd && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _originalPlayerSprite;
            _spriteOverrideActive = false;
        }
        
        // Reset ultimate charge
        if (_ultimateCharge != null)
        {
            _ultimateCharge.ResetCharge();
        }
        
        _isUltimateActive = false;
        
        // Yield to complete the coroutine
        yield return null;
    }

    private void SetPlayerVisibility(bool visible)
    {
        if (_playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.enabled = visible;
        }
        
        // Also disable other sprite renderers in children (like weapons)
        SpriteRenderer[] childRenderers = GetComponentsInChildren<SpriteRenderer>();
        foreach (SpriteRenderer renderer in childRenderers)
        {
            renderer.enabled = visible;
        }
    }

    private void SetPlayerInvulnerability(bool invulnerable)
    {
        if (_healthController != null)
        {
            // You might want to add an invulnerability flag to HealthController
            // For now, we'll disable the collider
            if (_playerCollider != null)
            {
                _playerCollider.enabled = !invulnerable;
            }
        }
    }

    public bool IsUltimateActive()
    {
        return _isUltimateActive;
    }
}