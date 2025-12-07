using UnityEngine;
using System.Collections;

public class HealPackCollectible : MonoBehaviour
{
    [SerializeField] private float cooldownTime = 10f;
    
    private bool isAvailable = true;
    private Renderer[] renderers;
    private Collider2D collider2D;

    private void Start()
    {
        // Get references to all renderers (including children)
        renderers = GetComponentsInChildren<Renderer>();
        collider2D = GetComponent<Collider2D>();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isAvailable) return;

        var player = collision.GetComponent<MovementBase>();
        if (player != null)
        {
            var health = collision.GetComponent<HealthController>();
            if (health != null)
            {
                health.AddHealth(15);
                StartCoroutine(StartCooldown());
            }
        }
    }

    private IEnumerator StartCooldown()
    {
        // Make the health pack unavailable
        isAvailable = false;
        
        // Make all renderers invisible
        SetRenderersVisible(false);
        
        // Disable collision
        if (collider2D != null)
            collider2D.enabled = false;

        // Wait for cooldown period
        yield return new WaitForSeconds(cooldownTime);

        // Make the health pack available again
        isAvailable = true;
        
        // Make all renderers visible again
        SetRenderersVisible(true);
        
        // Enable collision
        if (collider2D != null)
            collider2D.enabled = true;
    }

    private void SetRenderersVisible(bool visible)
    {
        if (renderers == null) return;
        
        foreach (Renderer renderer in renderers)
        {
            if (renderer != null)
                renderer.enabled = visible;
        }
    }
}