using System.Collections.Generic;
using UnityEngine;
using System.Linq;

/// <summary>
/// Attach to Characters (player/enemy). Holds active stat modifiers, ticks durations, applies HoT,
/// and exposes queries to compute final (modified) stats from base values.
/// </summary>
[RequireComponent(typeof(Collider2D))] // optional, just to hint it's a character component
public class StatModifierManager : MonoBehaviour
{
    [Tooltip("Optional reference to CharacterBase to apply flat health changes, heals, etc.")]
    public CharacterBase characterBase;

    // active modifiers keyed by template for quick lookup (or list to allow duplicates)
    private readonly List<StatModifierInstance> active = new List<StatModifierInstance>();

    // Events
    public System.Action OnStatsChanged; // subscribe to refresh UI or cached values

    private void Awake()
    {
        if (characterBase == null)
            characterBase = GetComponent<CharacterBase>();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    private void Tick(float dt)
    {
        if (active.Count == 0) return;

        float now = Time.time;
        // apply heal over time (and DoT)
        float totalHPS = active.Sum(inst => inst.template.healPerSecond * inst.stacks);

        if (Mathf.Abs(totalHPS) > 0f && characterBase != null)
        {
            characterBase.Heal(totalHPS * dt * GetHealingMultiplier());
        }

        // expire
        bool removedAny = false;
        for (int i = active.Count - 1; i >= 0; --i)
        {
            if (active[i].IsExpired)
            {
                active.RemoveAt(i);
                removedAny = true;
            }
        }

        if (removedAny) OnStatsChanged?.Invoke();
    }

    /// <summary>
    /// Apply a modifier. Returns the created/updated instance.
    /// </summary>
    public StatModifierInstance ApplyModifier(StatModifier mod)
    {
        if (mod == null) return null;
        float now = Time.time;

        // find existing instance for same template
        var existing = active.FirstOrDefault(x => x.template == mod);

        if (existing == null)
        {
            var inst = new StatModifierInstance(mod, now);
            active.Add(inst);
            OnStatsChanged?.Invoke();
            return inst;
        }
        else
        {
            if (mod.stackable)
            {
                existing.AddStack();
                existing.Refresh(now);
            }
            else
            {
                // refresh duration
                existing.Refresh(now);
            }
            OnStatsChanged?.Invoke();
            return existing;
        }
    }

    /// <summary>
    /// Remove instances from this template (optionally remove all stacks).
    /// </summary>
    public void RemoveModifier(StatModifier mod)
    {
        active.RemoveAll(i => i.template == mod);
        OnStatsChanged?.Invoke();
    }

    public void ClearAllModifiers()
    {
        active.Clear();
        OnStatsChanged?.Invoke();
    }

    // ---- Queries: multipliers and flat sums ----

    public float GetMoveSpeedMultiplier()
    {
        return active.Aggregate(1f, (acc, inst) => acc * inst.template.moveSpeedMultiplier);
    }

    public float GetProjectileSpeedMultiplier()
    {
        return active.Aggregate(1f, (acc, inst) => acc * inst.template.projectileSpeedMultiplier);
    }

    public float GetDamageMultiplier()
    {
        return active.Aggregate(1f, (acc, inst) => acc * inst.template.damageMultiplier);
    }

    /// <summary>
    /// Multiply applied to incoming damage. <1 reduces damage taken, >1 increases damage taken.
    /// </summary>
    public float GetDamageTakenMultiplier()
    {
        return active.Aggregate(1f, (acc, inst) => acc * inst.template.damageTakenMultiplier);
    }

    public float GetHealingMultiplier()
    {
        return active.Aggregate(1f, (acc, inst) => acc * inst.template.healingMultiplier);
    }

    public int GetFlatMaxHealth()
    {
        return active.Sum(inst => inst.template.flatMaxHealth * inst.stacks);
    }

    public int GetFlatAttack()
    {
        return active.Sum(inst => inst.template.flatAttack * inst.stacks);
    }

    // Helpers to get modified values from a base input:
    public float GetModifiedMoveSpeed(float baseSpeed) => baseSpeed * GetMoveSpeedMultiplier();
    public float GetModifiedProjectileSpeed(float baseSpeed) => baseSpeed * GetProjectileSpeedMultiplier();
    public float GetModifiedDamage(float baseDamage) => baseDamage * GetDamageMultiplier();
    public float GetModifiedIncomingDamage(float baseDamage) => baseDamage * GetDamageTakenMultiplier();
    public int GetModifiedMaxHealth(int baseMaxHealth) => baseMaxHealth + GetFlatMaxHealth();
    public int GetModifiedAttack(int baseAttack) => baseAttack + GetFlatAttack();

    // Expose active instances for UI/inspection
    public IReadOnlyList<StatModifierInstance> ActiveModifiers => active.AsReadOnly();
}
