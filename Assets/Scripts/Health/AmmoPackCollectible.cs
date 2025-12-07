using UnityEngine;
using System.Collections;

public class AmmoPackCollectible : MonoBehaviour
{
    [SerializeField] private float cooldownTime = 10f;

    private bool isAvailable = true;
    private Renderer[] renderers;
    private Collider2D collider2D;

    private void Start()
    {
        renderers = GetComponentsInChildren<Renderer>();
        collider2D = GetComponent<Collider2D>();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isAvailable) return;

        // Limit interaction to the player, just like the heal pack
        if (collision.GetComponent<MovementBase>() == null) return;

        if (TryRefillAmmo(collision.gameObject))
        {
            StartCoroutine(StartCooldown());
        }
    }

    private bool TryRefillAmmo(GameObject target)
    {
        bool refilled = false;

        if (target.TryGetComponent<PlayerShoot>(out var playerShoot))
        {
            if (playerShoot.GetCurrentMagazineSize() < playerShoot.GetMaxMagazineSize())
            {
                playerShoot.RefillMagazine();
                refilled = true;
            }
        }

        if (!refilled && target.TryGetComponent<PlayerAoe>(out var playerAoe))
        {
            if (playerAoe.CurrentAmmo < playerAoe.MaxAmmo)
            {
                playerAoe.RefillAmmo();
                refilled = true;
            }
        }

        return refilled;
    }

    private IEnumerator StartCooldown()
    {
        isAvailable = false;
        SetRenderersVisible(false);
        if (collider2D != null)
        {
            collider2D.enabled = false;
        }

        yield return new WaitForSeconds(cooldownTime);

        isAvailable = true;
        SetRenderersVisible(true);
        if (collider2D != null)
        {
            collider2D.enabled = true;
        }
    }

    private void SetRenderersVisible(bool visible)
    {
        if (renderers == null) return;

        foreach (Renderer renderer in renderers)
        {
            if (renderer != null)
            {
                renderer.enabled = visible;
            }
        }
    }
}
