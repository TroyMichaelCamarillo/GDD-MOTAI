using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("UI References")]
    public GameObject dialoguePanel;
    public Text dialogueText;
    public TextMeshProUGUI dialogueTextTMP;
    public Button continueButton;
    public Button fastForwardButton;
    public Text nameText;
    public TextMeshProUGUI nameTextTMP;
    public Image portraitImage;

    [Header("Typing")]
    public float wordSpeed = 0.02f;

    // runtime state
    private string[] dialogue;
    private int index = 0;
    private Coroutine typingRoutine;
    private NPC currentNPC;

    public bool IsOpen => dialoguePanel != null && dialoguePanel.activeInHierarchy;
    public NPC CurrentNPC => currentNPC;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
        if (continueButton != null)
            continueButton.gameObject.SetActive(false);
        if (fastForwardButton != null)
            fastForwardButton.gameObject.SetActive(false);
        if (continueButton != null)
        {
            // Replace the entire onClick event to remove any persistent inspector bindings
            continueButton.onClick = new Button.ButtonClickedEvent();
            continueButton.onClick.AddListener(NextLine);
        }
        if (fastForwardButton != null)
        {
            fastForwardButton.onClick = new Button.ButtonClickedEvent();
            fastForwardButton.onClick.AddListener(FastForward);
        }
    }

    public void Open(NPC npc)
    {
        if (npc == null)
        {
            Debug.LogWarning("DialogueManager.Open called with null NPC");
            return;
        }

        // If another NPC is open, close it first
        if (currentNPC != null && currentNPC != npc)
        {
            Close();
        }

        currentNPC = npc;

        // Require NPCData to centralize NPC content
        if (npc.npcData == null)
        {
            Debug.LogWarning($"DialogueManager: NPC '{npc.gameObject.name}' has no NPCData assigned. Assign an NPCData asset to this NPC.");
            currentNPC = null;
            return;
        }

        dialogue = npc.npcData.dialogue;
        SetNameAndPortrait(npc.npcData.npcName, npc.npcData.npcPortrait);

        if (dialogue == null || dialogue.Length == 0)
        {
            Debug.LogWarning($"DialogueManager: NPC '{npc.gameObject.name}' has empty dialogue in its NPCData.");
            currentNPC = null;
            return;
        }

        index = 0;
        if (dialogueText != null) dialogueText.text = "";
        if (dialogueTextTMP != null) dialogueTextTMP.text = "";

        if (npc.interactPrompt != null)
            npc.interactPrompt.SetActive(false);

        if (dialoguePanel != null)
            dialoguePanel.SetActive(true);

        StartTyping();
    }

    private void SetNameAndPortrait(string name, Sprite portrait)
    {
        if (nameText != null) nameText.text = name;
        if (nameTextTMP != null) nameTextTMP.text = name;
        if (portraitImage != null && portrait != null) portraitImage.sprite = portrait;
    }

    private void StartTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        typingRoutine = StartCoroutine(Typing());
    }

    private IEnumerator Typing()
    {
        // hide continue while typing, show fast-forward if available
        if (continueButton != null) continueButton.gameObject.SetActive(false);
        if (fastForwardButton != null) fastForwardButton.gameObject.SetActive(true);

        string line = dialogue[index];
        if (dialogueTextTMP != null)
        {
            dialogueTextTMP.text = "";
            foreach (char c in line.ToCharArray())
            {
                dialogueTextTMP.text += c;
                yield return new WaitForSeconds(wordSpeed);
            }
        }
        else if (dialogueText != null)
        {
            dialogueText.text = "";
            foreach (char c in line.ToCharArray())
            {
                dialogueText.text += c;
                yield return new WaitForSeconds(wordSpeed);
            }
        }
        else
        {
            yield break;
        }

        // show continue when full line typed and hide fast-forward
        if (fastForwardButton != null) fastForwardButton.gameObject.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(true);
    }

    public void NextLine()
    {
        Debug.Log("DialogueManager.NextLine() called");
        if (dialogue == null) return;
        if (index < dialogue.Length - 1)
        {
            index++;
            StartTyping();
        }
        else
        {
            Close();
        }
    }

    // Called by the fast-forward button: if typing, complete the current line immediately;
    // otherwise, behave like continue (advance to next line).
    public void FastForward()
    {
        Debug.Log("DialogueManager.FastForward() called");
        if (dialogue == null) return;

        if (typingRoutine != null)
        {
            // stop typing and show the full current line
            StopCoroutine(typingRoutine);
            typingRoutine = null;

            string fullLine = dialogue[index];
            if (dialogueTextTMP != null)
                dialogueTextTMP.text = fullLine;
            else if (dialogueText != null)
                dialogueText.text = fullLine;

            // hide fast-forward and show continue
            if (fastForwardButton != null) fastForwardButton.gameObject.SetActive(false);
            if (continueButton != null) continueButton.gameObject.SetActive(true);
        }
        else
        {
            // no typing in progress -> advance
            NextLine();
        }
    }

    public void Close()
    {
        Debug.Log("DialogueManager.Close() called");
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        // re-show interact prompt for the owning NPC if still near
        if (currentNPC != null && currentNPC.interactPrompt != null && currentNPC.playerIsClose)
            currentNPC.interactPrompt.SetActive(true);

        currentNPC = null;
        dialogue = null;
    }
}
