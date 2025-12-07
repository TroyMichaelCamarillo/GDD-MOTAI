using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAoe : MonoBehaviour
{
    [Header("Beam Settings")]
    [SerializeField] private GameObject _beamPrefab;
    [SerializeField] private float _beamLength = 10f;
    [SerializeField] private float _beamWidth = 1f;
    [SerializeField] private LayerMask _enemyLayerMask;
    
    [Header("Damage Settings")]
    [SerializeField] private float _damagePerTick = 5f;
    [SerializeField] private float _damageTickInterval = 0.5f;
    
    [Header("Ammo Management")]
    [SerializeField] private int _maxAmmo = 100;
    [SerializeField] private float _ammoDrainPerSecond = 20f; // Changed to float for more precise draining
    [SerializeField] private float _reloadDuration = 2f;
    
    [Header("Fire Point")]
    [SerializeField] private Transform _firePoint;
    
    [Header("Audio")]
    [SerializeField] private AudioClip _beamActiveSound;
    [SerializeField] private AudioClip _beamDamagingSound;
    [SerializeField] private AudioSource _audioSource;
    
    // Private variables
    private GameObject _currentBeam;
    private bool _isFiring = false;
    private bool _isReloading = false;
    private float _currentAmmo; // Changed to float for precise ammo tracking
    private float _nextDamageTickTime = 0f;
    private float _ammoDrainAccumulator = 0f; // Accumulates fractional ammo drain
    private List<HealthController> _enemiesInBeam = new List<HealthController>();
    
    // Store original values for restoration
    private float _originalDamageTickInterval;
    
    // Properties for external access
    public int CurrentAmmo => Mathf.FloorToInt(_currentAmmo);
    public int MaxAmmo => _maxAmmo;
    public bool IsFiring => _isFiring;
    public bool IsReloading => _isReloading;

    private void Awake()
    {
        // Initialize audio source if not set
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
        
        // Find fire point if not set
        if (_firePoint == null)
        {
            // Try to find fire point in children (similar to PlayerShoot)
            _firePoint = transform.Find("FirePoint");
            if (_firePoint == null)
            {
                foreach (Transform child in transform)
                {
                    if (child.name.ToLower().Contains("fire"))
                    {
                        _firePoint = child;
                        break;
                    }
                }
            }
            
            // Fallback to player position
            if (_firePoint == null)
            {
                _firePoint = transform;
            }
        }
        
        _currentAmmo = _maxAmmo;
        _originalDamageTickInterval = _damageTickInterval;
    }

    private void Update()
    {
        if (_isFiring && _currentBeam != null)
        {
            // Update beam position and rotation to point from FirePoint towards cursor
            UpdateBeamPositionAndRotation();
            
            // Apply damage to enemies in beam at intervals
            if (Time.time >= _nextDamageTickTime)
            {
                ApplyDamageToEnemiesInBeam();
                _nextDamageTickTime = Time.time + _damageTickInterval;
            }
            
            // Drain ammo over time
            DrainAmmo();
        }
    }

    private void UpdateBeamPositionAndRotation()
    {
        if (_currentBeam == null || _firePoint == null) return;
        
        // Get mouse position in world coordinates
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePosition.z = 0;
        
        // Calculate direction from fire point to mouse
        Vector3 direction = (mousePosition - _firePoint.position).normalized;
        
        // Position beam at fire point
        _currentBeam.transform.position = _firePoint.position;
        
        // Rotate beam to face towards mouse
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        _currentBeam.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        
        // Scale beam to desired length (adjust based on your prefab's base size)
        // Assuming the beam prefab has a base length of 1 unit
        _currentBeam.transform.localScale = new Vector3(_beamLength, _beamWidth, 1f);
    }

    private void ApplyDamageToEnemiesInBeam()
    {
        if (_currentBeam == null) return;
        
        // Clear previous list and find new enemies in beam
        _enemiesInBeam.Clear();
        
        // Use the beam's collider or calculate overlap area
        Collider2D beamCollider = _currentBeam.GetComponent<Collider2D>();
        if (beamCollider != null)
        {
            // Use the beam's collider to detect enemies
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(_enemyLayerMask);
            Collider2D[] results = new Collider2D[20];
            int numEnemies = beamCollider.Overlap(filter, results);

            bool isDamagingEnemies = false;
            
            for (int i = 0; i < numEnemies; i++)
            {
                HealthController healthController = results[i].GetComponent<HealthController>();
                if (healthController != null && !_enemiesInBeam.Contains(healthController))
                {
                    _enemiesInBeam.Add(healthController);
                    healthController.TakeDamage(_damagePerTick);
                    isDamagingEnemies = true;
                    
                    // Notify ultimate charge system
                    NotifyUltimateCharge(_damagePerTick);
                }
            }
            
            // Update audio based on whether we're damaging enemies
            UpdateDamageAudio(isDamagingEnemies);
        }
        else
        {
            // Fallback: use circle cast or box cast in the beam direction
            Vector3 beamDirection = _currentBeam.transform.right; // Beam points along local x-axis
            RaycastHit2D[] hits = Physics2D.BoxCastAll(
                _firePoint.position,
                new Vector2(_beamWidth, _beamWidth),
                _currentBeam.transform.eulerAngles.z,
                beamDirection,
                _beamLength,
                _enemyLayerMask
            );

            bool isDamagingEnemies = false;
            
            foreach (RaycastHit2D hit in hits)
            {
                HealthController healthController = hit.collider.GetComponent<HealthController>();
                if (healthController != null && !_enemiesInBeam.Contains(healthController))
                {
                    _enemiesInBeam.Add(healthController);
                    healthController.TakeDamage(_damagePerTick);
                    isDamagingEnemies = true;
                    
                    // Notify ultimate charge system
                    NotifyUltimateCharge(_damagePerTick);
                }
            }
            
            UpdateDamageAudio(isDamagingEnemies);
        }
    }

    private void DrainAmmo()
    {
        // Calculate ammo drain for this frame
        float ammoDrainThisFrame = _ammoDrainPerSecond * Time.deltaTime;
        _currentAmmo -= ammoDrainThisFrame;
        
        // Use an accumulator to handle integer ammo properly
        _ammoDrainAccumulator += ammoDrainThisFrame;
        
        // If we've accumulated at least 1 ammo point, subtract it
        if (_ammoDrainAccumulator >= 1f)
        {
            int drainAmount = Mathf.FloorToInt(_ammoDrainAccumulator);
            _currentAmmo -= drainAmount;
            _ammoDrainAccumulator -= drainAmount;
        }
        
        if (_currentAmmo <= 0)
        {
            _currentAmmo = 0;
            StopBeam(); // Auto-stop when out of ammo
        }
    }

    private void UpdateDamageAudio(bool isDamaging)
    {
        if (_audioSource == null) return;
        
        if (isDamaging)
        {
            // Switch to damaging sound if not already playing it
            if (_audioSource.clip != _beamDamagingSound || !_audioSource.isPlaying)
            {
                _audioSource.clip = _beamDamagingSound;
                _audioSource.loop = true;
                _audioSource.Play();
            }
        }
        else
        {
            // Switch to active beam sound if not already playing it
            if (_audioSource.clip != _beamActiveSound || !_audioSource.isPlaying)
            {
                _audioSource.clip = _beamActiveSound;
                _audioSource.loop = true;
                _audioSource.Play();
            }
        }
    }

    private void NotifyUltimateCharge(float damageAmount)
    {
        // Notify ultimate charge systems (similar to PlayerShoot)
        var ult = GetComponent<UltimateCharge>();
        if (ult == null)
        {
            ult = GetComponentInParent<UltimateCharge>();
        }
        if (ult != null)
        {
            ult.AddChargeFromDamageDealt(damageAmount);
        }
    }

    // Input System Integration
    private void OnFire(InputValue inputValue)
    {
        bool pressed = inputValue.isPressed;
        
        if (pressed && !_isFiring && !_isReloading)
        {
            if (_currentAmmo > 0)
            {
                StartBeam();
            }
            else if (!_isReloading)
            {
                StartReload();
            }
        }
        else if (!pressed && _isFiring)
        {
            StopBeam();
        }
    }

    private void OnReload(InputValue inputValue)
    {
        if (inputValue.isPressed && !_isReloading && _currentAmmo < _maxAmmo)
        {
            StartReload();
        }
    }

    private void StartBeam()
    {
        if (_isFiring) return;
        
        _isFiring = true;
        
        // Create beam at fire point
        _currentBeam = Instantiate(_beamPrefab, _firePoint.position, Quaternion.identity);
        
        // Set initial beam properties
        UpdateBeamPositionAndRotation();
        
        // Start beam audio
        if (_audioSource != null && _beamActiveSound != null)
        {
            _audioSource.clip = _beamActiveSound;
            _audioSource.loop = true;
            _audioSource.Play();
        }
        
        _nextDamageTickTime = Time.time + _damageTickInterval;
        _ammoDrainAccumulator = 0f; // Reset accumulator when starting beam
    }

    public void StopBeam()
    {
        if (!_isFiring) return;
        
        _isFiring = false;
        
        // Destroy beam
        if (_currentBeam != null)
        {
            Destroy(_currentBeam);
            _currentBeam = null;
        }
        
        // Clear enemy list
        _enemiesInBeam.Clear();
        
        // Stop audio
        if (_audioSource != null)
        {
            _audioSource.Stop();
        }
    }
    
    private void StartReload()
    {
        if (!_isReloading)
        {
            StartCoroutine(ReloadCoroutine());
        }
    }

    private IEnumerator ReloadCoroutine()
    {
        _isReloading = true;
        StopBeam(); // Ensure beam stops when reloading

        yield return new WaitForSeconds(_reloadDuration);

        _currentAmmo = _maxAmmo;
        _isReloading = false;
    }

    // Public methods for external access
    public void SetCanShoot(bool canShoot)
    {
        if (!canShoot)
        {
            StopBeam();
        }
    }
    
    // New methods for ultimate system to modify damage tick interval
    public float GetDamageTickInterval()
    {
        return _damageTickInterval;
    }
    
    public void SetDamageTickInterval(float interval)
    {
        _damageTickInterval = interval;
    }
    
    public float GetOriginalDamageTickInterval()
    {
        return _originalDamageTickInterval;
    }
    
    public void ResetDamageTickInterval()
    {
        _damageTickInterval = _originalDamageTickInterval;
    }
    
    public void RefillAmmo() => _currentAmmo = _maxAmmo;
    
    public void AddAmmo(int amount) => _currentAmmo = Mathf.Min(_currentAmmo + amount, _maxAmmo);
    
    public void SetAmmoDrainRate(float drainPerSecond) => _ammoDrainPerSecond = drainPerSecond;
    
    public void SetDamagePerTick(float damage) => _damagePerTick = damage;
    
    public void SetTickInterval(float interval) => _damageTickInterval = interval;
    
    public void SetBeamLength(float length) => _beamLength = length;
    
    public void SetBeamWidth(float width) => _beamWidth = width;

    // Visual debugging in Scene view
    private void OnDrawGizmosSelected()
    {
        if (_isFiring && _currentBeam != null && _firePoint != null)
        {
            Gizmos.color = Color.red;
            Vector3 beamEnd = _firePoint.position + _currentBeam.transform.right * _beamLength;
            Gizmos.DrawLine(_firePoint.position, beamEnd);
            Gizmos.DrawWireSphere(beamEnd, _beamWidth * 0.5f);
        }
    }
}