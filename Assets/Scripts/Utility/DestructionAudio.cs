using UnityEngine;

namespace EarthenReverie.Utility
{
    /// <summary>
    /// Simple component that plays an audio clip when the GameObject is about to be destroyed.
    /// Useful for explosion sounds, impact effects, etc.
    /// Attach this to any prefab that needs to play audio on destruction.
    /// </summary>
    [DisallowMultipleComponent]
    public class DestructionAudio : MonoBehaviour
    {
        [Header("Destruction Audio")]
        [SerializeField] private AudioClip _destructionClip;
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [SerializeField, Min(0f)] private float _delay = 0f;
        [Tooltip("If true, creates a temporary AudioSource that survives destruction to finish playing the clip.")]
        [SerializeField] private bool _persistAudio = true;

        private AudioSource _audio;

        private void Awake()
        {
            _audio = GetComponent<AudioSource>();
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f; // 2D sound by default
            }
        }

        /// <summary>
        /// Call this method right before destroying the GameObject to play the destruction sound.
        /// </summary>
        public void PlayDestructionSound()
        {
            if (_destructionClip == null) return;

            if (_delay <= 0f)
            {
                PlaySound();
            }
            else
            {
                StartCoroutine(PlaySoundAfterDelay());
            }
        }

        /// <summary>
        /// Override the destruction clip at runtime.
        /// </summary>
        public void SetDestructionClip(AudioClip clip, float volume = 1f)
        {
            _destructionClip = clip;
            _volume = Mathf.Clamp01(volume);
        }

        private void PlaySound()
        {
            if (_persistAudio)
            {
                // Create a temporary AudioSource that survives destruction
                var tempGO = new GameObject("TempAudio_" + gameObject.name);
                var tempAudio = tempGO.AddComponent<AudioSource>();
                tempAudio.clip = _destructionClip;
                tempAudio.volume = _volume;
                tempAudio.spatialBlend = _audio.spatialBlend;
                tempAudio.pitch = _audio.pitch;
                tempAudio.Play();
                
                // Destroy the temp object after the clip finishes
                Destroy(tempGO, _destructionClip.length + 0.1f);
            }
            else
            {
                // Use the existing AudioSource (may get cut off if GameObject is destroyed immediately)
                _audio.PlayOneShot(_destructionClip, _volume);
            }
        }

        private System.Collections.IEnumerator PlaySoundAfterDelay()
        {
            yield return new WaitForSeconds(_delay);
            PlaySound();
        }

        private void OnDestroy()
        {
            // Auto-play destruction sound if component is destroyed without explicit call
            // This serves as a fallback in case PlayDestructionSound() wasn't called manually
            if (_destructionClip != null && _persistAudio)
            {
                // Only auto-play if we haven't already started playing
                if (!_audio.isPlaying)
                {
                    PlaySound();
                }
            }
        }
    }
}