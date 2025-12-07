using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class ExaSkill : MonoBehaviour
{
    [Header("Orb Settings")]
    [SerializeField] private GameObject orbPrefab;
    [SerializeField] private float orbHoverSpeed = 10f;
    [SerializeField] private float damageRadius = 3f;
    [SerializeField] private float damagePerTick = 5f;
    [SerializeField] private float damageTickInterval = 0.2f;
    [SerializeField] private float cooldownTime = 8f;
    [SerializeField] private float orbLifetime = 3f;
    [SerializeField] private Transform firePoint;
    [SerializeField] private AudioClip skillActivateSound;
    
    [Header("Bounce Settings")]
    [SerializeField] private LayerMask bounceLayerMask;
    [SerializeField] private float bounceVelocityPreservation = 1f;
    
    private bool isOnCooldown = false;
    private GameObject currentOrb;
    private AudioSource audioSource;
    private Camera mainCamera;
    
    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        
        mainCamera = Camera.main;
    }
    
    private void OnSkill(InputValue inputValue)
    {
        if (!inputValue.isPressed) return;
        
        if (currentOrb == null && !isOnCooldown)
        {
            // Launch new orb
            LaunchOrb();
        }
    }

    private void LaunchOrb()
    {
        // Determine spawn position
        Vector3 spawnPosition = firePoint != null ? firePoint.position : transform.position;
        
        // Calculate direction towards mouse
        Vector2 throwDirection = GetMouseDirection(spawnPosition);
        
        // Instantiate orb
        currentOrb = Instantiate(orbPrefab, spawnPosition, Quaternion.identity);
        
        // Set up orb projectile component
        OrbProjectile orbProjectile = currentOrb.GetComponent<OrbProjectile>();
        if (orbProjectile != null)
        {
            orbProjectile.SetDamageRadius(damageRadius);
            orbProjectile.SetDamagePerTick(damagePerTick);
            orbProjectile.SetDamageTickInterval(damageTickInterval);
            orbProjectile.SetHoverSpeed(orbHoverSpeed);
            orbProjectile.SetThrowDirection(throwDirection);
            orbProjectile.SetBounceLayerMask(bounceLayerMask);
            orbProjectile.SetLifetime(orbLifetime);
            
            // Ignore collision with player
            var playerColliders = GetComponentsInChildren<Collider2D>();
            foreach (var pc in playerColliders)
            {
                if (pc != null)
                {
                    orbProjectile.IgnoreCollisionWith(pc);
                }
            }
        }
        
        // Play activation sound
        if (skillActivateSound != null)
        {
            audioSource.PlayOneShot(skillActivateSound);
        }
        
        // Start cooldown
        StartCoroutine(Cooldown());
        
        // Auto-destroy orb after lifetime
        StartCoroutine(DestroyOrbAfterLifetime());
    }
    
    private Vector2 GetMouseDirection(Vector3 spawnPosition)
    {
        if (mainCamera == null) 
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return Vector2.right;
        }
        
        // Get mouse position in world coordinates
        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        mouseWorldPosition.z = 0f;
        
        // Calculate direction from spawn position to mouse
        Vector2 direction = (mouseWorldPosition - spawnPosition).normalized;
        
        return direction;
    }
    
    private IEnumerator DestroyOrbAfterLifetime()
    {
        yield return new WaitForSeconds(orbLifetime);
        if (currentOrb != null)
        {
            Destroy(currentOrb);
            currentOrb = null;
        }
    }
    
    private IEnumerator Cooldown()
    {
        isOnCooldown = true;
        yield return new WaitForSeconds(cooldownTime);
        isOnCooldown = false;
    }
    
    // Visualize damage radius in editor
    private void OnDrawGizmosSelected()
    {
        if (currentOrb != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(currentOrb.transform.position, damageRadius);
        }
    }
}