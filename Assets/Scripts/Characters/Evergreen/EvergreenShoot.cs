using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class EvergreenShoot : MonoBehaviour
{
    [Header("Projectile")]
    [SerializeField] private GameObject _ProjectilePrefab;
    [SerializeField] private float _bulletSpeed = 10f;
    [SerializeField] private float _damage;

    [Header("Weapon / Muzzle")]
    [SerializeField] private Transform _rifleTransform;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private Transform _rifleTransformSerialized;
    [SerializeField] private SpriteRenderer _childSpriteRendererSerialized;

    [Header("Fire Rate (shots per second)")]
    [SerializeField] private float _fireRate = 5f;

    [Header("Shotgun Spread")]
    [SerializeField] private float _spread = 30f; // Angle in degrees for the cone pattern

    [Header("Audio")]
    [SerializeField] private AudioClip _fireSound;
    [SerializeField] private AudioSource _audioSource;

    [Header("Visual Settings")]
    [SerializeField] private float _stackOffset = 0.05f; // Vertical offset between stacked shurikens
    [SerializeField] private float _scaleMultiplier = 1.2f; // How much each duplicate scales up

    private bool _fireContinuously;
    private float _nextFireTime = 0f;
    private bool _canShoot = true;
    private int _storedShots = 0; // Tracks how many extra shots are stored (0-4, giving 1-9 projectiles)
    private float _lastFireTime = 0f;
    private Color _originalRifleColor;

    // Visual cue: List of duplicated shuriken objects
    private List<GameObject> _duplicatedShurikens = new List<GameObject>();

    private void Awake()
    {
        // Audio setup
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

        // Rifle transform setup
        if (_rifleTransformSerialized != null)
        {
            _rifleTransform = _rifleTransformSerialized;
        }

        if (_rifleTransform == null)
        {
            Transform t = transform.Find("Shuriken");
            if (t != null)
                _rifleTransform = t;
        }

        // Store original color for potential visual effects
        if (_rifleTransform != null)
        {
            SpriteRenderer rifleRenderer = _rifleTransform.GetComponent<SpriteRenderer>();
            if (rifleRenderer != null)
            {
                _originalRifleColor = rifleRenderer.color;
            }
        }

        if (_fireRate <= 0f)
            _fireRate = 1f;

        // Reset shuriken visuals
        ResetShurikenVisuals();
    }

    private void Update()
    {
        // Check if we should add stored shots (if enough time has passed since last shot)
        if (!_fireContinuously && Time.time - _lastFireTime > (1f / _fireRate) && _storedShots < 4)
        {
            _storedShots++;
            UpdateShurikenVisuals();
            _lastFireTime = Time.time; // Reset timer
        }

        // Handle continuous firing
        if (_fireContinuously && _canShoot)
        {
            if (Time.time >= _nextFireTime)
            {
                FireShotgunBurst();
                _nextFireTime = Time.time + (1f / _fireRate);
            }
        }

        // Update all shuriken rotations to aim at cursor
        UpdateShurikenAim();
    }

    private void UpdateShurikenAim()
    {
        // Get mouse position in world coordinates
        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mousePosition.z = 0f;

        // Calculate direction to mouse for all shurikens
        if (_rifleTransform != null)
        {
            Vector2 direction = (mousePosition - _rifleTransform.position).normalized;
            
            // Rotate main shuriken
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            _rifleTransform.rotation = Quaternion.Euler(0f, 0f, angle);

            // Rotate all duplicated shurikens to match
            foreach (GameObject shuriken in _duplicatedShurikens)
            {
                if (shuriken != null)
                {
                    shuriken.transform.rotation = _rifleTransform.rotation;
                }
            }
        }
    }

    private void ResetShurikenVisuals()
    {
        // Clear all duplicated shurikens
        foreach (GameObject shuriken in _duplicatedShurikens)
        {
            if (shuriken != null)
                Destroy(shuriken);
        }
        _duplicatedShurikens.Clear();

        // Reset main shuriken to original scale and position
        if (_rifleTransform != null)
        {
            _rifleTransform.localScale = Vector3.one;
            _rifleTransform.localPosition = new Vector3(0.116f, -0.386f, -2.74f); // Reset to original position
        }
    }

    private void UpdateShurikenVisuals()
    {
        // Clear existing duplicates
        ResetShurikenVisuals();

        // Calculate total projectiles for next shot
        int totalProjectiles = 1 + (_storedShots * 2);
        
        // Create stacked shurikens for visual cue
        if (_rifleTransform != null && totalProjectiles > 1)
        {
            // Get the base position and rotation from the main shuriken
            Vector3 basePosition = _rifleTransform.localPosition;
            Quaternion baseRotation = _rifleTransform.localRotation;

            for (int i = 0; i < totalProjectiles - 1; i++)
            {
                GameObject duplicatedShuriken = Instantiate(_rifleTransform.gameObject, _rifleTransform.parent);
                
                // Remove any components we don't want on the duplicates
                EvergreenShoot duplicateShoot = duplicatedShuriken.GetComponent<EvergreenShoot>();
                if (duplicateShoot != null) Destroy(duplicateShoot);
                
                Rigidbody2D duplicateRb = duplicatedShuriken.GetComponent<Rigidbody2D>();
                if (duplicateRb != null) Destroy(duplicateRb);
                
                BoxCollider2D duplicateCollider = duplicatedShuriken.GetComponent<BoxCollider2D>();
                if (duplicateCollider != null) Destroy(duplicateCollider);

                // Position the duplicate with stacking offset
                // Stack them vertically with increasing scale
                float verticalOffset = (i + 1) * _stackOffset;
                float scale = 1f + ((i + 1) * (_scaleMultiplier - 1f));
                
                duplicatedShuriken.transform.localPosition = new Vector3(
                    basePosition.x,
                    basePosition.y + verticalOffset,
                    basePosition.z - (i + 1) * 0.01f // Slight Z offset for layering
                );
                
                duplicatedShuriken.transform.localScale = Vector3.one * scale;
                duplicatedShuriken.transform.localRotation = baseRotation;

                // Make it slightly transparent to distinguish from main shuriken
                SpriteRenderer sr = duplicatedShuriken.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    Color transparentColor = sr.color;
                    transparentColor.a = 0.8f - (i * 0.1f); // Slightly more transparent for higher stacked ones
                    sr.color = transparentColor;
                    
                    // Set sorting order so higher stacked ones appear behind
                    sr.sortingOrder = _rifleTransform.GetComponent<SpriteRenderer>().sortingOrder - (i + 1);
                }

                _duplicatedShurikens.Add(duplicatedShuriken);
            }
        }
    }

    private void FireShotgunBurst()
    {
        // Play fire sound
        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_fireSound);
        }

        // Calculate how many projectiles to fire
        int projectilesToFire = 1 + (_storedShots * 2);
        
        // Get fire direction from the main shuriken's aim
        Vector2 baseFireDir = GetFireDirection();
        
        // Fire the projectiles
        if (projectilesToFire == 1)
        {
            // Single projectile
            FireSingleProjectile(baseFireDir);
        }
        else
        {
            // Multiple projectiles in a cone pattern
            float angleStep = _spread / (projectilesToFire - 1);
            float startAngle = -_spread / 2f;
            
            for (int i = 0; i < projectilesToFire; i++)
            {
                float currentAngle = startAngle + (angleStep * i);
                Vector2 fireDir = RotateVector(baseFireDir, currentAngle);
                FireSingleProjectile(fireDir);
            }
        }

        // Reset stored shots after firing
        _storedShots = 0;
        ResetShurikenVisuals();
        _lastFireTime = Time.time;
    }

    private void FireSingleProjectile(Vector2 fireDirection)
    {
        Transform spawnFrom = _firePoint != null ? _firePoint : (_rifleTransform != null ? _rifleTransform : transform);
        GameObject bullet = Instantiate(_ProjectilePrefab, spawnFrom.position, Quaternion.identity);
        Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();

        if (rb == null)
        {
            Debug.LogWarning("[EvergreenShoot] Projectile prefab missing Rigidbody2D.");
            return;
        }

        // Set velocity
        fireDirection = fireDirection.normalized;
        rb.linearVelocity = fireDirection * _bulletSpeed;
        
        // Rotate projectile to face movement direction
        float angle = Mathf.Atan2(fireDirection.y, fireDirection.x) * Mathf.Rad2Deg;
        bullet.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Notify ultimate charge systems
        var ult = GetComponent<UltimateCharge>();
        if (ult == null)
        {
            ult = GetComponentInParent<UltimateCharge>();
        }
        if (ult != null)
        {
            ult.AddChargeFromDamageDealt(1f);
        }
    }

    private Vector2 GetFireDirection()
    {
        if (_rifleTransform != null)
            return _rifleTransform.right;
        else
            return transform.up;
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

    private void OnFire(InputValue inputValue)
    {
        bool pressed = inputValue.isPressed;

        if (pressed && _canShoot)
        {
            _fireContinuously = true;
            if (Time.time >= _nextFireTime)
            {
                FireShotgunBurst();
                _nextFireTime = Time.time + (1f / _fireRate);
            }
        }
        else
        {
            _fireContinuously = false;
        }
    }

    public void SetCanShoot(bool canShoot)
    {
        _canShoot = canShoot;
        if (!canShoot)
        {
            _fireContinuously = false;
        }
    }
    
    // Accessor methods
    public float GetDamage() => _damage;
    public void SetDamage(float damage) => _damage = damage;

    public float GetFireRate() => _fireRate;
    public void SetFireRate(float rate) => _fireRate = rate;

    public float GetBulletSpeed() => _bulletSpeed;
    public void SetBulletSpeed(float speed) => _bulletSpeed = speed;

    public float GetSpread() => _spread;
    public void SetSpread(float spread) => _spread = spread;

    public GameObject GetProjectilePrefab() => _ProjectilePrefab;
    public void SetProjectilePrefab(GameObject prefab) => _ProjectilePrefab = prefab;

    public int GetStoredShots() => _storedShots;

    // Clean up duplicates when destroyed
    private void OnDestroy()
    {
        ResetShurikenVisuals();
    }
}