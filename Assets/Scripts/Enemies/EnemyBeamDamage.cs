using UnityEngine;

public class EnemyBeamDamage : MonoBehaviour
{
    [SerializeField] private float damage = 1f;
    [SerializeField] private float damageInterval = 0.15f;
    
    private float _damageTimer;
    private bool _isActive = true;

    void Update()
    {
        if (!_isActive) return;
        
        // Count down damage timer
        if (_damageTimer > 0)
        {
            _damageTimer -= Time.deltaTime;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!_isActive) return;
        
        // Check if colliding with player
        if (other.CompareTag("Player"))
        {
            DealDamage(other.gameObject);
        }
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (!_isActive) return;
        
        // Check if colliding with player and damage timer is ready
        if (other.CompareTag("Player") && _damageTimer <= 0)
        {
            DealDamage(other.gameObject);
        }
    }

    private void DealDamage(GameObject player)
    {
        HealthController healthController = player.GetComponent<HealthController>();
        if (healthController != null)
        {
            healthController.TakeDamage(damage);
            _damageTimer = damageInterval; // Reset timer
        }
    }

    // Call this when the beam should stop dealing damage
    public void DeactivateBeam()
    {
        _isActive = false;
    }
}