using System.Collections;
using UnityEngine;

public class CircularProjectileAttack : MonoBehaviour
{
    [Header("Circular Projectile Attack")]
    [SerializeField] private int projectilesPerWave = 12;
    [SerializeField] private int waves = 3;
    [SerializeField] private float waveInterval = 0.4f;
    [SerializeField] private float projectileSpeed = 8f;
    [SerializeField] private GameObject projectilePrefab;

    private EnemyMovement movement;

    private void Awake()
    {
        movement = GetComponent<EnemyMovement>();
    }

    public void ExecuteAttack()
    {
        StartCoroutine(AttackCoroutine());
    }

    private IEnumerator AttackCoroutine()
    {
        bool wasWalking = movement != null ? movement.canWalk : false;
        if (movement != null) movement.SetCanWalk(false);

        for (int wave = 0; wave < waves; wave++)
        {
            float angleStep = 360f / projectilesPerWave;
            
            for (int i = 0; i < projectilesPerWave; i++)
            {
                float angle = i * angleStep;
                Vector2 direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                
                if (projectilePrefab != null)
                {
                    GameObject projectile = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
                    
                    Rigidbody2D projectileRb = projectile.GetComponent<Rigidbody2D>();
                    if (projectileRb != null)
                    {
                        projectileRb.linearVelocity = direction * projectileSpeed;
                    }
                    
                    float angleDeg = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    projectile.transform.rotation = Quaternion.Euler(0, 0, angleDeg);
                }
            }
            
            if (wave < waves - 1)
            {
                yield return new WaitForSeconds(waveInterval);
            }
        }

        if (movement != null) movement.SetCanWalk(wasWalking);
    }
}