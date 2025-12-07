using UnityEngine;

public class Healthbar : MonoBehaviour
{
    [SerializeField]
    private UnityEngine.UI.Image _healthBarForeground;
    
    private HealthController _playerHealthController;
    private bool _playerFound = false;

    void Update()
    {
        // Only look for a player if we haven't found one yet
        if (!_playerFound)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                _playerHealthController = player.GetComponent<HealthController>();
                if (_playerHealthController != null)
                {
                    _playerFound = true;
                }
            }
        }

        // Update health bar if we have a player
        if (_playerFound && _playerHealthController != null)
        {
            _healthBarForeground.fillAmount = (_playerHealthController.RemainingHealthPercentage * 0.868f) + 0.066f;
        }
    }
}