using UnityEngine;
public class ProjectileDamage : MonoBehaviour
{
    public int damageAmount = 5;

    void OnCollisionEnter2D(Collision2D collision)
    {
        // If hitting something other than shield, check if it's player
        if (!collision.gameObject.CompareTag("Shield") && collision.gameObject.CompareTag("Player"))
        {
            HealthController playerHealth = collision.gameObject.GetComponent<HealthController>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damageAmount);
            }
            Destroy(gameObject);
        }
    }
}