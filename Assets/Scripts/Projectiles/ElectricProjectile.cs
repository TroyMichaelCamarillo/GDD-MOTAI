using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Electric projectile used by TeslaBasicAttack
/// - Does NOT move on its own (stationary sprite)
/// - Has a lifetime after which it is destroyed
/// - Can deal damage on contact with enemies (via trigger or collision)
/// - Optional impact VFX and sounds
/// - Provides a Configure(...) method for runtime initialization
/// </summary>
[DisallowMultipleComponent]
public class ElectricProjectile : MonoBehaviour
{
    [Header("Damage")]
    [SerializeField] private float _damage = 5f;
    [SerializeField] private LayerMask _enemyLayer = ~0; // default: everything

    [Header("Lifetime")]
    [SerializeField] private float _lifetime = 1.5f;
    [SerializeField] private bool _destroyOnHit = true;

    [Header("Knockback")]
    [SerializeField] private Vector2 _knockback = Vector2.zero;

    [Header("Audio / VFX")]
    [SerializeField] private AudioClip _impactClip;
    [SerializeField, Range(0f,1f)] private float _impactVolume = 1f;
    [SerializeField] private GameObject _impactVfxPrefab;

    // Runtime owner (optional)
    public GameObject Owner { get; private set; }

    private float _expiryTime;

    private void Awake()
    {
        _expiryTime = Time.time + _lifetime;
    }

    private void Update()
    {
        if (Time.time >= _expiryTime)
        {
            Destroy(gameObject);
        }
    }

    // Configure at spawn
    public void Configure(float damage = -1f, float lifetime = -1f, GameObject owner = null, Vector2? knockback = null, LayerMask? enemyLayer = null, AudioClip impactClip = null, float impactVolume = 1f)
    {
        if (damage >= 0f) _damage = damage;
        if (lifetime >= 0f)
        {
            _lifetime = lifetime;
            _expiryTime = Time.time + _lifetime;
        }
        if (owner != null) Owner = owner;
        if (knockback.HasValue) _knockback = knockback.Value;
        if (enemyLayer.HasValue) _enemyLayer = enemyLayer.Value;
        if (impactClip != null) _impactClip = impactClip;
        _impactVolume = impactVolume;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHit(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryHit(collision.collider);
    }

    private void TryHit(Collider2D other)
    {
        if (other == null) return;

        // Ignore self/owner
        if (Owner != null && other.gameObject == Owner) return;

        // Check layer mask
        if ((_enemyLayer.value & (1 << other.gameObject.layer)) == 0) return;

        // Attempt to find a HealthController on the hit object
        var health = other.GetComponent<HealthController>();
        if (health != null)
        {
            health.TakeDamage(_damage);

            // Apply knockback if available
            var rb = other.GetComponent<Rigidbody2D>();
            if (rb != null && _knockback.sqrMagnitude > 0f)
            {
                rb.AddForce(_knockback, ForceMode2D.Impulse);
            }

            // Play impact audio
            if (_impactClip != null)
            {
                var source = GetComponent<AudioSource>();
                if (source == null)
                {
                    source = gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                }
                source.PlayOneShot(_impactClip, _impactVolume);
            }

            // Spawn VFX
            if (_impactVfxPrefab != null)
            {
                Instantiate(_impactVfxPrefab, transform.position, Quaternion.identity);
            }

            if (_destroyOnHit)
            {
                Destroy(gameObject);
            }
        }
    }
}
