using UnityEngine;

public class BossHealthbar : MonoBehaviour
{
    [SerializeField]
    private UnityEngine.UI.Image _healthBarForeground;
    
    private HealthController _bossHealthController;
    private bool _bossConnected = false;

    void Update()
    {
        // Update health bar if we have a connected boss
        if (_bossConnected && _bossHealthController != null)
        {
            _healthBarForeground.fillAmount = (_bossHealthController.RemainingHealthPercentage * 0.868f) + 0.066f;
        }
    }

    // Public method to manually set the boss health controller
    public void SetBossHealthController(HealthController bossHealth)
    {
        _bossHealthController = bossHealth;
        _bossConnected = true;
        Debug.Log("Boss health controller connected to health bar!");
    }

    // Optional: Method to disconnect when boss is defeated
    public void DisconnectBoss()
    {
        _bossHealthController = null;
        _bossConnected = false;
        gameObject.SetActive(false);
    }
}