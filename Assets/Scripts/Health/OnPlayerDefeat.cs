using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class OnPlayerDefeat : MonoBehaviour
{
    private HealthController _healthController;
    
    private void Start()
    {
        // Get the HealthController component
        _healthController = GetComponent<HealthController>();
        
        if (_healthController == null)
        {
            Debug.LogError("HealthController not found on " + gameObject.name);
        }
    }

    private void Update()
    {
        // Check if health is zero or below
        if (_healthController != null && _healthController.RemainingHealthPercentage <= 0)
        {
            Defeat();
        }
    }

    private void Defeat()
    {
        SceneManager.LoadScene(2);
    }
}
