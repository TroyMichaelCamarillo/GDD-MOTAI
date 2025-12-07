using System.Collections;
using UnityEngine;

public class SanPabloUltimate : MonoBehaviour
{
    [Header("Ultimate Settings")]
    [SerializeField] private float _duration = 7f;
    [SerializeField] private float _buffedFireRate = 4f; // rps
    [SerializeField] private float _reducedReloadDuration = 0.5f; // reduced reload
    [SerializeField] private float _movementSpeedMultiplier = 1.3f;
    [SerializeField] private int _healPerSecond = 5;
    [Header("Ultimate Player Sprite Override")]
    [SerializeField] private Sprite _ultimatePlayerSprite; // if set, replaces character sprite for duration
    [SerializeField] private bool _restoreSpriteOnEnd = true;
    [SerializeField, Range(0f, 60f)] private float _ultimateSpriteDuration = 0f; // 0 = lasts full ultimate duration
    
    [SerializeField] private AudioSource _audioSource; // Reference to the audio source
    [SerializeField] private AudioClip _ultimateActivationClip; // New serialized audio clip for ultimate activation
    private SpriteRenderer _playerSpriteRenderer;
    private Sprite _originalPlayerSprite;
    private bool _spriteOverrideActive = false;

    private PlayerShoot _playerShoot;
    private MovementBase _movement;
    private UltimateCharge _ultimateCharge;

    // store originals
    private float _originalFireRate;
    private float _originalReloadDuration;
    private float _originalSpeed;

    private bool _isActive = false;

    private void Awake()
    {
        _playerShoot = GetComponent<PlayerShoot>();
        _movement = GetComponent<MovementBase>();
        _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        _playerSpriteRenderer = GetComponent<SpriteRenderer>();
        if (_playerSpriteRenderer == null)
        {
            _playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        if (_playerSpriteRenderer != null)
        {
            _originalPlayerSprite = _playerSpriteRenderer.sprite;
        }

        if (_playerShoot == null)
            Debug.LogError("SanPabloUltimate: PlayerShoot not found on GameObject.");
        if (_movement == null)
            Debug.LogError("SanPabloUltimate: MovementBase not found on GameObject.");
        if (_ultimateCharge == null)
            Debug.LogError("SanPabloUltimate: UltimateCharge not found in scene.");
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
        if (_audioSource != null && _ultimateActivationClip != null)
        {
            _audioSource.PlayOneShot(_ultimateActivationClip);
        }

        // store originals
        _originalFireRate = _playerShoot.GetFireRate();
        _originalReloadDuration = 2f; // default fallback
        _originalSpeed = _movement.GetSpeed();

        // Try to fetch reload duration via reflection if not available as getter
        var reloadMethod = typeof(PlayerShoot).GetMethod("GetReloadDuration");
        if (reloadMethod != null)
        {
            _originalReloadDuration = (float)reloadMethod.Invoke(_playerShoot, null);
        }

        // Apply buffs
        _playerShoot.SetFireRate((int)_buffedFireRate); // note: SetFireRate expects float in PlayerShoot but uses float; cast safe
        // Use reflection to set reload duration if setter exists
        var setReload = typeof(PlayerShoot).GetMethod("SetReloadDuration");
        if (setReload != null)
        {
            setReload.Invoke(_playerShoot, new object[] { _reducedReloadDuration });
        }
        _movement.SetSpeed(_originalSpeed * _movementSpeedMultiplier);

        // Swap player sprite (no overlay object)
        if (_ultimatePlayerSprite != null && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _ultimatePlayerSprite;
            _spriteOverrideActive = true;
        }

        // Heal over time during ultimate
        float elapsed = 0f;
        while (elapsed < _duration)
        {
            HealthController hc = GetComponent<HealthController>();
            if (hc != null)
            {
                hc.AddHealth(_healPerSecond);
            }

            // Revert sprite early if a duration was specified and reached
            if (_spriteOverrideActive && _ultimateSpriteDuration > 0f && elapsed >= _ultimateSpriteDuration)
            {
                if (_playerSpriteRenderer != null)
                {
                    _playerSpriteRenderer.sprite = _originalPlayerSprite;
                }
                _spriteOverrideActive = false;
            }

            yield return new WaitForSeconds(1f);
            elapsed += 1f;
        }

        // Revert
        _playerShoot.SetFireRate(_originalFireRate);
        if (setReload != null)
        {
            setReload.Invoke(_playerShoot, new object[] { _originalReloadDuration });
        }
        _movement.SetSpeed(_originalSpeed);

        if (_restoreSpriteOnEnd && _spriteOverrideActive && _ultimatePlayerSprite != null && _playerSpriteRenderer != null)
        {
            _playerSpriteRenderer.sprite = _originalPlayerSprite;
        }
        _spriteOverrideActive = false;

        _ultimateCharge?.ResetCharge();
        _isActive = false;
    }
}
