using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CharacterSelect : MonoBehaviour
{
    private void OnMouseDown()
    {
        int sceneAfterCharSelect = PlayerPrefs.GetInt("SceneAfterCharSelect");
        int selectedCharacter = PlayerPrefs.GetInt("SelectedCharacter");
        Debug.Log(sceneAfterCharSelect +", "+selectedCharacter);
        SceneManager.LoadScene(sceneAfterCharSelect);
    }
}
