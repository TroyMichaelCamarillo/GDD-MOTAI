using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class ColdShotSniper : MonoBehaviour
{
    [Header("Sniper Stats")]
    [SerializeField, Min(1)] private int _magSize = 7;
    [SerializeField, Min(0)] private int _damage = 12;
    [SerializeField, Min(0f)] private float _fireRate = 1f; // shots per second
    [SerializeField, Min(0f)] private float _reloadTime = 1.8f;
    [SerializeField] private LayerMask _hitMask; // enemies + environment
    [SerializeField] private float _range = 30f;
    [SerializeField] private bool _useHitscan = true;

    [Header("Optional Future")] 
    [SerializeField, Range(1f, 3f)] private float _headshotMultiplier = 1.5f; // reserved for future headshot system

    [Header("Audio/VFX Placeholders")] 
    [SerializeField] private AudioClip _shotSfx;
    [SerializeField] private AudioClip _reloadSfx;
    [SerializeField, Range(0f,1f)] private float _sfxVolume = 1f;

    private int _currentAmmo;
    private bool _isReloading = false;
    private float _nextFireTime = 0f;
    private AudioSource _audioSource;

    [Header("Ultimate Integration (Gun Visual Swap)")]
    [Tooltip("SpriteRenderer for the default gun (if left null, first SpriteRenderer on this object will be used).")]
    [SerializeField] private SpriteRenderer _gunSpriteRenderer;
    [Tooltip("If true and no dedicated gun SpriteRenderer is found, falls back to the root object's SpriteRenderer (can swap the player body). Use ONLY if your root sprite actually IS the gun.")]
    [SerializeField] private bool _allowRootSpriteFallback = false;
    [Tooltip("Sprite shown while the beam ultimate is charging (toggle active). If null, no swap occurs.")]
    [SerializeField] private Sprite _ultimateActiveSprite;
    [Tooltip("Optional explicit normal gun sprite to restore after ultimate. If null, the starting sprite at Awake is used.")]
    [SerializeField] private Sprite _normalGunSprite;
    [Tooltip("How frequently (seconds) to poll ultimate state if no event system is wired.")]
    [SerializeField, Min(0.02f)] private float _ultPollInterval = 0.1f;
    private float _nextUltPoll = 0f;
    private ColdShotBeamUltimate _beamUlt;
    private bool _ultVisualApplied = false;
    // Internal safety: disable swapping if we can't confidently find a dedicated gun renderer
    private bool _swapDisabled = false;

    private void Awake()
    {
        _currentAmmo = _magSize;
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }
        // SAFETY: Do NOT blindly pick the root SpriteRenderer (player body) or we replace the whole character with a gun.
        // Require explicit assignment OR attempt a cautious name-based search for a child containing Gun/Weapon/Rifle.
        if (_gunSpriteRenderer == null)
        {
            TryAutoAssignGunRenderer();
        }
        if (_gunSpriteRenderer != null && _normalGunSprite == null)
        {
            _normalGunSprite = _gunSpriteRenderer.sprite; // capture initial as restoration point
        }
        _beamUlt = GetComponent<ColdShotBeamUltimate>() ?? GetComponentInParent<ColdShotBeamUltimate>();
    }

    private void TryAutoAssignGunRenderer()
    {
        var renderers = GetComponentsInChildren<SpriteRenderer>(true);
        SpriteRenderer candidate = null;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            var lower = r.name.ToLowerInvariant();
            if (lower.Contains("gun") || lower.Contains("weapon") || lower.Contains("rifle"))
            {
                candidate = r;
                break;
            }
        }
        if (candidate == null)
        {
            if (_allowRootSpriteFallback)
            {
                // Attempt to use the root SpriteRenderer even if it's the body
                var rootRenderer = GetComponent<SpriteRenderer>();
                if (rootRenderer != null)
                {
                    _gunSpriteRenderer = rootRenderer;
                    _swapDisabled = false;
                    Debug.Log("[ColdShotSniper] Using root SpriteRenderer as gun (fallback enabled). Be sure this is intended.");
                    return;
                }
            }
            // Could not find a dedicated gun renderer and fallback not allowed -> disable swapping & warn
            _swapDisabled = true;
            if (_ultimateActiveSprite != null)
            {
                Debug.LogWarning("[ColdShotSniper] No gun SpriteRenderer found (child name containing Gun/Weapon/Rifle) and fallback disabled. Enable 'Allow Root Sprite Fallback' ONLY if you want to swap the player body sprite.");
            }
        }
        else
        {
            _gunSpriteRenderer = candidate;
        }
    }

    private void OnValidate()
    {
        if (_magSize < 1) _magSize = 1;
        if (_damage < 0) _damage = 0;
        if (_fireRate < 0f) _fireRate = 0f;
        if (_reloadTime < 0f) _reloadTime = 0f;
        if (_range < 0f) _range = 0f;
        _headshotMultiplier = Mathf.Clamp(_headshotMultiplier, 1f, 3f);
    }

    private void Update()
    {
        // Ensure we lazily assign a renderer if user toggled fallback at runtime or left field None.
        EnsureRuntimeGunRenderer();
        HandleUltimateVisualSwap();
    }

    private void EnsureRuntimeGunRenderer()
    {
        // If we already have a renderer, make sure we cached its normal sprite.
        if (_gunSpriteRenderer != null)
        {
            if (_normalGunSprite == null)
            {
                _normalGunSprite = _gunSpriteRenderer.sprite;
            }
            return;
        }

        // If swapping was disabled earlier because we failed to find a gun renderer, but now the user enabled fallback, try again.
        if (_allowRootSpriteFallback)
        {
            var rootRenderer = GetComponent<SpriteRenderer>();
            if (rootRenderer != null)
            {
                _gunSpriteRenderer = rootRenderer;
                if (_normalGunSprite == null)
                {
                    _normalGunSprite = _gunSpriteRenderer.sprite;
                }
                // Re-enable swapping now that we have something concrete.
                _swapDisabled = false;
#if UNITY_EDITOR
                Debug.Log("[ColdShotSniper] Runtime root SpriteRenderer fallback assigned.");
#endif
            }
        }
    }

    private void HandleUltimateVisualSwap()
    {
        if (_swapDisabled) return; // safety abort
        if (_beamUlt == null || _gunSpriteRenderer == null || _ultimateActiveSprite == null) return;
        if (Time.time < _nextUltPoll) return; // throttle polling
        _nextUltPoll = Time.time + _ultPollInterval;

        bool charging = _beamUlt.IsCharging;
        if (charging && !_ultVisualApplied)
        {
            // Apply ultimate sprite
            _gunSpriteRenderer.sprite = _ultimateActiveSprite;
            _ultVisualApplied = true;
        }
        else if (!charging && _ultVisualApplied)
        {
            // Restore normal sprite
            if (_normalGunSprite != null)
                _gunSpriteRenderer.sprite = _normalGunSprite;
            _ultVisualApplied = false;
        }
    }

    public void OnFire(InputValue value)
    {
        if (!value.isPressed) return;
        TryFire();
    }

    public void OnReload(InputValue value)
    {
        if (!value.isPressed) return;
        if (!_isReloading && _currentAmmo < _magSize)
        {
            StartCoroutine(ReloadRoutine());
        }
    }

    private void TryFire()
    {
        if (_isReloading) return;
        if (Time.time < _nextFireTime) return;
        if (_currentAmmo <= 0)
        {
            // auto reload
            if (!_isReloading)
                StartCoroutine(ReloadRoutine());
            return;
        }

        // Stealth auto-cancel if present
        var stealth = GetComponent<ColdShotStealth>() ?? GetComponentInParent<ColdShotStealth>();
        if (stealth != null)
        {
            stealth.NotifyPrimaryFire();
        }

        _currentAmmo--;
        _nextFireTime = Time.time + 1f / Mathf.Max(_fireRate, 0.0001f);

        // Generic ultimate charge (San Pablo style component)
        var genericUlt = GetComponent<UltimateCharge>() ?? GetComponentInParent<UltimateCharge>();
        if (genericUlt != null)
        {
            genericUlt.AddChargeFromDamageDealt(1f);
        }

        // Beam ultimate no longer uses internal shot gate; relies on shared UltimateCharge component.

        if (_useHitscan)
        {
            PerformHitscan();
        }
        else
        {
            // Placeholder for projectile path (could instantiate a high-speed projectile)
            PerformHitscan();
        }

        if (_shotSfx && _audioSource)
        {
            _audioSource.PlayOneShot(_shotSfx, _sfxVolume);
        }
    }

    private void PerformHitscan()
    {
        Vector2 origin = transform.position;
        Vector2 dir = transform.right; // assume character faces +X; integrate with aim system later
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, _range, _hitMask);
        if (hit.collider)
        {
            // Apply damage if target has HealthController (reuse existing system name if available)
            var health = hit.collider.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
            }
        }
    }

    private System.Collections.IEnumerator ReloadRoutine()
    {
        _isReloading = true;
        if (_reloadSfx && _audioSource)
        {
            _audioSource.PlayOneShot(_reloadSfx, _sfxVolume);
        }
        yield return new WaitForSeconds(_reloadTime);
        _currentAmmo = _magSize;
        _isReloading = false;
    }

    // Removed old per-shot charge add settings; ultimate now gates purely on number of primary shots.

    // Public accessors for UI
    public int CurrentAmmo => _currentAmmo;
    public int MagSize => _magSize;
    public bool IsReloading => _isReloading;
}
