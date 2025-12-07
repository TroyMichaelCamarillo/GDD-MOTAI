using UnityEngine;

public class RestHandler : MonoBehaviour
{
    [Header("Barrier Settings")]
    [SerializeField] private GameObject frontBarrier; // Barrier to activate when player enters
    [SerializeField] private AudioManager audioManager;
    
    private bool playerTriggered = false;
    private void OnTriggerEnter2D(Collider2D other)
    
    {
        if (other.CompareTag("Player") && !playerTriggered)
        {
            playerTriggered = true;
            // Activate the front barrier
            if (frontBarrier != null)
                frontBarrier.SetActive(true);
            if (audioManager != null)
                audioManager.FadeMusic(2);
        }
    }
}
