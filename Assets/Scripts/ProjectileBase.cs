using System.Collections;
using UnityEngine;

/// <summary>
/// Base class for projectiles in a 2D top-down game.
/// Handles lifetime, owner filtering, simple raycast collision to reduce tunneling,
/// and calls the abstract OnHit hook when hitting something valid.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public abstract class ProjectileBase : MonoBehaviour
{
    [Header("Core")]
    [Tooltip("Damage applied on hit")]
    [SerializeField] protected float damage = 10f;
    [Tooltip("World units per second")]
    [SerializeField] protected float speed = 12f;
    [Tooltip("Seconds before auto-despawn")]
    [SerializeField] protected float lifeTime = 5f;
    [Tooltip("Layers this projectile can hit (e.g. Characters, Environment)")]
    [SerializeField] protected LayerMask hittableLayers;

    [Header("Behavior")]
    [Tooltip("Should this projectile pass through targets?")]
    [SerializeField] protected bool canPierce = false;
    [Tooltip("Number of targets it can pierce through (ignored if canPierce = false)")]
    [SerializeField] protected int pierceCount = 1;

    // Owner (to prevent friendly fire)
    protected GameObject owner;
    protected string ownerTag; // optional quick check if you use tags for teams

    protected float spawnTime;
    protected Vector2 lastPosition;

    // Cached transform for small perf gain
    protected Transform cachedTransform;

    protected virtual void Awake()
    {
        cachedTransform = transform;
    }

    protected virtual void OnEnable()
    {
        spawnTime = Time.time;
        lastPosition = cachedTransform.position;
    }

    protected virtual void Update()
    {
        // Move projectile
        Vector2 move = (Vector2)cachedTransform.up * speed * Time.deltaTime;
        Vector2 nextPos = (Vector2)cachedTransform.position + move;

        // Raycast from lastPos to nextPos to detect fast-moving hits (helps prevent tunneling)
        RaycastHit2D hit = Physics2D.Raycast(lastPosition, nextPos - lastPosition, move.magnitude, hittableLayers);
        if (hit.collider != null)
        {
            // ignore owner collisions
            if (hit.collider.gameObject == owner || (ownerTag != null && ownerTag == hit.collider.gameObject.tag))
            {
                // skip this hit (still move)
            }
            else
            {
                HandleHit(hit.collider.gameObject, hit.point, hit.collider);
                if (!canPierce || --pierceCount <= 0)
                {
                    Despawn();
                    return;
                }
            }
        }

        // Actually move after checks
        cachedTransform.position = nextPos;
        lastPosition = cachedTransform.position;

        // Lifetime check
        if (Time.time - spawnTime >= lifeTime)
        {
            Despawn();
        }
    }

    /// <summary>
    /// Initialize the projectile (set owner, damage overrides, etc.)
    /// Call this right after instantiating or pulling from a pool.
    /// </summary>
    public virtual void Init(GameObject owner = null, float? damageOverride = null, float? speedOverride = null)
    {
        this.owner = owner;
        this.ownerTag = owner != null ? owner.tag : null;
        if (damageOverride.HasValue) damage = damageOverride.Value;
        if (speedOverride.HasValue) speed = speedOverride.Value;

        spawnTime = Time.time;
        lastPosition = cachedTransform != null ? (Vector2)cachedTransform.position : (Vector2)transform.position;
    }

    /// <summary>
    /// Called when the projectile hits something valid.
    /// Subclasses should implement what happens (apply damage, spawn VFX, status effects).
    /// </summary>
    /// <param name="hitObject">the GameObject hit</param>
    /// <param name="hitPoint">world position of hit</param>
    /// <param name="collider">the Collider2D that was hit</param>
    protected abstract void OnHit(GameObject hitObject, Vector2 hitPoint, Collider2D collider);

    /// <summary>
    /// common handling that runs before/after OnHit
    /// </summary>
    protected virtual void HandleHit(GameObject hitObject, Vector2 hitPoint, Collider2D collider)
    {
        // Try apply damage if the target has CharacterBase
        var character = hitObject.GetComponent<CharacterBase>();
        if (character != null)
        {
            character.TakeDamage(damage);
        }

        // allow subclass additional behavior
        OnHit(hitObject, hitPoint, collider);
    }

    /// <summary>
    /// Default despawn behaviour: destroy by default, override to return to pool.
    /// </summary>
    protected virtual void Despawn()
    {
        // If you're using pooling, override Despawn to return to pool.
        Destroy(gameObject);
    }

    // Useful API to manually force-despawn (e.g., on level unload)
    public virtual void ForceDespawn()
    {
        Despawn();
    }

#if UNITY_EDITOR
    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + transform.up * speed * (lifeTime / 10f));
    }
#endif
}
