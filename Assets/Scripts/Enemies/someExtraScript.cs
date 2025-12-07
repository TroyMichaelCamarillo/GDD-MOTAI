using System.Runtime.Serialization;
using UnityEngine;

public class someExtraScript : MonoBehaviour
{
    [SerializeField] float volume;
    private AudioManager audioManager;
    private GameObject audioObject;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        audioObject = GameObject.FindWithTag("Audio");
        audioManager = audioObject.GetComponent<AudioManager>();
        audioManager.ChangeVolume(volume);
    }
}
