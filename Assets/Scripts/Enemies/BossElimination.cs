using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class BossElimination : MonoBehaviour
{
    private HealthController _healthController;
    [SerializeField] float _scoreUponElimination;
    private Score _score;
    private EnemyMovement _enemyMovement;
    private BossAttackController _attackController;
    private SpriteRenderer _spriteRenderer;
    private CameraMovement _cameraMovement;
    private Transform _originalCameraTarget;
    private bool _isDying = false;

    [Header("Death Animation Settings")]
    [SerializeField] private float _deathAnimationDuration = 3f;
    [SerializeField] private float _shakeIntensity = 0.5f;

    private void Start()
    {
        _healthController = GetComponent<HealthController>();
        _enemyMovement = GetComponent<EnemyMovement>();
        _attackController = GetComponent<BossAttackController>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        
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

        // Find camera movement
        _cameraMovement = FindFirstObjectByType<CameraMovement>();
    }

    private void Update()
    {
        if (!_isDying && _healthController != null && _healthController.RemainingHealthPercentage <= 0)
        {
            StartCoroutine(DeathSequence());
        }
    }

    private IEnumerator DeathSequence()
    {
        _isDying = true;
        
        // Step 1: Stop movement and disable taking damage
        if (_enemyMovement != null)
        {
            _enemyMovement.SetCanWalk(false);
            _enemyMovement.enabled = false;
        }
        
        if (_attackController != null)
        {
            _attackController.enabled = false;
        }

        // Disable collider to prevent further damage
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = false;
        }

        // Step 2: Add score and destroy other enemies
        if (_score != null)
        {
            _score.AddScore(_scoreUponElimination);
        }

        DestroyAllEnemies();

        // Step 3: Change camera focus to dying boss
        if (_cameraMovement != null)
        {
            _originalCameraTarget = _cameraMovement.PlayerTransform;
            _cameraMovement.PlayerTransform = transform;
        }

        // Step 4: Start death animation (white fade + shake)
        yield return StartCoroutine(DeathAnimation());

        // Step 5: Save score to PlayerPrefs
        if (_score != null)
        {
            PlayerPrefs.SetFloat("LastSessionScore", _score.CurrentScore);
            PlayerPrefs.Save();
        }

        // Step 6: Load scene 11
        SceneManager.LoadScene(11);
    }

    private void DestroyAllEnemies()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (GameObject enemy in enemies)
        {
            // Don't destroy the boss itself
            if (enemy != gameObject)
            {
                Destroy(enemy);
            }
        }
    }

    private IEnumerator DeathAnimation()
    {
        float elapsedTime = 0f;
        Vector3 originalPosition = transform.position;
        Color originalColor = _spriteRenderer.color;

        while (elapsedTime < _deathAnimationDuration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / _deathAnimationDuration;

            // Gradually turn white
            _spriteRenderer.color = Color.Lerp(originalColor, Color.white, progress);

            // Violent shaking effect
            float shakeX = Random.Range(-_shakeIntensity, _shakeIntensity) * progress;
            float shakeY = Random.Range(-_shakeIntensity, _shakeIntensity) * progress;
            transform.position = originalPosition + new Vector3(shakeX, shakeY, 0);

            yield return null;
        }

        // Restore original position
        transform.position = originalPosition;
    }

    private void OnDestroy()
    {
        // Restore camera focus if boss is destroyed and camera still exists
        if (_cameraMovement != null && _originalCameraTarget != null)
        {
            _cameraMovement.PlayerTransform = _originalCameraTarget;
        }
    }
}