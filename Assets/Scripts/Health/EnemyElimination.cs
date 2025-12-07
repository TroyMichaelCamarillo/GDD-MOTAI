using UnityEngine;

public class EnemyElimination : MonoBehaviour
{
    private HealthController _healthController;
    [SerializeField] float _scoreUponElimination;
    private Score _score;

    private void Start()
    {
        _healthController = GetComponent<HealthController>();
        if (_healthController == null)
        {
            Debug.LogError("HealthController not found on " + gameObject.name);
        }

        // Find the Score component from the UICanvas
        GameObject canvasGameObject = GameObject.FindGameObjectWithTag("UICanvas");
        if (canvasGameObject != null)
        {
            _score = canvasGameObject.GetComponent<Score>();
            if (_score == null)
            {
                Debug.LogError("Score component not found on UICanvas");
            }
        }
        else
        {
            Debug.LogError("UICanvas not found. Make sure you have a GameObject with tag 'UICanvas' in the scene.");
        }
    }

    private void Update()
    {
        if (_healthController != null && _healthController.RemainingHealthPercentage <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        if (_score != null)
        {
            _score.AddScore(_scoreUponElimination);
        }
        Destroy(gameObject);
    }
}