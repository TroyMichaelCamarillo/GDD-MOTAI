using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawnHandler : MonoBehaviour
{
    [Header("Barrier Settings")]
    [SerializeField] private GameObject frontBarrier; // Barrier to activate when player enters
    [SerializeField] private GameObject exitBarrier;  // Barrier to deactivate when all waves are cleared

    [Header("Spawn Area")]
    [SerializeField] private BoxCollider2D spawnArea; // Area where enemies will spawn

    [Header("Enemy Settings")]
    [SerializeField] private GameObject[] enemyPrefabs; // Array of all enemy prefabs

    [Header("Wave Settings")]
    [SerializeField] private int enemiesPerWave = 5;
    [SerializeField] private int numberOfWaves = 3;
    [SerializeField] private WaveEnemyVariation[] waveEnemyVariations; // Which enemies can spawn in each wave

    [System.Serializable]
    public class WaveEnemyVariation
    {
        public bool[] allowedEnemyIndices; // Check which enemy prefabs are allowed (index corresponds to enemyPrefabs array)
    }

    private List<GameObject> currentWaveEnemies = new List<GameObject>();
    private int currentWave = 0;
    private bool spawningActive = false;
    private bool playerTriggered = false;

    private void Start()
    {
        // Validate that waveEnemyVariations matches numberOfWaves
        if (waveEnemyVariations.Length != numberOfWaves)
        {
            Debug.LogWarning("Wave enemy variations count doesn't match number of waves! Adjusting...");
            System.Array.Resize(ref waveEnemyVariations, numberOfWaves);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !playerTriggered)
        {
            playerTriggered = true;
            StartSpawning();
        }
    }

    private void StartSpawning()
    {
        // Activate the front barrier
        if (frontBarrier != null)
            frontBarrier.SetActive(true);

        spawningActive = true;
        currentWave = 0;
        StartNextWave();
    }

    private void StartNextWave()
    {
        if (currentWave >= numberOfWaves)
        {
            AllWavesCleared();
            return;
        }

        currentWaveEnemies.Clear();
        SpawnWave(currentWave);
        currentWave++;
    }

    private void SpawnWave(int waveIndex)
    {
        if (waveIndex < 0 || waveIndex >= waveEnemyVariations.Length)
        {
            Debug.LogError("Invalid wave index: " + waveIndex);
            return;
        }

        for (int i = 0; i < enemiesPerWave; i++)
        {
            // Get random position within spawn area
            Vector2 spawnPosition = GetRandomSpawnPosition();

            // Get random enemy from allowed variations for this wave
            GameObject enemyToSpawn = GetRandomEnemyForWave(waveIndex);

            if (enemyToSpawn != null)
            {
                GameObject spawnedEnemy = Instantiate(enemyToSpawn, spawnPosition, Quaternion.identity);
                currentWaveEnemies.Add(spawnedEnemy);
            }
        }
    }

    private Vector2 GetRandomSpawnPosition()
    {
        if (spawnArea == null)
        {
            Debug.LogError("Spawn area not assigned!");
            return transform.position;
        }

        Bounds bounds = spawnArea.bounds;
        float randomX = Random.Range(bounds.min.x, bounds.max.x);
        float randomY = Random.Range(bounds.min.y, bounds.max.y);

        return new Vector2(randomX, randomY);
    }

    private GameObject GetRandomEnemyForWave(int waveIndex)
    {
        if (enemyPrefabs.Length == 0)
        {
            Debug.LogError("No enemy prefabs assigned!");
            return null;
        }

        // Create list of allowed enemies for this wave
        List<GameObject> allowedEnemies = new List<GameObject>();
        WaveEnemyVariation variation = waveEnemyVariations[waveIndex];

        for (int i = 0; i < enemyPrefabs.Length; i++)
        {
            // Check if this enemy type is allowed in current wave
            if (i < variation.allowedEnemyIndices.Length && variation.allowedEnemyIndices[i])
            {
                allowedEnemies.Add(enemyPrefabs[i]);
            }
        }

        // If no specific enemies are allowed for this wave, use all enemies
        if (allowedEnemies.Count == 0)
        {
            Debug.LogWarning("No enemies allowed for wave " + waveIndex + ". Using all enemies as fallback.");
            allowedEnemies.AddRange(enemyPrefabs);
        }

        // Return random enemy from allowed list
        return allowedEnemies[Random.Range(0, allowedEnemies.Count)];
    }

    private void Update()
    {
        if (spawningActive && currentWaveEnemies.Count > 0)
        {
            // Remove null enemies (destroyed enemies) from the list
            currentWaveEnemies.RemoveAll(enemy => enemy == null);

            // Check if all enemies in current wave are defeated
            if (currentWaveEnemies.Count == 0)
            {
                StartNextWave();
            }
        }
    }

    private void AllWavesCleared()
    {
        spawningActive = false;
        
        // Deactivate the exit barrier
        if (exitBarrier != null)
            exitBarrier.SetActive(false);

        Debug.Log("All waves cleared! Player can progress.");
    }

    // Visual debug in scene view
    private void OnDrawGizmos()
    {
        // Draw spawn area
        if (spawnArea != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(spawnArea.bounds.center, spawnArea.bounds.size);
        }

        // Draw trigger area
        BoxCollider2D triggerCollider = GetComponent<BoxCollider2D>();
        if (triggerCollider != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position + (Vector3)triggerCollider.offset, triggerCollider.size);
        }
    }
}