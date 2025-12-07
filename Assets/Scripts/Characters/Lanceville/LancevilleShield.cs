using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class LancevilleShield : MonoBehaviour
{
    [Header("Shield Settings")]
    [SerializeField] private GameObject shieldPrefab;
    [SerializeField] private float _shieldHealthMax = 25f;
    [SerializeField] private float _cooldownTime = 8f;
    [SerializeField] private Transform _holdPoint;

    [Header("References")]
    [SerializeField] private PlayerShoot _playerShoot;

    private GameObject _currentShieldInstance;
    private float _currentShieldHealth;
    private bool isOnCooldown = false;
    private bool _isShieldDestroyed = false;

    private void Start()
    {
        _currentShieldHealth = _shieldHealthMax;
        
        // Auto-get PlayerShoot if not assigned
        if (_playerShoot == null)
            _playerShoot = GetComponent<PlayerShoot>();
    }

    private void OnSkill(InputValue inputValue)
    {
        // Only throw on button press (not release) and if not on cooldown
        if (inputValue.isPressed && !isOnCooldown)
        {
            if (_currentShieldInstance == null)
            {
                DeployShield();
            }
            else
            {
                RecallShield();
            }
        }
    }

    private void DeployShield()
    {
        // Instantiate shield at hold point
        _currentShieldInstance = Instantiate(shieldPrefab, _holdPoint.position, _holdPoint.rotation, _holdPoint);
        
        // Set up shield health
        HealthController shieldHealth = _currentShieldInstance.GetComponent<HealthController>();
        if (shieldHealth != null)
        {
            shieldHealth.SetHealth(_currentShieldHealth);
        }

        // Initialize ShieldOnDestroy component
        ShieldOnDestroy shieldOnDestroy = _currentShieldInstance.GetComponent<ShieldOnDestroy>();
        if (shieldOnDestroy != null)
        {
            shieldOnDestroy.Initialize(this);
        }

        // Disable player shooting
        if (_playerShoot != null)
        {
            _playerShoot.SetCanShoot(false);
        }
    }

    private void RecallShield()
    {
        if (_currentShieldInstance == null) return;

        // Store current shield health before destroying
        HealthController shieldHealth = _currentShieldInstance.GetComponent<HealthController>();
        if (shieldHealth != null)
        {
            _currentShieldHealth = shieldHealth.RemainingHealthPercentage * _shieldHealthMax;
        }

        Destroy(_currentShieldInstance);
        _currentShieldInstance = null;

        // Enable player shooting
        if (_playerShoot != null)
        {
            _playerShoot.SetCanShoot(true);
        }
    }

    public void ShieldDestroyed()
    {
        _currentShieldInstance = null;
        _currentShieldHealth = 0;
        _isShieldDestroyed = true;
        StartCoroutine(Cooldown());

        // Enable player shooting
        if (_playerShoot != null)
        {
            _playerShoot.SetCanShoot(true);
        }
    }

    private IEnumerator Cooldown()
    {
        isOnCooldown = true;
        yield return new WaitForSeconds(_cooldownTime);
        isOnCooldown = false;

        // Reset shield health to max after cooldown if it was destroyed
        if (_isShieldDestroyed)
        {
            _currentShieldHealth = _shieldHealthMax;
            _isShieldDestroyed = false;
        }
    }
}