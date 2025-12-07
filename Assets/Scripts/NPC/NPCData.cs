using UnityEngine;

[CreateAssetMenu(fileName = "NPCData", menuName = "EarthenReverie/NPC Data", order = 0)]
public class NPCData : ScriptableObject
{
    [Header("Identification")]
    public string npcName;
    public Sprite npcPortrait;

    [Header("Dialogue")]
    [TextArea(3, 20)]
    public string[] dialogue;
}
