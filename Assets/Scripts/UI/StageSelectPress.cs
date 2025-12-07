using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
public class StageSelectPress : MonoBehaviour
{
    [SerializeField] private int StageNumber;

    private void OnMouseDown()
    {
        PlayerPrefs.SetInt("SceneAfterCharSelect", StageNumber);
        PlayerPrefs.SetInt("StoryMode", 0);
        SceneManager.LoadScene(1);
    }
}