using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(StatModifierManager))]
public abstract class CharacterBase : MonoBehaviour
{
    [Header("Base Health (baseMaxHealth is the 'flat' base used by modifiers)")]
    [SerializeField] protected int baseMaxHealth = 100;   // flat base (int because player requested ints for flat stats)
    protected float maxHealth;     // actual runtime max health (base + flat modifiers)
    protected float currentHealth;

    [Header("Basic Attack")]
    [Tooltip("Damage per shot (base). This is treated as a float base and can be modified by StatModifierManager.")]
    [SerializeField] protected float basicDamage = 10f;
    [Tooltip("Rounds per second")]
    [SerializeField] protected float roundsPerSecond = 1f; // rps
    [SerializeField] protected int magazineSize = 6;
    [SerializeField] protected float reloadTime = 1.5f;
    protected int currentAmmo;
    protected float lastFireTime = -Mathf.Infinity;

    protected float FireInterval => roundsPerSecond <= 0f ? Mathf.Infinity : 1f / roundsPerSecond;

    [Header("Abilities (Data)")]
    [SerializeField] protected AbilityData ability1;
    [SerializeField] protected AbilityData ability2;

    [Header("Ultimate")]
    public const float ULTIMATE_ENERGY_COST = 100f; // shared constant (change if global constant needed)
    [SerializeField] protected float maxEnergy = 100f; // max energy (can be used together with stat modifiers if desired)
    protected float currentEnergy;

    // cooldown trackers
    protected float nextAbility1Time;
    protected float nextAbility2Time;

    // Stat modifier manager reference
    protected StatModifierManager statManager;

    #region Unity lifecycle
    protected virtual void Awake()
    {
        // ensure stat manager exists
        statManager = GetComponent<StatModifierManager>();

        // initialize base-derived hp values
        RecalculateStatsFromModifiers(initial: true);

        // ammo and energy
        currentAmmo = magazineSize;
        currentEnergy = 0f;

        // subscribe to stat changes so we can update runtime maxHealth / other dependent values
        if (statManager != null)
            statManager.OnStatsChanged += OnStatModifiersChanged;
    }

    protected virtual void OnDestroy()
    {
        if (statManager != null)
            statManager.OnStatsChanged -= OnStatModifiersChanged;
    }

    protected virtual void Update()
    {
        // placeholder for passive energy regen or other per-frame actions
    }
    #endregion

    #region Stat integration & helpers
    /// <summary>
    /// Called by Awake and whenever stat modifiers change. Recomputes maxHealth and adjusts currentHealth proportionally.
    /// </summary>
    protected virtual void OnStatModifiersChanged()
    {
        RecalculateStatsFromModifiers(initial: false);
    }

    protected void RecalculateStatsFromModifiers(bool initial)
    {
        // compute modified max health using statManager
        int flatAddedHealth = 0;
        if (statManager != null)
            flatAddedHealth = statManager.GetFlatMaxHealth();

        float newMax = baseMaxHealth + flatAddedHealth;
        // if you want to allow multipliers on maxHealth you can apply them here (currently flat only)
        // Keep currentHealth ratio when changing max
        if (initial)
        {
            maxHealth = newMax;
            currentHealth = maxHealth;
        }
        else
        {
            float prevMax = maxHealth;
            float prevPercent = prevMax > 0f ? (currentHealth / prevMax) : 1f;
            maxHealth = newMax;
            currentHealth = Mathf.Clamp(prevPercent * maxHealth, 0f, maxHealth);
        }
    }

    /// <summary>
    /// Get outgoing damage after damage multipliers/flat attack modifiers.
    /// Use this in subclasses when constructing projectiles or applying direct damage.
    /// </summary>
    protected float GetOutgoingDamage()
    {
        float dmg = basicDamage;
        if (statManager != null)
            dmg = statManager.GetModifiedDamage(basicDamage);
        // Add flat attack (int) if desired in formula: e.g., dmg += statManager.GetModifiedAttack(baseAttack)
        return dmg;
    }

