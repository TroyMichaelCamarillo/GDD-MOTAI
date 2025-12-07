using UnityEngine;
using TMPro;
using System.Collections;

public class TextVisNovel : MonoBehaviour
{
    [SerializeField] 
    [TextArea(3, 10)]
    private string dialogueText = "Welcome to the visual novel text system!";
    [SerializeField] private float charRevealSpeed = 0.1f;
    
    private TextMeshProUGUI textComponent;
    private Coroutine revealCoroutine;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        textComponent = GetComponent<TextMeshProUGUI>();
        if (textComponent != null)
        {
            revealCoroutine = StartCoroutine(RevealTextCharByChar());
        }
    }

    // Update is called once per frame
    void Update()
    {
        // Skip text on click
        if (Input.GetMouseButtonDown(0) && revealCoroutine != null)
        {
            StopCoroutine(revealCoroutine);
            textComponent.text = dialogueText;
        }
    }

    private IEnumerator RevealTextCharByChar()
    {
        textComponent.text = "";
        
        foreach (char c in dialogueText)
        {
            textComponent.text += c;
            yield return new WaitForSeconds(charRevealSpeed);
        }
    }
}
