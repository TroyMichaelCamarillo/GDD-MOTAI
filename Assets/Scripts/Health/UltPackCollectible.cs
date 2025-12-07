using UnityEngine;
using System.Collections;

public class UltPackCollectible : MonoBehaviour
{
    [SerializeField] private float cooldownTime = 10f;
    
    private bool isAvailable = true;
    private Renderer[] renderers;
    private Collider2D collider2D;
    private UltimateCharge _ultimateCharge;

    private void Start()
    {
        // Get references to all renderers (including children)
        renderers = GetComponentsInChildren<Renderer>();
        collider2D = GetComponent<Collider2D>();
        
        // Find the UltimateCharge component in the scene
        _ultimateCharge = FindObjectOfType<UltimateCharge>();
        
        if (_ultimateCharge == null)
        {
            Debug.LogWarning("UltimateCharge component not found in scene!");
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isAvailable) return;

        var player = collision.GetComponent<MovementBase>();
        if (player != null && _ultimateCharge != null)
        {
            // Charge the ultimate to maximum instead of healing
            _ultimateCharge.ChargeToMax();
            StartCoroutine(StartCooldown());
        }
    }

    private IEnumerator StartCooldown()
    {
        // Make the ultimate pack unavailable
        isAvailable = false;
        
        // Make all renderers invisible
        SetRenderersVisible(false);
        
        // Disable collision
        if (collider2D != null)
            collider2D.enabled = false;

        // Wait for cooldown period
        yield return new WaitForSeconds(cooldownTime);

        // Make the ultimate pack available again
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