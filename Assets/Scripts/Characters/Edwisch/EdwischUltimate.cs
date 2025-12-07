using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Edwisch Ultimate: After a short delay, become Airborne for a duration.
/// While active:
/// - Optionally swap the character (and/or children) to a configured layer (e.g., bullet immune).
/// - Apply a levitation offset + bob to the sprite root for visual float.
/// - Basic attacks apply a Burn DoT on hit (2 DPS for 4s by default; 1 instance per enemy, refresh on re-hit).
/// Consumes the shared UltimateCharge when used.
/// </summary>
public class EdwischUltimate : MonoBehaviour
{
    [Header("Gating")]
    [SerializeField] private UltimateCharge _ultimateCharge; // optional; will FindFirstObjectByType if null

    [Header("Timing")]
    [SerializeField, Min(0f)] private float _activationDelay = 0.25f;
    [SerializeField, Min(0.1f)] private float _duration = 8f;

    [Header("Levitation Visuals")]
    [Tooltip("Transform whose localPosition Y will be offset/bobbed while airborne.")]
    [SerializeField] private Transform _spriteRoot;
    [Tooltip("Optional additional transform (e.g., weapon/gun) that should bob with the sprite.")]
    [SerializeField] private Transform _extraRootToBob;
    [Tooltip("Second optional additional transform that should bob with the sprite.")]
    [SerializeField] private Transform _extraRootToBob2;
    [Tooltip("Constant upward offset in units to appear airborne.")]
    [SerializeField] private float _airborneYOffset = 0.5f;
    [Tooltip("Amplitude of bobbing added on top of constant offset.")]
    [SerializeField] private float _bobAmplitude = 0.06f;
    [Tooltip("Bobbing frequency (cycles per second).")]
    [SerializeField] private float _bobFrequency = 2.0f;

    [Header("Audio (Levitation)")]
    [Tooltip("AudioSource used to play the levitation loop. If null, will search in children.")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("Looping clip to play while levitating (lift through drop).")]
    [SerializeField] private AudioClip _levitationLoop;
    [Range(0f,1f)] [SerializeField] private float _levitationVolume = 1f;

    [Header("Layer While Airborne")]
    [Tooltip("If >= 0, set this GameObject (and optionally children) to this layer while airborne, then restore after.")]
    [SerializeField] private int _airborneLayer = -1; // -1 = do not change
    [SerializeField] private bool _applyToChildren = true;
    [Tooltip("If >= 0, when the ultimate ends, set all affected transforms to this layer instead of restoring their originals.")]
    [SerializeField] private int _returnLayerAfterEnd = -1; // -1 = restore originals

    [Header("Projectile Immunity While Airborne")]
    [Tooltip("If true, enemy projectiles will be ignored while levitating (for consumers that query this flag).")]
    [SerializeField] private bool _ignoreEnemyProjectilesWhileAirborne = false;

    [Header("Burn On Hit While Active")] 
    [SerializeField, Min(0f)] private float _burnDps = 2f;
    [SerializeField, Min(0.1f)] private float _burnDuration = 4f;

    [Header("Easing")]
    [Tooltip("Seconds to ease into levitation before the active window.")]
    [SerializeField, Min(0f)] private float _liftDuration = 0.2f;
    [Tooltip("Seconds to ease out of levitation after the active window.")]
    [SerializeField, Min(0f)] private float _dropDuration = 0.2f;
    [SerializeField] private AnimationCurve _liftEase = null; // maps [0..1] -> [0..1]
    [SerializeField] private AnimationCurve _dropEase = null; // maps [0..1] -> [0..1]

    // State
    private bool _isActive = false;
    private bool _levitating = false; // true from start of lift until end of drop
    private float _airborneFactor = 0f; // 0..1 lift/drop factor
    private Vector3 _spriteOriginalLocalPos;
    private Vector3 _extraOriginalLocalPos;
    private Vector3 _extra2OriginalLocalPos;
    private bool _hadSpriteRoot = false;

    // Layers restore cache
    private readonly List<(Transform tf, int layer)> _originalLayers = new List<(Transform, int)>();

    private void Awake()
    {
        if (_ultimateCharge == null)
        {
            // Prefer the universal Ultimate Controller object
            var ucObj = GameObject.Find("UltimateController");
            if (ucObj != null)
            {
                _ultimateCharge = ucObj.GetComponent<UltimateCharge>();
            }
            if (_ultimateCharge == null)
            {
                // Fallback if naming differs
                _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
            }
        }
        if (_spriteRoot == null)
        {
            // Try to find a SpriteRenderer in children and use its transform
            var sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) _spriteRoot = sr.transform;
        }
        if (_spriteRoot != null)
        {
            _hadSpriteRoot = true;
            _spriteOriginalLocalPos = _spriteRoot.localPosition;
        }
        if (_extraRootToBob != null)
        {
            _extraOriginalLocalPos = _extraRootToBob.localPosition;
        }
        if (_extraRootToBob2 != null)
        {
            _extra2OriginalLocalPos = _extraRootToBob2.localPosition;
        }
        if (_audioSource == null)
        {
            _audioSource = GetComponentInChildren<AudioSource>();
        }

