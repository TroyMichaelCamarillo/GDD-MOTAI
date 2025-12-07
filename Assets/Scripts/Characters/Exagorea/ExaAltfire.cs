using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class ExaAltfire : MonoBehaviour
{
    [Header("Ability Settings")]
    [SerializeField] private float _cooldownTime = 8f;
    [SerializeField] private float _abilityDuration = 3f;
    [SerializeField] private float _speedMultiplier = 1.5f;
    
    [Header("Visual Effects")]
    [SerializeField] private Sprite _abilitySprite;
    [SerializeField] private Color _abilityColor = Color.cyan;
    [SerializeField] private bool _restoreOriginalSprite = true;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _abilityActivateSound;
    [SerializeField] private AudioSource _audioSource;
    
    [Header("References")]
    [SerializeField] private SpriteRenderer _characterSpriteRenderer;
    [SerializeField] private HealthController _healthController;
    [SerializeField] private MovementBase _movementBase;

    private bool isOnCooldown = false;
    private bool isAbilityActive = false;
    
    // Store original values to restore later
    private Sprite _originalSprite;
    private Color _originalColor;
    private float _originalSpeed;

    // Invulnerability flag
    private bool _isInvulnerable = false;

    private void Awake()
    {
        // Auto-get references if not set in inspector
        if (_characterSpriteRenderer == null)
            _characterSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
            
        if (_healthController == null)
            _healthController = GetComponent<HealthController>();
            
        if (_movementBase == null)
            _movementBase = GetComponent<MovementBase>();

        // Auto-get AudioSource if not set
        if (_audioSource == null)
            _audioSource = GetComponent<AudioSource>();

        // Store original values
        if (_characterSpriteRenderer != null)
        {
            _originalSprite = _characterSpriteRenderer.sprite;
            _originalColor = _characterSpriteRenderer.color;
        }
        
        if (_movementBase != null)
        {
            _originalSpeed = _movementBase.GetSpeed();
        }
    }

    private void OnAltFire(InputValue inputValue)
    {
        // Only trigger on button press and if not on cooldown
        if (inputValue.isPressed && !isOnCooldown && !isAbilityActive)
        {
            StartCoroutine(ActivateAbility());
        }
    }

    private IEnumerator ActivateAbility()
    {
        isOnCooldown = true;
        isAbilityActive = true;

        // Play activation sound
        PlayActivationSound();

        // Apply ability effects
        ApplyAbilityEffects();

        // Wait for ability duration
        yield return new WaitForSeconds(_abilityDuration);

        // Remove ability effects
        RemoveAbilityEffects();
        
        isAbilityActive = false;

        // Start cooldown
        yield return new WaitForSeconds(_cooldownTime - _abilityDuration);
        isOnCooldown = false;
    }

    private void ApplyAbilityEffects()
    {
        // Set invulnerability flag
        _isInvulnerable = true;

        // Increase movement speed
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_originalSpeed * _speedMultiplier);
        }

        // Change sprite and color
        if (_characterSpriteRenderer != null)
        {
            if (_abilitySprite != null)
            {
                _characterSpriteRenderer.sprite = _abilitySprite;
            }
            _characterSpriteRenderer.color = _abilityColor;
        }
    }

    private void RemoveAbilityEffects()
    {
        // Remove invulnerability
        _isInvulnerable = false;

        // Restore original speed
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_originalSpeed);
        }

        // Restore original sprite and color
        if (_characterSpriteRenderer != null && _restoreOriginalSprite)
        {
            _characterSpriteRenderer.sprite = _originalSprite;
            _characterSpriteRenderer.color = _originalColor;
        }
    }

    private void PlayActivationSound()
    {
        if (_abilityActivateSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_abilityActivateSound);
        }
        else if (_abilityActivateSound != null)
        {
            // Fallback: create a temporary AudioSource if none is assigned
            AudioSource.PlayClipAtPoint(_abilityActivateSound, transform.position);
        }
    }

    // Public method for other components to check invulnerability
    public bool IsInvulnerable()
    {
        return _isInvulnerable;
    }

    // Public methods for external access
    public bool IsAbilityActive()
    {
        return isAbilityActive;
    }

    public bool IsOnCooldown()
    {
        return isOnCooldown;
    }

    public float GetCooldownProgress()
    {
        return isOnCooldown ? 1f : 0f;
    }
}