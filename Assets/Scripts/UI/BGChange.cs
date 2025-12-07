using UnityEngine;
using UnityEngine.UI;

public class BGChange : MonoBehaviour
{
    [SerializeField] private Sprite[] backgroundSprites;
    private Image backgroundImage;

    void Start()
    {
        backgroundImage = GetComponent<Image>();
        
        if (backgroundSprites != null && backgroundSprites.Length > 0)
        {
            // Randomly select a sprite from the array
            int randomIndex = Random.Range(0, backgroundSprites.Length);
            backgroundImage.sprite = backgroundSprites[randomIndex];
        }
        else
        {
            Debug.LogWarning("No background sprites assigned!");
        }
    }
}