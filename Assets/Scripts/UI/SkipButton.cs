using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SkipButton : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public void StartGame()
    {
        PlayerPrefs.SetInt("SceneAfterCharSelect", 5);
        PlayerPrefs.SetInt("StoryMode", 1);
        PlayerPrefs.Save();
        SceneManager.LoadSceneAsync(1);
    }
    public void FinishGame(){
        SceneManager.LoadSceneAsync(0);
    }
}
