using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class LancevilleGrenade : MonoBehaviour
{
    [Header("Grenade Settings")]
    [SerializeField] private GameObject grenadePrefab;
    [SerializeField] private float throwSpeed = 10f;
    [SerializeField] private int grenadeDamage = 10;
    [SerializeField] private float cooldownTime = 8f;
    [SerializeField] private Transform firePoint;
    
    private bool isOnCooldown = false;
    
    private void OnAltFire(InputValue inputValue)
    {
        // Only throw on button press (not release) and if not on cooldown
        if (inputValue.isPressed && !isOnCooldown)
        {
            ThrowGrenade();
        }
    }

    private void ThrowGrenade()
    {
        // Start cooldown
        StartCoroutine(Cooldown());
        
        // Determine spawn position
        Vector3 spawnPosition = firePoint != null ? firePoint.position : transform.position;
        
        // Determine throw direction (use fire point's forward/right direction)
        Vector2 throwDirection = firePoint != null ? firePoint.right : transform.right;
        
        // Instantiate grenade
        GameObject grenade = Instantiate(grenadePrefab, spawnPosition, Quaternion.identity);
        
        // Set grenade damage
        GrenadeProjectile grenadeProjectile = grenade.GetComponent<GrenadeProjectile>();
        if (grenadeProjectile != null)
        {
            grenadeProjectile.SetGrenadeDamage(grenadeDamage);

            // Ignore collision with ALL colliders on the player who threw it
            var playerColliders = GetComponentsInChildren<Collider2D>();
            if (playerColliders != null)
            {
                foreach (var pc in playerColliders)
                {
                    if (pc != null)
                    {
                        grenadeProjectile.IgnoreCollisionWith(pc);
                    }
                }
            }
        }
        
        // Apply velocity
        Rigidbody2D rb = grenade.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = throwDirection * throwSpeed;
        }
        
        // Rotate grenade to face throw direction
        float angle = Mathf.Atan2(throwDirection.y, throwDirection.x) * Mathf.Rad2Deg;
        grenade.transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
    
    private IEnumerator Cooldown()
    {
        isOnCooldown = true;
        yield return new WaitForSeconds(cooldownTime);
        isOnCooldown = false;
    }
}