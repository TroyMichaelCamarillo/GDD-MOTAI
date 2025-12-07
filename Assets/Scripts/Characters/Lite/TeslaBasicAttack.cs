using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tesla basic attack using PlayerShoot-style firing and reload logic.
/// - Supports multiple projectile prefabs (random or sequential selection)
/// - Uses magazine, reload, fire rate, audio, and Input System hooks similar to PlayerShoot
/// - Spawns projectiles at a FirePoint and applies Rigidbody2D velocity along the firePoint.right direction
/// </summary>
[DisallowMultipleComponent]
public class TeslaBasicAttack : MonoBehaviour
{
    [Header("Projectiles")]
    [SerializeField] private GameObject[] electricPrefabs = new GameObject[0];
    // laser projectiles are stationary; configure their behavior via ElectricProjectile
    [Header("Projectile Defaults")]
    [SerializeField] private float _projectileDamage = 5f;
    [SerializeField] private float _projectileLifetime = 1.5f;
    [SerializeField] private LayerMask _projectileEnemyLayer = ~0;
    [SerializeField] private Vector2 _projectileKnockback = Vector2.zero;
    [SerializeField] private AudioClip _projectileImpactClip;
    [SerializeField, Range(0f, 1f)] private float _projectileImpactVolume = 1f;

    [Header("Fire Point")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private Transform _rifleTransformFallback; // optional fallback like PlayerShoot

    [Header("Ammo and Reload")]
    [SerializeField] private int _magazineSize = 10;
    [SerializeField] private int _currentMagazineSize;
    [SerializeField] private float _reloadDuration = 1f;

    [Header("Fire Rate (rounds per second)")]
    [SerializeField] private float _roundsPerSecond = 10f;

    [Header("Audio")]
    [SerializeField] private AudioClip _fireSound;
    [SerializeField] private AudioSource _audioSource;

    [Header("Selection")]
    [SerializeField] private bool randomizeProjectiles = true;

    // Internal state
    private bool _fireContinuously = false;
    private float _nextFireTime = 0f;
    private bool _canFire = true;
    private bool _isReloading = false;
    private int _seqIndex = 0;

    private void Awake()
    {
        // Setup audio source
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = GetComponentInChildren<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f;
            }
        }

        // Try to find a FirePoint child
        if (firePoint == null)
        {
            var fp = transform.Find("FirePoint");
            if (fp != null) firePoint = fp;
        }

        _currentMagazineSize = _magazineSize;

