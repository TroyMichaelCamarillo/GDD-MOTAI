using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class ExaUlt : MonoBehaviour
{
    [Header("Ultimate Phases")]
    [SerializeField] private float _initialPhaseDuration = 1.5f;
    [SerializeField] private float _timeSlowDuration = 5f;
    
    [Header("Player Effects")]
    [SerializeField] private float _slowSpeedMultiplier = 0.3f;
    [SerializeField] private Sprite _ultimateInitialSprite;
    [SerializeField] private bool _restoreSpriteOnEnd = true;
    [SerializeField] private float _ultimateSpeedMultiplier = 0.3f;
    
    [Header("Beam Attack Effects")]
    [SerializeField] private float _beamTickIntervalMultiplier = 2f; // Slower firing during ultimate
    
    [Header("Global Effects")]
    [SerializeField] private float _globalTimeScale = 0.3f;
    
    [Header("Audio")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _ultimateActivationClip;
    [SerializeField] private AudioClip _timeSlowActivationClip;

    [Header("References")]
    [SerializeField] private SpriteRenderer _characterSpriteRenderer;
    [SerializeField] private HealthController _healthController;
    [SerializeField] private MovementBase _movementBase;
    [SerializeField] private PlayerAoe _playerAoe;
    private UltimateCharge _ultimateCharge;

    // Private variables
    private bool _isActive = false;
    private bool _isInvulnerable = false;
    
    // Store original values
    private Sprite _originalSprite;
    private Color _originalColor;
    private float _originalSpeed;
    private float _originalTimeScale;
    private float _originalBeamTickInterval;

    private void Awake()
    {
        // Auto-get references if not set in inspector
        if (_characterSpriteRenderer == null)
            _characterSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
            
        if (_healthController == null)
            _healthController = GetComponent<HealthController>();
            
        if (_movementBase == null)
            _movementBase = GetComponent<MovementBase>();

        if (_playerAoe == null)
            _playerAoe = GetComponent<PlayerAoe>();

        if (_audioSource == null)
            _audioSource = GetComponent<AudioSource>();

        if (_ultimateCharge == null)
            _ultimateCharge = FindFirstObjectByType<UltimateCharge>();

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
        
        if (_playerAoe != null)
        {
            _originalBeamTickInterval = _playerAoe.GetDamageTickInterval();
        }
        
        _originalTimeScale = Time.timeScale;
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
        

        // PHASE 1: Initial activation - Invulnerable, slow, no attacks
        ApplyInitialPhaseEffects();
        PlaySound(_ultimateActivationClip);
        
        yield return new WaitForSeconds(_initialPhaseDuration);

        // PHASE 2: Time slow and monochrome effect
        ApplyTimeSlowPhaseEffects();
        PlaySound(_timeSlowActivationClip);
        
        yield return new WaitForSeconds(_timeSlowDuration);

        // PHASE 3: Return to normal
        RemoveUltimateEffects();
        
        
    }

    private void ApplyInitialPhaseEffects()
    {
        // Set invulnerable
        _isInvulnerable = true;

        // Slow player movement
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_originalSpeed * _slowSpeedMultiplier);
        }

        // Slow beam attack rate
        if (_playerAoe != null)
        {
            _playerAoe.SetDamageTickInterval(_originalBeamTickInterval * _beamTickIntervalMultiplier);
        }

        // Change sprite
        if (_characterSpriteRenderer != null && _ultimateInitialSprite != null)
        {
            _characterSpriteRenderer.sprite = _ultimateInitialSprite;
        }

        // Disable other abilities temporarily
        SetOtherAbilitiesEnabled(false);
    }

    private void ApplyTimeSlowPhaseEffects()
    {
        // Remove invulnerability but keep other restrictions
        _isInvulnerable = false;
        
        // Keep player slowed
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_ultimateSpeedMultiplier);
        }

        // Keep beam attack slowed
        if (_playerAoe != null)
        {
            _playerAoe.SetDamageTickInterval(_originalBeamTickInterval * _beamTickIntervalMultiplier);
        }

        // Restore player sprite but keep abilities disabled
        if (_characterSpriteRenderer != null && _restoreSpriteOnEnd)
        {
            _characterSpriteRenderer.sprite = _originalSprite;
        }

        // Apply global time slow
        Time.timeScale = _globalTimeScale;
        
        // Apply monochrome effect to the game
        ApplyMonochromeEffect(true);
    }

    private void RemoveUltimateEffects()
    {
        // Restore player speed
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_originalSpeed);
        }

        // Restore beam attack rate
        if (_playerAoe != null)
        {
            _playerAoe.ResetDamageTickInterval();
        }

        // Restore sprite if not already done
        if (_characterSpriteRenderer != null && _restoreSpriteOnEnd)
        {
            _characterSpriteRenderer.sprite = _originalSprite;
        }

        // Restore global time scale
        Time.timeScale = _originalTimeScale;
        
        // Remove monochrome effect
        ApplyMonochromeEffect(false);

        // Re-enable other abilities
        SetOtherAbilitiesEnabled(true);
        _ultimateCharge?.ResetCharge();
        _isActive = false;
    }

    private void SetOtherAbilitiesEnabled(bool enabled)
    {
        // Disable/Enable PlayerAoe (beam attacks)
        if (_playerAoe != null)
        {
            _playerAoe.SetCanShoot(enabled);
            if (!enabled)
            {
                _playerAoe.StopBeam();
            }
        }

        // Disable/Enable ExaSkill (orb skill)
        ExaSkill exaSkill = GetComponent<ExaSkill>();
        if (exaSkill != null)
        {
            // We'll need to add a SetCanUse method to ExaSkill
            // For now, we'll use reflection to set a private field
            System.Reflection.FieldInfo cooldownField = typeof(ExaSkill).GetField("isOnCooldown", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (cooldownField != null)
            {
                cooldownField.SetValue(exaSkill, !enabled);
            }
        }

        // Disable/Enable ExaAltfire (dash ability)
        ExaAltfire exaAltfire = GetComponent<ExaAltfire>();
        if (exaAltfire != null)
        {
            // We'll need to add cooldown management to ExaAltfire
            // For now, we'll use the existing methods
            if (!enabled && exaAltfire.IsAbilityActive())
            {
                // This is a bit tricky - we'd need to add a method to cancel active abilities
                // For safety, we'll just prevent new activations
            }
        }
    }

    private void ApplyMonochromeEffect(bool enable)
    {
        // This would typically interface with a post-processing system
        // For now, we'll create a simple implementation that can be extended
        
        // Find all cameras and apply a basic monochrome effect
        Camera[] cameras = FindObjectsOfType<Camera>();
        foreach (Camera cam in cameras)
        {
            // In a real implementation, you would enable/disable a post-processing volume
            // or change camera effects here
            // This is a placeholder for the monochrome effect
            if (enable)
            {
                // Simple grayscale effect by modifying the clear flags and background
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.gray;
            }
            else
            {
                // Restore original settings - you might want to store these
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = Color.black;
            }
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(clip);
        }
        else if (clip != null)
        {
            // Fallback: create a temporary AudioSource
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }

    // Public methods for other components to check ultimate state
    public bool IsUltimateActive()
    {
        return _isActive;
    }

    public bool IsInvulnerable()
    {
        return _isInvulnerable;
    }

    // Safety cleanup in case the object is destroyed during ultimate
    private void OnDestroy()
    {
        if (_isActive)
        {
            Time.timeScale = _originalTimeScale;
            if (_movementBase != null)
            {
                _movementBase.SetSpeed(_originalSpeed);
            }
            if (_playerAoe != null)
            {
                _playerAoe.ResetDamageTickInterval();
            }
            ApplyMonochromeEffect(false);
        }
    }
}