using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    [Header("Audio Source")]
    [SerializeField] AudioSource musicSource;
    [SerializeField] AudioSource SFXSource;

    [Header("Stage BGM")]
    [SerializeField] AudioClip backgroundIntro;
    [SerializeField] AudioClip backgroundLoop;

    [Header("Other Audio Clips")]
    public AudioClip heal;
    public AudioClip gameOver;
    public AudioClip PlayerFire;
    public AudioClip Skill;
    public AudioClip Ultimate;

    private float originalVolume;
    private bool isPlayingIntro;
    private bool justLoaded = true;
    private static AudioManager persistentInstance;
    private int currentSceneIndex;
    private bool isPersistentAudioManager = false;
    private AudioClip currentPlayingClip; // Track what's currently playing

    private void Awake()
    {
        currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        bool isPersistentScene = currentSceneIndex == 0 || currentSceneIndex == 4;

        Debug.Log($"AudioManager Awake - Scene: {currentSceneIndex}, Persistent: {isPersistentScene}");

        if (isPersistentScene)
        {
            // Persistent scene logic
            if (persistentInstance != null && persistentInstance != this)
            {
                Debug.Log("Destroying duplicate AudioManager in persistent scene");
                Destroy(gameObject);
                return;
            }

            persistentInstance = this;
            isPersistentAudioManager = true;
            DontDestroyOnLoad(gameObject);
            Debug.Log("Created persistent AudioManager");
        }
        else
        {
            // Non-persistent scene - this should be a temporary AudioManager
            isPersistentAudioManager = false;
            Debug.Log("Created temporary AudioManager for non-persistent scene");
        }

        // Initialize audio components
        if (SFXSource != null)
        {
            SFXSource.playOnAwake = false;
        }
        else
        {
            Debug.LogWarning("SFXSource is not assigned in AudioManager on " + gameObject.name);
        }

        if (musicSource != null)
        {
            originalVolume = musicSource.volume;
            currentPlayingClip = musicSource.clip; // Track current playing clip
        }

        PreloadAudioClips();
        
        // Reset justLoaded flag after scene is fully loaded
        StartCoroutine(ResetJustLoadedFlag());
    }

    private IEnumerator ResetJustLoadedFlag()
    {
        yield return new WaitForEndOfFrame();
        justLoaded = false;
        Debug.Log($"JustLoaded flag reset. Current scene: {currentSceneIndex}, IsPersistent: {isPersistentAudioManager}");
    }

    private void Start()
    {
        // Only start playing if this is a fresh AudioManager, not one that persisted
        if (isPersistentAudioManager)
        {
            // For persistent AudioManager, only play if we're in a persistent scene AND music isn't already playing correctly
            if ((currentSceneIndex == 0 || currentSceneIndex == 4) && !IsCorrectBGMPlaying())
            {
                PlayStageBGM();
            }
        }
        else
        {
            // For temporary AudioManager in non-persistent scenes, always play
            PlayStageBGM();
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        int newSceneIndex = scene.buildIndex;
        bool isNewScenePersistent = newSceneIndex == 0 || newSceneIndex == 4;
        
        Debug.Log($"Scene loaded: {newSceneIndex}, This AudioManager is persistent: {isPersistentAudioManager}");

        if (isPersistentAudioManager)
        {
            // This is the persistent AudioManager
            if (!isNewScenePersistent)
            {
                // We're entering a non-persistent scene - stop music and destroy self
                Debug.Log("Persistent AudioManager entering non-persistent scene - destroying");
                if (musicSource != null && musicSource.isPlaying)
                {
                    musicSource.Stop();
                }
                Destroy(gameObject);
                return;
            }
            else
            {
                // We're entering another persistent scene - ensure music continues
                Debug.Log("Persistent AudioManager moving between persistent scenes");
                
                // Only restart music if it's not already playing the correct BGM
                if (musicSource != null && !IsCorrectBGMPlaying())
                {
                    PlayStageBGM();
                }
            }
        }
        else
        {
            // This is a temporary AudioManager
            if (isNewScenePersistent)
            {
                // We're entering a persistent scene - destroy temporary AudioManager
                Debug.Log("Temporary AudioManager entering persistent scene - destroying");
                if (musicSource != null && musicSource.isPlaying)
                {
                    musicSource.Stop();
                }
                Destroy(gameObject);
                return;
            }
            else
            {
                // We're staying in non-persistent scenes - continue playing
                Debug.Log("Temporary AudioManager staying in non-persistent scene");
                if (musicSource != null && !musicSource.isPlaying)
                {
                    PlayStageBGM();
                }
            }
        }
    }

    // Check if the correct BGM is already playing
    private bool IsCorrectBGMPlaying()
    {
        if (musicSource == null || !musicSource.isPlaying)
            return false;
            
        // Check if we're playing the intro or the loop
        if (isPlayingIntro && musicSource.clip == backgroundIntro)
            return true;
        else if (!isPlayingIntro && musicSource.clip == backgroundLoop)
            return true;
            
        return false;
    }

    private void PreloadAudioClips()
    {
        if (backgroundIntro != null) backgroundIntro.LoadAudioData();
        if (backgroundLoop != null) backgroundLoop.LoadAudioData();
        
        if (heal != null) heal.LoadAudioData();
        if (gameOver != null) gameOver.LoadAudioData();
        if (PlayerFire != null) PlayerFire.LoadAudioData();
        if (Skill != null) Skill.LoadAudioData();
        if (Ultimate != null) Ultimate.LoadAudioData();
    }

    private void Update()
    {
        if (isPlayingIntro && !musicSource.isPlaying)
        {
            PlayLoop();
        }
    }

    public void PlayStageBGM()
    {
        if (musicSource != null && backgroundIntro != null && backgroundLoop != null)
        {
            // Don't restart if already playing the correct BGM
            if (IsCorrectBGMPlaying())
            {
                Debug.Log("Correct BGM already playing, skipping restart");
                return;
            }

            musicSource.Stop();
            musicSource.loop = false;
            musicSource.clip = backgroundIntro;
            musicSource.Play();
            currentPlayingClip = backgroundIntro;
            isPlayingIntro = true;
            Debug.Log($"Started playing BGM in scene: {SceneManager.GetActiveScene().buildIndex}");
        }
    }

    private void PlayLoop()
    {
        isPlayingIntro = false;
        if (musicSource != null && backgroundLoop != null)
        {
            musicSource.Stop();
            musicSource.loop = true;
            musicSource.clip = backgroundLoop;
            musicSource.Play();
            currentPlayingClip = backgroundLoop;
        }
    }

    public void ChangeBGM(AudioClip newIntro, AudioClip newLoop)
    {
        if (backgroundIntro != null) backgroundIntro.UnloadAudioData();
        if (backgroundLoop != null) backgroundLoop.UnloadAudioData();
        
        backgroundIntro = newIntro;
        backgroundLoop = newLoop;
        
        if (newIntro != null) newIntro.LoadAudioData();
        if (newLoop != null) newLoop.LoadAudioData();
        
        PlayStageBGM();
    }

    public void LowerVolume(float reduction)
    {
        if (musicSource != null)
        {
            musicSource.volume = originalVolume - reduction;
        }
    }

    public void RevertVolume()
    {
        if (musicSource != null)
        {
            musicSource.volume = originalVolume;
        }
    }

    public void ChangeVolume(float volume)
    {
        if (musicSource != null)
        {
            musicSource.volume = volume;
        }
    }

    public void FadeMusic(float duration)
    {
        StartCoroutine(FadeMusicCoroutine(duration));
    }

    private IEnumerator FadeMusicCoroutine(float duration)
    {
        float startVolume = musicSource.volume;
        
        while (musicSource.volume > 0)
        {
            musicSource.volume -= startVolume * Time.deltaTime / duration;
            yield return null;
        }
        
        musicSource.Stop();
        musicSource.volume = startVolume;
    }

    public void PlaySFX(AudioClip clip)
    {
        if (SFXSource != null && clip != null)
        {
            SFXSource.PlayOneShot(clip);
        }
    }

    private void OnDestroy()
    {
        if (persistentInstance == this)
        {
            persistentInstance = null;
            Debug.Log("Persistent AudioManager destroyed");
        }

        // Clean up audio data
        if (backgroundIntro != null) backgroundIntro.UnloadAudioData();
        if (backgroundLoop != null) backgroundLoop.UnloadAudioData();
        if (heal != null) heal.UnloadAudioData();
        if (gameOver != null) gameOver.UnloadAudioData();
        if (PlayerFire != null) PlayerFire.UnloadAudioData();
        if (Skill != null) Skill.UnloadAudioData();
        if (Ultimate != null) Ultimate.UnloadAudioData();
    }
}