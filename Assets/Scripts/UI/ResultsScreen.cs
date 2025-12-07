using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

public class ResultsScreen : MonoBehaviour
{
    [SerializeField] private Sprite[] characterSprites;
    [SerializeField] private RawImage charUsedImage;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private float scoreCountUpSpeed = 800f; // points per second
    private int SceneAfterCharSelect;

    public void ContinueGame()
    {
        if (PlayerPrefs.GetInt("StoryMode") == 1)
        {
            if (SceneAfterCharSelect >= 5)
            {
                SceneManager.LoadScene(12);
            }
            PlayerPrefs.SetInt("SceneAfterCharSelect", SceneAfterCharSelect + 1);
            SceneManager.LoadScene(1);
        }
        else
        {
            SceneManager.LoadScene(0);
        }
    }

    void Awake()
    {
        SceneAfterCharSelect = PlayerPrefs.GetInt("SceneAfterCharSelect");
        // Set character sprite based on SelectedCharacter
        int selectedChar = PlayerPrefs.GetInt("SelectedCharacter", 0);
        if (characterSprites.Length > selectedChar && charUsedImage != null)
        {
            charUsedImage.texture = characterSprites[selectedChar].texture;
        }

        // Start score count-up coroutine
        float targetScore = PlayerPrefs.GetFloat("LastSessionScore", 0f);
        if (scoreText != null)
        {
            StartCoroutine(CountUpScore(targetScore));
        }
    }

    private IEnumerator CountUpScore(float targetScore)
    {
        float currentScore = 0f;
        
        while (currentScore < targetScore)
        {
            currentScore += scoreCountUpSpeed * Time.deltaTime;
            currentScore = Mathf.Min(currentScore, targetScore);
            scoreText.text = Mathf.FloorToInt(currentScore).ToString();
            yield return null;
        }
    }
}
