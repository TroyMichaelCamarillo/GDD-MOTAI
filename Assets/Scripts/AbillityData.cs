using UnityEngine;

[CreateAssetMenu(menuName = "Game/Ability Data")]
public class AbilityData : ScriptableObject
{
    public string abilityName;
    public float cooldown = 5f;
    public float energyCost = 20f;
    public float damage = 10f;
    public GameObject effectPrefab; // optional VFX or projectile prefab
    public float duration = 0f; // for channel/aoe abilities
}
