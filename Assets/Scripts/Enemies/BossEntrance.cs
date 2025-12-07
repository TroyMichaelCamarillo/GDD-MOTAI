using UnityEngine;
using System.Collections;

public class BossEntrance : MonoBehaviour
{
    [Header("Boss BGM")]
    [SerializeField] AudioClip bossIntro;
    [SerializeField] AudioClip bossLoop;
    [SerializeField] HealthController healthController;
    private AudioManager audioManager;
    private GameObject audioObject;
    public bool phaseStart = false;
    
    // Reference to the boss health bar component
    private BossHealthbar bossHealthBar;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        audioObject = GameObject.FindWithTag("Audio");
        audioManager = audioObject.GetComponent<AudioManager>();
        audioManager.ChangeBGM(bossIntro, bossLoop);
        
        // Find and enable the boss health bar, then connect this boss to it
        FindAndConnectBossHealthBar();
        
        StartCoroutine(StartPhaseCoroutine());
    }
    
    void FindAndConnectBossHealthBar()
    {
        // Find the Canvas by tag
        GameObject canvas = GameObject.FindWithTag("UICanvas");
        if (canvas != null)
        {
            // Find the BossHealth object within the Canvas
            bossHealthBar = canvas.GetComponentInChildren<BossHealthbar>(true); // true to include inactive
            if (bossHealthBar != null)
            {
                // Enable the boss health bar GameObject
                bossHealthBar.gameObject.SetActive(true);
                
                // Manually set the boss health controller reference
                // We'll need to modify BossHealthbar to expose a method for this
                bossHealthBar.SetBossHealthController(healthController);
                
                Debug.Log("Boss health bar found, enabled, and connected!");
            }
            else
            {
                Debug.LogWarning("BossHealthbar component not found in Canvas!");
            }
        }
        else
        {
            Debug.LogWarning("Canvas with tag 'UICanvas' not found!");
        }
    }
    
    IEnumerator StartPhaseCoroutine()
    {
        while (healthController.RemainingHealthPercentage < 1f)
        {
            healthController.AddHealth(10);
            yield return new WaitForSeconds(0.1f); // Wait a frame between health additions
        }
        phaseStart = true;
        Debug.Log("Boss phase started!");
    }
}