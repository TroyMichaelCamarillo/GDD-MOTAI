using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShoot : MonoBehaviour
{
    [Header("Projectile")]
    [SerializeField] private GameObject _ProjectilePrefab;
    [SerializeField] private float _bulletSpeed = 10f;
    [SerializeField] private int _damage;

    [Header("Weapon / Muzzle")]
    [SerializeField] private Transform _rifleTransform;
    [SerializeField] private Transform _firePoint;
    [SerializeField] private Transform _rifleTransformSerialized;
    [SerializeField] private SpriteRenderer _childSpriteRendererSerialized;

    [Header("Ammo and Reload")]
    [SerializeField] private int _maxMagazineSize = 10;
    [SerializeField] private int _currentMagazineSize;
    [SerializeField] private float _reloadDuration = 2f;
    [SerializeField] private SpriteRenderer _rifleSpriteRenderer;

    [Header("Fire Rate (shots per second)")]
    [SerializeField] private float _fireRate = 5f;

    [Header("Audio")]
    [SerializeField] private AudioClip _fireSound; // Direct reference to fire sound
    [SerializeField] private AudioSource _audioSource; // AudioSource on the player

    [Header("AoE On-Hit (Optional)")]
    [Tooltip("Enable to have bullets trigger an AoE on impact (indicator + area damage).")]
    [SerializeField] private bool _enableAoeOnHit = false;
    [SerializeField, Min(0f)] private float _aoeRadius = 1.5f;
    [SerializeField, Min(0f)] private float _aoeDamage = 8f;
    [SerializeField] private LayerMask _aoeEnemyMask;
    [Tooltip("Prefab for the AoE indicator (e.g., a circle). If it contains AoeIndicatorSpawner, that will be used; otherwise ScaleEase + SpriteFadeAndDestroy will be applied.")]
    [SerializeField] private GameObject _aoeIndicatorPrefab;
    [SerializeField, Min(0f)] private float _aoeIndicatorDuration = 0.5f;
    [SerializeField] private AnimationCurve _aoeIndicatorScaleEase = null; // default in Awake
    [SerializeField, Range(0.05f, 3f)] private float _aoeIndicatorScaleTime = 0.25f;
    [SerializeField] private int _aoeIndicatorSortingOrder = -1;
    [SerializeField] private Color _aoeIndicatorTint = new Color(1f, 1f, 1f, 0.35f);
    [Header("AoE Audio")]
    [SerializeField] private AudioClip _aoeExplosionClip;
    [SerializeField, Range(0f, 1f)] private float _aoeExplosionVolume = 1f;
    [Header("AoE Knockback")]
    [SerializeField, Min(0f)] private float _aoeKnockbackForce = 4f;
    [SerializeField, Min(0f)] private float _aoeKnockbackDuration = 0.15f;

    private bool _fireContinuously;
    private float _nextFireTime = 0f;
    private bool _canShoot = true;
    private bool _isReloading = false;
    private Color _originalRifleColor;

    private void Awake()
    {
        // Try to get AudioSource from the player GameObject
        _audioSource = GetComponent<AudioSource>();

        // If not found, try to find it in children or add one
        if (_audioSource == null)
        {
            _audioSource = GetComponentInChildren<AudioSource>();

            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0; // 2D sound
            }
        }

        _currentMagazineSize = _maxMagazineSize;

        if (_rifleTransformSerialized != null)
        {
            _rifleTransform = _rifleTransformSerialized;
        }

        if (_rifleTransform == null)
        {
            Transform t = transform.Find("Lanceville Rifle");
            if (t != null)
                _rifleTransform = t;
            else
            {
                foreach (Transform child in transform)
                {
                    if (child.name.ToLower().Contains("rifle"))
                    {
                        _rifleTransform = child;
                        break;
                    }
                }
            }
        }

        if (_rifleSpriteRenderer != null)
        {
            _originalRifleColor = _rifleSpriteRenderer.color;
        }

        if (_fireRate <= 0f)
            _fireRate = 1f;

        // Default ease if none set
        if (_aoeIndicatorScaleEase == null)
        {
            _aoeIndicatorScaleEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 4f),
                new Keyframe(0.6f, 1.1f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }
    }

    private void Update()
    {
        if (_fireContinuously && !_isReloading)
        {
            if (Time.time >= _nextFireTime)
            {
                if (_currentMagazineSize > 0)
                {
                    FireBullet();
                    _nextFireTime = Time.time + (1f / _fireRate);
                }
                else
                {
                    StartReload();
                }
            }
        }
    }

    private void FireBullet()
    {
        // Play fire sound directly
        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_fireSound);
        }

        Transform spawnFrom = _firePoint != null ? _firePoint : (_rifleTransform != null ? _rifleTransform : transform);
        GameObject bullet = Instantiate(_ProjectilePrefab, spawnFrom.position, spawnFrom.rotation);
        Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();

        if (rb == null)
        {
            Debug.LogWarning("[PlayerShoot] Projectile prefab missing Rigidbody2D.");
            return;
        }

        Vector2 fireDir;
        if (_rifleTransform != null)
            fireDir = _rifleTransform.right;
        else
            fireDir = transform.up;

        fireDir = fireDir.normalized;
        rb.linearVelocity = fireDir * _bulletSpeed;
        float angle = Mathf.Atan2(fireDir.y, fireDir.x) * Mathf.Rad2Deg;
        bullet.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // If enabled, add AoE-on-impact behaviour to the spawned projectile
        if (_enableAoeOnHit)
        {
            var aoe = bullet.GetComponent<AoEOnImpact>();
            if (aoe == null)
            {
                aoe = bullet.AddComponent<AoEOnImpact>();
            }
            aoe.Configure(
                radius: _aoeRadius,
                damage: _aoeDamage,
                enemyMask: _aoeEnemyMask,
                indicatorPrefab: _aoeIndicatorPrefab,
                indicatorDuration: _aoeIndicatorDuration,
                indicatorScaleEase: _aoeIndicatorScaleEase,
                indicatorScaleTime: _aoeIndicatorScaleTime,
                indicatorSortingOrder: _aoeIndicatorSortingOrder,
                indicatorTint: _aoeIndicatorTint,
                explosionClip: _aoeExplosionClip,
                explosionVolume: _aoeExplosionVolume
            );
            // Set knockback (public fields or a small setter if you prefer)
            aoe.SendMessage("SetKnockback", new Vector2(_aoeKnockbackForce, _aoeKnockbackDuration), SendMessageOptions.DontRequireReceiver);
        }

        _currentMagazineSize--;

        // Notify ultimate charge systems (e.g., San Pablo) that a basic attack occurred.
        // We search on this object first, then in parents for an UltimateCharge component.
        var ult = GetComponent<UltimateCharge>();
        if (ult == null)
        {
            ult = GetComponentInParent<UltimateCharge>();
        }
        if (ult != null)
        {
            ult.AddChargeFromDamageDealt(1f); // treat each shot as +1 charge
        }
    }

    // Rest of the methods remain the same...
    private void OnFire(InputValue inputValue)
    {
        bool pressed = inputValue.isPressed;

        if (pressed && _canShoot)
        {
            if (_currentMagazineSize > 0 && !_isReloading)
            {
                _fireContinuously = true;
                if (Time.time >= _nextFireTime)
                {
                    FireBullet();
                    _nextFireTime = Time.time + (1f / _fireRate);
                }
            }
            else if (!_isReloading)
            {
                StartReload();
            }
        }
        else
        {
            _fireContinuously = false;
        }
    }

    private void OnReload(InputValue inputValue)
    {
        if (inputValue.isPressed && !_isReloading && _currentMagazineSize < _maxMagazineSize)
        {
            StartReload();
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
        _fireContinuously = false;

        float reloadTime = 0f;
        float blinkInterval = 0.1f;
        float lastBlinkTime = 0f;
        bool isRed = false;

        while (reloadTime < _reloadDuration)
        {
            reloadTime += Time.deltaTime;

            if (reloadTime - lastBlinkTime > blinkInterval)
            {
                isRed = !isRed;
                _rifleSpriteRenderer.color = isRed ? Color.red : _originalRifleColor;
                lastBlinkTime = reloadTime;
            }

            yield return null;
        }

        _rifleSpriteRenderer.color = _originalRifleColor;
        _currentMagazineSize = _maxMagazineSize;
        _isReloading = false;
    }

    public void SetCanShoot(bool canShoot)
    {
        _canShoot = canShoot;
        if (!canShoot)
        {
            _fireContinuously = false;
        }
    }
    
    // Add these methods to the PlayerShoot class

    public int GetDamage() => _damage;
    public void SetDamage(int damage) => _damage = damage;

    public int GetMaxMagazineSize() => _maxMagazineSize;
    public void SetMaxMagazineSize(int size) => _maxMagazineSize = size;

    public int GetCurrentMagazineSize() => _currentMagazineSize;
    public void SetCurrentMagazineSize(int size) => _currentMagazineSize = size;

    public float GetFireRate() => _fireRate;
    public void SetFireRate(float rate) => _fireRate = rate;

    public float GetBulletSpeed() => _bulletSpeed;
    public void SetBulletSpeed(float speed) => _bulletSpeed = speed;

    public GameObject GetProjectilePrefab() => _ProjectilePrefab;
    public void SetProjectilePrefab(GameObject prefab) => _ProjectilePrefab = prefab;

    public void RefillMagazine() => _currentMagazineSize = _maxMagazineSize;

    // Accessors for reload duration so ultimates can temporarily change it
    public float GetReloadDuration() => _reloadDuration;
    public void SetReloadDuration(float d) => _reloadDuration = d;
}

// NOTE: Added reload accessors for ultimates/buffs that modify reload duration.