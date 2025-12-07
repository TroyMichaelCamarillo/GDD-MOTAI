using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using TMPro;

public class NPC : MonoBehaviour
{
    [Header("NPC Data")]
    // All NPC-specific data should live in NPCData to avoid duplication/confusion
    public NPCData npcData;

    // UI prompt GameObject to show the interact hint (text will be updated with key)
    public GameObject interactPrompt;
    // Key used to interact with this NPC (changeable per-NPC)
    public KeyCode interactKey = KeyCode.Y;
    public bool playerIsClose;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (interactPrompt != null)
            interactPrompt.SetActive(false);

        if (npcData == null)
            Debug.LogWarning($"NPC '{gameObject.name}' has no NPCData assigned. Create an NPCData asset and assign it to this NPC.");

        // Update interact prompt text (if it contains a Text or TextMeshProUGUI child)
        if (interactPrompt != null)
        {
            var textComp = interactPrompt.GetComponentInChildren<Text>(true);
            if (textComp != null)
            {
                textComp.text = $"Press \'{interactKey.ToString()}\' to interact";
            }
            else
            {
                var tmp = interactPrompt.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null)
                    tmp.text = $"Press \'{interactKey.ToString()}\' to interact";
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKeyDown(interactKey) && playerIsClose)
        {
            if (DialogueManager.Instance == null)
            {
                Debug.LogWarning("No DialogueManager found in scene. Add one and assign the UI references.");
                return;
            }

            // If this NPC is currently the owner, close; otherwise open via manager
            if (DialogueManager.Instance.IsOpen && DialogueManager.Instance.CurrentNPC == this)
            {
                DialogueManager.Instance.Close();
            }
            else
            {
                DialogueManager.Instance.Open(this);
            }
        }
    }

    // Note: Dialogue opening/typing/advance/close is handled by `DialogueManager`.
    // NPC only provides `npcData` and interact prompt; interaction is triggered in Update.

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerIsClose = true;
            if (interactPrompt != null)
                interactPrompt.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerIsClose = false;
            // if manager owns this dialogue, tell it to close; otherwise just hide prompt
            if (DialogueManager.Instance != null && DialogueManager.Instance.CurrentNPC == this)
                DialogueManager.Instance.Close();
            if (interactPrompt != null)
                interactPrompt.SetActive(false);
        }
    }
}
