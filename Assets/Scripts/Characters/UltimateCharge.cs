using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UltimateCharge : MonoBehaviour
{
    [SerializeField] float _maxCharge;
    [SerializeField] float _currentCharge;
    [SerializeField] float _chargeInterval = 1f; // Time in seconds between passive charge increases

    private float _chargeTimer = 0f;
    private bool _isMaxChargeReached = false;
    private HealthController _playerHealth;
    private float _previousHealth;

    void Start()
    {
        // Find the player's HealthController
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            _playerHealth = player.GetComponent<HealthController>();
            if (_playerHealth != null)
            {
                _previousHealth = _playerHealth.RemainingHealthPercentage * _playerHealth.GetMaximumHealth();
            }
        }

        // Initialize charge state
        _isMaxChargeReached = (_currentCharge >= _maxCharge);
    }

    public float ultPrecent()
    {
        return _currentCharge / _maxCharge;
    }

    void Update()
    {
        // Only charge if not at max
        if (!_isMaxChargeReached)
        {
            // Passive charging over time
            _chargeTimer += Time.deltaTime;
            if (_chargeTimer >= _chargeInterval)
            {
                _currentCharge += 1;
                _chargeTimer = 0f;
                CheckMaxCharge();
            }
        }
    }

    // Call this method when player deals damage to enemies
    public void AddChargeFromDamageDealt(float damageAmount)
    {
        if (!_isMaxChargeReached)
        {
            _currentCharge += damageAmount;
            CheckMaxCharge();
        }
    }

    private void CheckMaxCharge()
    {
        Debug.Log("Ultimate Charge: " + _currentCharge);
        if (_currentCharge >= _maxCharge)
        {
            _currentCharge = _maxCharge;
            _isMaxChargeReached = true;
        }
    }

    // Public method to check if ultimate is ready
    public bool IsUltimateReady()
    {
        return _isMaxChargeReached;
    }

    // Public method to reset charge after using ultimate
    public void ResetCharge()
    {
        _currentCharge = 0f;
        _isMaxChargeReached = false;
        _chargeTimer = 0f;
    }

    // Helper method to get current charge percentage (optional)
    public float GetChargePercentage()
    {
        return _currentCharge / _maxCharge;
    }
    public void ChargeToMax()
{
    _currentCharge = _maxCharge;
    CheckMaxCharge();
}
}