        if (_roundsPerSecond <= 0f) _roundsPerSecond = 1f;
    }

    private void Update()
    {
        if (_fireContinuously && !_isReloading)
        {
            if (Time.time >= _nextFireTime)
            {
                if (_currentMagazineSize > 0)
                {
                    FireRound();
                    _nextFireTime = Time.time + (1f / _roundsPerSecond);
                }
                else
                {
                    StartReload();
                }
            }
        }
    }

    private void FireRound()
    {
        if (electricPrefabs == null || electricPrefabs.Length == 0) return;

        // Choose prefab
        GameObject prefab = null;
        if (randomizeProjectiles)
        {
            prefab = electricPrefabs[Random.Range(0, electricPrefabs.Length)];
        }
        else
        {
            prefab = electricPrefabs[_seqIndex % electricPrefabs.Length];
            _seqIndex++;
        }

        if (prefab == null) return;

        // Play fire sound
        if (_fireSound != null && _audioSource != null)
        {
            _audioSource.PlayOneShot(_fireSound);
        }

        // Spawn
        Transform spawnFrom = firePoint != null ? firePoint : (_rifleTransformFallback != null ? _rifleTransformFallback : transform);
        GameObject obj = Instantiate(prefab, spawnFrom.position, spawnFrom.rotation);

        // Align rotation to the fire point's right vector so laser visuals face correctly
        Vector2 fireDir = spawnFrom.right;
        if (fireDir.sqrMagnitude <= 0.0001f) fireDir = Vector2.right;
        fireDir = fireDir.normalized;
        float angle = Mathf.Atan2(fireDir.y, fireDir.x) * Mathf.Rad2Deg;
        obj.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Position the spawned prefab so its "tip" is located at the spawn position.
        // Prefer a child transform named "Tip" (case-insensitive). Fallback to SpriteRenderer bounds.
        Transform tip = FindTipTransform(obj.transform);
        Vector3 selectedTipWorld = Vector3.zero;
        bool haveTip = false;
        if (tip != null)
        {
            selectedTipWorld = tip.position;
            haveTip = true;
        }
        else
        {
            var sr = obj.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                // choose the sprite endpoint that points most along fireDir
                Vector3 localMax = sr.sprite.bounds.max;
                Vector3 localMin = sr.sprite.bounds.min;
                Vector3 worldMax = sr.transform.TransformPoint(localMax);
                Vector3 worldMin = sr.transform.TransformPoint(localMin);

                // pick the endpoint whose vector from object origin has larger dot with fireDir
                Vector2 vMax = (worldMax - obj.transform.position);
                Vector2 vMin = (worldMin - obj.transform.position);
                float dotMax = Vector2.Dot(vMax.normalized, fireDir);
                float dotMin = Vector2.Dot(vMin.normalized, fireDir);
                selectedTipWorld = dotMax >= dotMin ? worldMax : worldMin;
                haveTip = true;
            }
        }

        if (haveTip)
        {
            // Determine the tip position in the spawned object's local space.
            Vector3 tipLocal = obj.transform.InverseTransformPoint(selectedTipWorld);

            // If tip's local X is negative, the visual tip lies on the left side of the prefab
            // while the prefab's +X currently points along fireDir. Flip the prefab 180 degrees so the tip lies on +X.
            if (tipLocal.x < 0f)
            {
                obj.transform.rotation *= Quaternion.Euler(0f, 0f, 180f);
                // recompute selected tip world after rotation
                if (tip != null)
                {
                    selectedTipWorld = tip.position;
                }
                else
                {
                    var sr2 = obj.GetComponentInChildren<SpriteRenderer>();
                    if (sr2 != null && sr2.sprite != null)
                    {
                        Vector3 localMax = sr2.sprite.bounds.max;
                        Vector3 localMin = sr2.sprite.bounds.min;
                        Vector3 worldMax = sr2.transform.TransformPoint(localMax);
                        Vector3 worldMin = sr2.transform.TransformPoint(localMin);
                        Vector2 vMax = (worldMax - obj.transform.position);
                        Vector2 vMin = (worldMin - obj.transform.position);
                        float dotMax = Vector2.Dot(vMax.normalized, fireDir);
                        float dotMin = Vector2.Dot(vMin.normalized, fireDir);
                        selectedTipWorld = dotMax >= dotMin ? worldMax : worldMin;
                    }
                }
            }

            Vector3 offset = selectedTipWorld - obj.transform.position;
            obj.transform.position = spawnFrom.position - offset;
        }
        else
        {
            // last resort: snap object origin to fire point
            obj.transform.position = spawnFrom.position;
        }

        // Configure the spawned ElectricProjectile so it behaves as a stationary laser
        var proj = obj.GetComponent<ElectricProjectile>();
        if (proj != null)
        {
            proj.Configure(damage: _projectileDamage, lifetime: _projectileLifetime, owner: gameObject, knockback: _projectileKnockback, enemyLayer: _projectileEnemyLayer, impactClip: _projectileImpactClip, impactVolume: _projectileImpactVolume);
        }

        // Consume ammo
        _currentMagazineSize--;
        if (_currentMagazineSize <= 0)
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
        yield return new WaitForSeconds(_reloadDuration);
        _currentMagazineSize = _magazineSize;
        _isReloading = false;
    }

    // Input System handlers (like PlayerShoot)
    private void OnFire(InputValue inputValue)
    {
        bool pressed = inputValue.isPressed;
        if (pressed && _canFire)
        {
            if (_currentMagazineSize > 0 && !_isReloading)
            {
                _fireContinuously = true;
                if (Time.time >= _nextFireTime)
                {
                    FireRound();
                    _nextFireTime = Time.time + (1f / _roundsPerSecond);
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
        if (inputValue.isPressed && !_isReloading && _currentMagazineSize < _magazineSize)
        {
            StartReload();
        }
    }

    // Public accessors similar to PlayerShoot
    public int GetCurrentMagazineSize() => _currentMagazineSize;
    public int GetMagazineSize() => _magazineSize;
    public void RefillMagazine() => _currentMagazineSize = _magazineSize;

    // Allow external systems (e.g., ultimates) to temporarily disable basic firing
    public void SetCanFire(bool canFire)
    {
        _canFire = canFire;
        if (!canFire)
        {
            _fireContinuously = false;
        }
    }

    // Find a child transform whose name contains 'tip' (case-insensitive)
    private Transform FindTipTransform(Transform root)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>())
        {
            if (child == null) continue;
            if (child.name.ToLower().Contains("tip")) return child;
        }
        return null;
    }
}
