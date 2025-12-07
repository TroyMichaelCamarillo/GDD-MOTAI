using UnityEngine;
using TMPro;

public class SelectCharacter : MonoBehaviour
{
    [SerializeField] private int characterArrayItem;
    
    // Text fields for UI elements
    [SerializeField] private string charName;
    [SerializeField] private string primaryTitle;
    [SerializeField] private string primaryDesc;
    [SerializeField] private string altTitle;
    [SerializeField] private string altDesc;
    [SerializeField] private string skillTitle;
    [SerializeField] private string skillDesc;
    [SerializeField] private string ultTitle;
    [SerializeField] private string ultDesc;
    
    // Sprite fields for character preview and background
    [SerializeField] private Sprite charPrevSprite;
    [SerializeField] private Sprite bgSprite;

    private void OnMouseDown()
    {
        // Save the selected character
        PlayerPrefs.SetInt("SelectedCharacter", characterArrayItem);
        Debug.Log(PlayerPrefs.GetInt("SelectedCharacter"));
        
        // Update all UI elements and sprites
        UpdateUIElements();
    }

    private void UpdateUIElements()
    {
        // Find and update all text elements
        UpdateTextElement("CharName", charName);
        UpdateTextElement("PrimaryTitle", primaryTitle);
        UpdateTextElement("PrimaryDesc", primaryDesc);
        UpdateTextElement("AltTitle", altTitle);
        UpdateTextElement("AltDesc", altDesc);
        UpdateTextElement("SkillTitle", skillTitle);
        UpdateTextElement("SkillDesc", skillDesc);
        UpdateTextElement("UltTitle", ultTitle);
        UpdateTextElement("UltDesc", ultDesc);
        
        // Find and update sprite elements
        UpdateSpriteElement("CharPrev", charPrevSprite);
        UpdateSpriteElement("BG", bgSprite);
    }

    private void UpdateTextElement(string gameObjectName, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        
        GameObject textObject = GameObject.Find(gameObjectName);
        if (textObject != null)
        {
            TextMeshProUGUI textComponent = textObject.GetComponent<TextMeshProUGUI>();
            if (textComponent != null)
            {
                textComponent.text = text;
            }
        }
    }

    private void UpdateSpriteElement(string gameObjectName, Sprite sprite)
    {
        if (sprite == null) return;
        
        GameObject spriteObject = GameObject.Find(gameObjectName);
        if (spriteObject != null)
        {
            SpriteRenderer spriteRenderer = spriteObject.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
            }
        }
    }
}