        // Default easing curves if not set
        if (_liftEase == null)
        {
            _liftEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.5f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }
        if (_dropEase == null)
        {
            _dropEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(1f, 1f, 2.5f, 0f)
            );
        }
    }

    private void Update()
    {
        if (_levitating)
        {
            // Levitation bob
            if (_spriteRoot != null)
            {
                float t = Time.time;
                float bob = Mathf.Sin(t * Mathf.PI * 2f * _bobFrequency) * _bobAmplitude * _airborneFactor;
                var p = _spriteOriginalLocalPos;
                p.y += (_airborneYOffset * _airborneFactor) + bob;
                _spriteRoot.localPosition = p;
            }
            if (_extraRootToBob != null)
            {
                float t = Time.time;
                float bob = Mathf.Sin(t * Mathf.PI * 2f * _bobFrequency) * _bobAmplitude * _airborneFactor;
                var p2 = _extraOriginalLocalPos;
                p2.y += (_airborneYOffset * _airborneFactor) + bob;
                _extraRootToBob.localPosition = p2;
            }
            if (_extraRootToBob2 != null)
            {
                float t = Time.time;
                float bob = Mathf.Sin(t * Mathf.PI * 2f * _bobFrequency) * _bobAmplitude * _airborneFactor;
                var p3 = _extra2OriginalLocalPos;
                p3.y += (_airborneYOffset * _airborneFactor) + bob;
                _extraRootToBob2.localPosition = p3;
            }
        }
    }

    // Input System Send Messages hook - matches others in the project
    private void OnUltimate()
    {
        TryActivate();
    }

    // Also support signature with InputValue in case bindings send it
    public void OnUltimate(InputValue value)
    {
        if (value.isPressed) TryActivate();
    }

    private void TryActivate()
    {
        if (_isActive || _levitating) return;
        if (_ultimateCharge != null && !_ultimateCharge.IsUltimateReady()) return;
        StartCoroutine(ActivateRoutine());
    }

    private IEnumerator ActivateRoutine()
    {
        // brief lead-in
        if (_activationDelay > 0f)
            yield return new WaitForSeconds(_activationDelay);

        _levitating = true;
        _airborneFactor = 0f;

        // Layer swap
        if (_airborneLayer >= 0)
        {
            CacheAndApplyLayer(_airborneLayer, _applyToChildren);
        }

        // Lift phase
        if (_liftDuration > 0f)
        {
            float t = 0f;
            while (t < _liftDuration)
            {
                float k = Mathf.Clamp01(t / _liftDuration);
                _airborneFactor = Mathf.Clamp01(_liftEase != null ? _liftEase.Evaluate(k) : k);
                t += Time.deltaTime;
                yield return null;
            }
        }
        _airborneFactor = 1f;

        // Active window
        _isActive = true;
        // Start levitation loop if assigned
        if (_audioSource != null && _levitationLoop != null)
        {
            if (_audioSource.clip != _levitationLoop)
            {
                _audioSource.clip = _levitationLoop;
            }
            _audioSource.loop = true;
            _audioSource.volume = _levitationVolume;
            if (!_audioSource.isPlaying)
                _audioSource.Play();
        }
        float remain = Mathf.Max(0f, _duration);
        while (remain > 0f)
        {
            remain -= Time.deltaTime;
            yield return null;
        }
        _isActive = false;

        // Drop phase
        if (_dropDuration > 0f)
        {
            float t2 = 0f;
            while (t2 < _dropDuration)
            {
                float k = Mathf.Clamp01(t2 / _dropDuration);
                float e = Mathf.Clamp01(_dropEase != null ? _dropEase.Evaluate(k) : k);
                _airborneFactor = 1f - e;
                t2 += Time.deltaTime;
                yield return null;
            }
        }
        _airborneFactor = 0f;
        _levitating = false;
        EndUltimate();
    }

    private void EndUltimate()
    {
        _isActive = false;

        // restore layer(s)
        RestoreLayers();
    // no special projectile-collision override to restore

        // restore sprite position
        if (_hadSpriteRoot && _spriteRoot != null)
        {
            _spriteRoot.localPosition = _spriteOriginalLocalPos;
        }
        if (_extraRootToBob != null)
        {
            _extraRootToBob.localPosition = _extraOriginalLocalPos;
        }
        if (_extraRootToBob2 != null)
        {
            _extraRootToBob2.localPosition = _extra2OriginalLocalPos;
        }

        // Consume/reset charge at the end to match other ultimates
        _ultimateCharge?.ResetCharge();

        // Stop levitation loop
        if (_audioSource != null && _audioSource.isPlaying && _audioSource.clip == _levitationLoop)
        {
            _audioSource.Stop();
        }
    }

    private void CacheAndApplyLayer(int newLayer, bool includeChildren)
    {
        _originalLayers.Clear();
        if (includeChildren)
        {
            foreach (var tf in GetComponentsInChildren<Transform>(true))
            {
                _originalLayers.Add((tf, tf.gameObject.layer));
                tf.gameObject.layer = newLayer;
            }
        }
        else
        {
            _originalLayers.Add((transform, gameObject.layer));
            gameObject.layer = newLayer;
        }
    }

    private void RestoreLayers()
    {
        if (_originalLayers.Count == 0) return;
        foreach (var pair in _originalLayers)
        {
            if (pair.tf != null)
            {
                pair.tf.gameObject.layer = _returnLayerAfterEnd >= 0 ? _returnLayerAfterEnd : pair.layer;
            }
        }
        _originalLayers.Clear();
    }

    // Exposed for basic attack to query
    public bool IsActive => _isActive;
    public float BurnDps => _burnDps;
    public float BurnDuration => _burnDuration;
    public bool IsLevitating => _levitating;
    public float AirborneFactor => _airborneFactor;
    public bool ShouldIgnoreEnemyProjectiles() => _ignoreEnemyProjectilesWhileAirborne && _levitating;
}
