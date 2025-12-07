using UnityEngine;

[CreateAssetMenu(menuName = "Game/Stat Modifier")]
public class StatModifier : ScriptableObject
{
    [Header("General")]
    public string modifierName = "New Modifier";
    [Tooltip("Duration in seconds. 0 = instant / permanent until removed.")]
    public float duration = 5f;
    public bool isDebuff = false;
    [Tooltip("If true, repeated applications will stack. If false, applying while active will refresh duration.")]
    public bool stackable = false;
    [Tooltip("Optional maximum stacks when stackable")]
    public int maxStacks = 1;

    [Header("Multipliers (default 1.0)")]
    public float moveSpeedMultiplier = 1f;
    public float projectileSpeedMultiplier = 1f;
    public float damageMultiplier = 1f;            // multiplies outgoing attack damage
    public float damageTakenMultiplier = 1f;       // multiplies incoming damage (less than 1 = damage reduction)
    public float healingMultiplier = 1f;           // multiply healing applied to this unit

    [Header("FlatAdds (default 0)")]
    public int flatMaxHealth = 0;                  // add to max health
    public int flatAttack = 0;                     // add flat ATK (used by attack formulas)

    [Header("Over Time")]
    [Tooltip("Heals per second while active (can be negative for DoT)")]
    public float healPerSecond = 0f;

    [Header("Optional tags")]
    public string sourceTag; // e.g., "BuffFromSkillX" - optional for filtering/removal
}
