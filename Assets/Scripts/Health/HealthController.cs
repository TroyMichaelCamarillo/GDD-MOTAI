using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EarthenReverie.Utility;

public class HealthController : MonoBehaviour
{
    // Global pop-up hooks to avoid hard dependencies
    public static event System.Action<Vector3, float> OnDamaged;
    public static event System.Action<Vector3, float> OnHealed;
    [SerializeField]
    private float _currentHealth;
    [SerializeField]
    private float _maximumHealth;
    
    // Add these variables for flashing effect
    [SerializeField]
    private SpriteRenderer _spriteRenderer;
    [SerializeField]
    private float _flashDuration = 0.1f;
    private Color _originalColor;

    void Start()
    {
        // Get the SpriteRenderer if not set in inspector
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }
        
        // Store the original color
        if (_spriteRenderer != null)
        {
            _originalColor = _spriteRenderer.color;
        }
    }

    public float RemainingHealthPercentage
    {
        get
        {
            return _currentHealth / _maximumHealth;
        }
    }

    public float GetCurrentHealth()
    {
        return _currentHealth;
    }
    
    public float GetMaximumHealth()
    {
        return _maximumHealth;
    }
    
    public void TakeDamage(float damageAmount)
    {
        // Check for invulnerability from ExaAltfire OR ExaUlt
        ExaAltfire invischeck = GetComponent<ExaAltfire>();
        ExaUlt ultcheck = GetComponent<ExaUlt>();
        BossEntrance phaseCheck = GetComponent<BossEntrance>();
        if ((invischeck != null && invischeck.IsInvulnerable()) || (ultcheck != null && ultcheck.IsInvulnerable())  || (phaseCheck != null && !phaseCheck.phaseStart))
        {
            return; // Don't take damage if invulnerable from either source
        }
        
        if (_currentHealth == 0)
        {
            return;
        }
        
        _currentHealth -= damageAmount;

        if (_currentHealth < 0)
        {
            _currentHealth = 0;
        }
        // Broadcast global damage event for floating numbers
        OnDamaged?.Invoke(transform.position, damageAmount);
        
        // Flash red when taking damage
        if (_spriteRenderer != null)
        {
            StartCoroutine(FlashSprite(Color.red));
        }
        
        UltimateCharge ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        if (ultimateCharge != null)
        {
            ultimateCharge.AddChargeFromDamageDealt(damageAmount);
        }
    }

    // Take damage without contributing to UltimateCharge gain (used by certain skills like Tesla ultimate)
    public void TakeDamageNoUltimateCharge(float damageAmount)
    {
        // Check for invulnerability from ExaAltfire OR ExaUlt
        ExaAltfire invischeck = GetComponent<ExaAltfire>();
        ExaUlt ultcheck = GetComponent<ExaUlt>();
        BossEntrance phaseCheck = GetComponent<BossEntrance>();
        if ((invischeck != null && invischeck.IsInvulnerable()) || (ultcheck != null && ultcheck.IsInvulnerable())  || (phaseCheck != null && !phaseCheck.phaseStart))
        {
            return; // Don't take damage if invulnerable from either source
        }
        
        if (_currentHealth == 0)
        {
            return;
        }
        
        _currentHealth -= damageAmount;

        if (_currentHealth < 0)
        {
            _currentHealth = 0;
        }
        // Broadcast global damage event for floating numbers
        OnDamaged?.Invoke(transform.position, damageAmount);
        
        // Flash red when taking damage
        if (_spriteRenderer != null)
        {
            StartCoroutine(FlashSprite(Color.red));
        }
        // NOTE: Intentionally do NOT add to UltimateCharge here.
    }
    
    public void AddHealth(float healAmount)
    {
        if (_currentHealth == _maximumHealth)
        {
            return;
        }
        
        _currentHealth += healAmount;
        if (_currentHealth > _maximumHealth)
        {
            _currentHealth = _maximumHealth;
        }
        // Broadcast global heal event for floating numbers
        OnHealed?.Invoke(transform.position, healAmount);
        
        // Flash green when healing
        if (_spriteRenderer != null)
        {
            StartCoroutine(FlashSprite(Color.green));
        }
    }

    // Add this method to the HealthController class
    public void SetHealth(float health)
    {
        _currentHealth = Mathf.Clamp(health, 0, _maximumHealth);
    }
    
    // Add this coroutine for the flashing effect
    private IEnumerator FlashSprite(Color flashColor)
    {
        if (_spriteRenderer != null)
        {
            _spriteRenderer.color = flashColor;
            yield return new WaitForSeconds(_flashDuration);
            _spriteRenderer.color = _originalColor;
        }
    }
}