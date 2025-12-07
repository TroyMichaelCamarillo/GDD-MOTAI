using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShootBasic : MonoBehaviour
{
    [Header("Projectile")]
    [SerializeField] private GameObject[] _ProjectilePrefabs; // support multiple projectile prefabs
    [SerializeField] private float _bulletSpeed = 10f;
    [SerializeField] private int _damage;
    [Tooltip("Random angular variance applied to each bullet at spawn, in degrees (both directions).")]
    [SerializeField, Range(0f, 45f)] private float _spawnAngleVariance = 0f;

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

    [Header("Enemy Gating")]
    [Tooltip("Only allow basic shots when an enemy is inside this radius.")]
    [SerializeField, Min(0f)] private float _enemyDetectRadius = 6f;
    [Tooltip("Layers considered as enemies for the gating circle.")]
    [SerializeField] private LayerMask _enemyLayerMask;
    [Tooltip("If true, aim shots at the nearest enemy inside the radius. If false, keep current aim.")]
    [SerializeField] private bool _aimAtNearestEnemy = true;

    [Header("Distance-based Stretching")] 
    [Tooltip("Scale spawned projectile prefabs based on distance from player to the targeted enemy within the radius.")]
    [SerializeField] private bool _stretchByDistance = true;
    [Tooltip("Minimum scale applied when enemy is at 0 distance.")]
    [SerializeField, Min(0f)] private float _minStretchScale = 0.6f;
    [Tooltip("Maximum scale applied when enemy is at the edge of the detect radius.")]
    [SerializeField, Min(0f)] private float _maxStretchScale = 1.8f;
    [Tooltip("If true, stretch along local X only (length). If false, uniform scale.")]
    [SerializeField] private bool _scaleAlongXOnly = true;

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
    }

    private void Update()
    {
        if (_fireContinuously && !_isReloading)
        {
            if (Time.time >= _nextFireTime)
            {
                // Gate by enemy presence in radius
                Transform nearest;
                float nearestDist;
                bool enemyNearby = FindNearestEnemyInRadius(out nearest, out nearestDist);
                if (_currentMagazineSize > 0 && enemyNearby)
                {
                    FireBullet(nearest, nearestDist);
                    _nextFireTime = Time.time + (1f / _fireRate);
                }
                else
                {
                    StartReload();
                }
            }
        }
    }

    private void FireBullet(Transform nearestEnemy, float nearestDistance)
    {
        // Play fire sound directly
        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_fireSound);
        }

        if (_ProjectilePrefabs == null || _ProjectilePrefabs.Length == 0)
        {
            Debug.LogWarning("[PlayerShootBasic] No projectile prefabs assigned.");
            return;
        }

        Transform spawnFrom = _firePoint != null ? _firePoint : (_rifleTransform != null ? _rifleTransform : transform);
        // pick a random projectile from the array
        GameObject choice = _ProjectilePrefabs[Random.Range(0, _ProjectilePrefabs.Length)];
        GameObject bullet = Instantiate(choice, spawnFrom.position, spawnFrom.rotation);

        Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();

        // Determine firing direction
        Vector2 fireDir;
        if (_aimAtNearestEnemy && nearestEnemy != null)
        {
            fireDir = ((Vector2)(nearestEnemy.position - spawnFrom.position)).normalized;
        }
        else if (_rifleTransform != null)
        {
            fireDir = _rifleTransform.right;
        }
        else
        {
            fireDir = transform.right; // prefer right for projectiles
        }

        fireDir = fireDir.normalized;
        // Apply random variance in degrees around the base aim
        float baseAngle = Mathf.Atan2(fireDir.y, fireDir.x) * Mathf.Rad2Deg;
        float variance = _spawnAngleVariance > 0f ? Random.Range(-_spawnAngleVariance, _spawnAngleVariance) : 0f;
        float finalAngle = baseAngle + variance;
        // Update direction from final angle
        float rad = finalAngle * Mathf.Deg2Rad;
        fireDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        // Rotate the spawned bullet to face final direction
        bullet.transform.rotation = Quaternion.Euler(0f, 0f, finalAngle);

        if (rb == null)
        {
            // If there is no Rigidbody2D, assume the prefab may be a stationary laser. Still try to configure damage.
            // No velocity to set.
        }
        else
        {
            // Apply velocity using linearVelocity to match rest of project conventions
            rb.linearVelocity = fireDir * _bulletSpeed;
        }

        // Configure common projectile components so damage and ownership are set correctly
        // 1) PlayerProjectile (simple trigger-based)
        var playerProj = bullet.GetComponent<PlayerProjectile>();
        if (playerProj != null)
        {
            playerProj.DamageAmount = _damage;
        }

        // 2) ElectricProjectile (our stationary laser behaviour) - keep if present
        var electric = bullet.GetComponent<ElectricProjectile>();
        if (electric != null)
        {
            // best-effort configure; ElectricProjectile.Configure handles lifetime/damage
            electric.Configure(damage: _damage, lifetime: 0.5f, owner: gameObject);
        }

        // 3) ProjectileBase (fast-moving projectiles) - init with owner/damage/speed
        var baseProj = bullet.GetComponent<ProjectileBase>();
        if (baseProj != null)
        {
            // ProjectileBase.Init(owner, damageOverride, speedOverride)
            baseProj.Init(owner: gameObject, damageOverride: _damage, speedOverride: _bulletSpeed);
        }

        // Stretch projectile based on distance to nearest enemy inside radius
        if (_stretchByDistance && nearestEnemy != null && _enemyDetectRadius > 0f)
        {
            float t = Mathf.Clamp01(nearestDistance / _enemyDetectRadius);
            float scale = Mathf.Lerp(_minStretchScale, _maxStretchScale, t);
            var original = bullet.transform.localScale;
            if (_scaleAlongXOnly)
                bullet.transform.localScale = new Vector3(original.x * scale, original.y, original.z);
            else
                bullet.transform.localScale = original * scale;
        }

        _currentMagazineSize--;

        // Notify ultimate charge systems that a basic attack occurred.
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

    private void OnFire(InputValue inputValue)
    {
        bool pressed = inputValue.isPressed;

        if (pressed && _canShoot)
        {
            Transform nearest;
            float nearestDist;
            bool enemyNearby = FindNearestEnemyInRadius(out nearest, out nearestDist);
            if (_currentMagazineSize > 0 && !_isReloading && enemyNearby)
            {
                _fireContinuously = true;
                if (Time.time >= _nextFireTime)
                {
                    FireBullet(nearest, nearestDist);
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

    // Basic accessors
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

    public GameObject[] GetProjectilePrefabs() => _ProjectilePrefabs;
    public void SetProjectilePrefabs(GameObject[] prefabs) => _ProjectilePrefabs = prefabs;

    public void RefillMagazine() => _currentMagazineSize = _maxMagazineSize;

    // Accessors for reload duration so ultimates/buffs can modify it
    public float GetReloadDuration() => _reloadDuration;
    public void SetReloadDuration(float d) => _reloadDuration = d;

    // Enemy detection helpers
    private bool FindNearestEnemyInRadius(out Transform nearest, out float distance)
    {
        nearest = null;
        distance = float.PositiveInfinity;
        if (_enemyLayerMask.value == 0 || _enemyDetectRadius <= 0f) return false;
    // Use OverlapCircle into a pre-sized array replacement via temporary List
    var results = new List<Collider2D>(24);
    var filter = ContactFilter2D.noFilter;
    filter.useLayerMask = true;
    filter.layerMask = _enemyLayerMask;
    Physics2D.OverlapCircle(transform.position, _enemyDetectRadius, filter, results);
    if (results.Count == 0) return false;
        Vector3 pos = transform.position;
        for (int i = 0; i < results.Count; i++)
        {
            var c = results[i]; if (c == null) continue;
            float d = Vector3.SqrMagnitude(c.transform.position - pos);
            if (d < distance)
            {
                distance = d;
                nearest = c.transform;
            }
        }
        if (nearest != null)
        {
            distance = Mathf.Sqrt(distance);
            return true;
        }
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        // Visualize the enemy detect circle in the editor
        if (_enemyDetectRadius > 0f)
        {
            Gizmos.color = new Color(0f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, _enemyDetectRadius);
        }
    }
}
