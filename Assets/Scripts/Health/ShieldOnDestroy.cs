using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShieldOnDestroy : MonoBehaviour
{
    private LancevilleShield _owner;
    private HealthController _healthController;

    public void Initialize(LancevilleShield owner)
    {
        _owner = owner;
        _healthController = GetComponent<HealthController>();
    }

    void Update()
    {
        // Check if shield has been destroyed (health reached zero)
        if (_healthController != null && _healthController.RemainingHealthPercentage <= 0)
        {
            _owner.ShieldDestroyed();
            Destroy(gameObject);
        }
    }
}