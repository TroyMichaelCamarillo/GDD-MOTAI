using UnityEngine;

public static class ColdShotProjectileUtility
{
    // Placeholder for shared projectile logic (headshot detection, damage modifiers, pooling hooks)
    public static bool TryGetHealth(Component c, out HealthController health)
    {
        health = c.GetComponent<HealthController>();
        return health != null;
    }
}
