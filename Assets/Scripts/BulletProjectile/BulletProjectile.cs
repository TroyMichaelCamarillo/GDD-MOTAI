using UnityEngine;

/// <summary>
/// Simple bullet: spawns an optional hit VFX and despawns on hit (unless piercing).
/// </summary>
public class BulletProjectile : ProjectileBase
{
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private AudioClip hitSfx;

    protected override void OnHit(GameObject hitObject, Vector2 hitPoint, Collider2D collider)
    {
        // Spawn hit VFX if provided
        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, hitPoint, Quaternion.identity);
        }

        // Play SFX (naive)
        if (hitSfx != null)
        {
            AudioSource.PlayClipAtPoint(hitSfx, hitPoint);
        }

        // If the target has some interface/component, you could call a method:
        // var statusReceiver = hitObject.GetComponent<StatusReceiver>();
        // if (statusReceiver != null) statusReceiver.ApplyStatus(...);

        // default damage application handled in base.HandleHit
        // Additional behaviour (knockback, explosion, etc.) can go here.
    }

    // Example utility to fire bullet (factory helper)
    public static BulletProjectile Spawn(GameObject prefab, Vector2 position, Quaternion rotation, GameObject owner, float damageOverride = -1f, float speedOverride = -1f)
    {
        var go = Object.Instantiate(prefab, position, rotation);
        var proj = go.GetComponent<BulletProjectile>();
        if (proj != null)
        {
            proj.Init(owner,
                damageOverride >= 0f ? (float?)damageOverride : null,
                speedOverride >= 0f ? (float?)speedOverride : null);
        }

        return proj;
    }

    protected override void Despawn()
    {
        // If you have a pool manager, call pool return here.
        // e.g., Pool.Return(this);
        // fallback to destroy if no pool:
        Destroy(gameObject);
    }
}
