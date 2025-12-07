using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public void Practice()
    {
        PlayerPrefs.SetInt("SceneAfterCharSelect", 3);
        SceneManager.LoadSceneAsync(1);
    }
    public void Options()
    {
        
    }
    public void StartIntro()
    {
        SceneManager.LoadSceneAsync(10);
    }
    public void Quit()
    {
        Application.Quit();
    }
    public void StageSelect()
    {
        SceneManager.LoadScene(4);
    }
    public void ReturnToMain()
    {
        SceneManager.LoadSceneAsync(0);
    }
    public void RestartStage()
    {
        SceneManager.LoadSceneAsync(1);
    }
}