    /// <summary>
    /// Given a projectile base speed, returns modified speed using stat manager.
    /// </summary>
    protected float GetModifiedProjectileSpeed(float projectileBaseSpeed)
    {
        if (statManager != null)
            return statManager.GetModifiedProjectileSpeed(projectileBaseSpeed);
        return projectileBaseSpeed;
    }

    #endregion

    #region Basic Attack API
    public bool CanFire()
    {
        return Time.time - lastFireTime >= FireInterval && currentAmmo > 0;
    }

    /// <summary>
    /// Attempt to fire the basic attack. Subclasses should call PerformBasicAttack which is abstract here.
    /// </summary>
    public virtual bool TryFire()
    {
        if (!CanFire()) return false;
        lastFireTime = Time.time;
        currentAmmo--;
        PerformBasicAttack();
        return true;
    }

    public virtual void StartReload()
    {
        StopAllCoroutines();
        StartCoroutine(ReloadCoroutine());
    }

    protected virtual IEnumerator ReloadCoroutine()
    {
        yield return new WaitForSeconds(reloadTime);
        currentAmmo = magazineSize;
    }

    /// <summary>
    /// Subclasses must implement the concrete attack behavior (spawn projectile, raycast hit, sfx).
    /// Use GetOutgoingDamage() and GetModifiedProjectileSpeed() helpers when needed.
    /// </summary>
    protected abstract void PerformBasicAttack();
    #endregion

    #region Abilities
    public bool CanUseAbility1()
    {
        return ability1 != null && Time.time >= nextAbility1Time && currentEnergy >= ability1.energyCost;
    }

    public bool UseAbility1()
    {
        if (!CanUseAbility1()) return false;
        currentEnergy -= ability1.energyCost;
        nextAbility1Time = Time.time + ability1.cooldown;
        OnUseAbility1();
        return true;
    }

    protected abstract void OnUseAbility1();

    public bool CanUseAbility2()
    {
        return ability2 != null && Time.time >= nextAbility2Time && currentEnergy >= ability2.energyCost;
    }

    public bool UseAbility2()
    {
        if (!CanUseAbility2()) return false;
        currentEnergy -= ability2.energyCost;
        nextAbility2Time = Time.time + ability2.cooldown;
        OnUseAbility2();
        return true;
    }

    protected abstract void OnUseAbility2();
    #endregion

    #region Ultimate
    public bool CanUseUltimate()
    {
        return currentEnergy >= ULTIMATE_ENERGY_COST;
    }

    public bool UseUltimate()
    {
        if (!CanUseUltimate()) return false;
        currentEnergy -= ULTIMATE_ENERGY_COST;
        OnUltimate();
        return true;
    }

    protected abstract void OnUltimate();
    #endregion

    #region Health / Energy
    /// <summary>
    /// Heal amount (float) — healing will be multiplied by any healing multipliers present in stat manager.
    /// </summary>
    public virtual void Heal(float amount)
    {
        float applied = amount;
        if (statManager != null)
            applied *= statManager.GetHealingMultiplier();

        currentHealth = Mathf.Min(currentHealth + applied, maxHealth);
        // Optionally fire events for UI
    }

    /// <summary>
    /// Damage is subject to damageTakenMultiplier from stat manager (less than 1 reduces incoming damage).
    /// </summary>
    public virtual void TakeDamage(float amount)
    {
        float incoming = amount;
        if (statManager != null)
            incoming *= statManager.GetDamageTakenMultiplier();

        currentHealth -= incoming;
        if (currentHealth <= 0f) Die();
        // Optionally fire events for UI
    }

    protected virtual void Die()
    {
        // default death: deactivate. Override for animations / pooling / respawn
        gameObject.SetActive(false);
    }

    public virtual void AddEnergy(float amount)
    {
        currentEnergy = Mathf.Clamp(currentEnergy + amount, 0f, maxEnergy);
    }
    #endregion

    #region Utilities / Introspection
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public int CurrentAmmo => currentAmmo;
    public float CurrentEnergy => currentEnergy;
    public int BaseMaxHealth => baseMaxHealth;
    #endregion
}
