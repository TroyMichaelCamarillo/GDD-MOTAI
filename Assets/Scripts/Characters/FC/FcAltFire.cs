using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// f.c Alt-Fire: Launch a rocket prefab toward the cursor and explode on arrival.
/// - Deals 8 damage to all enemies within a radius
/// - Ignores knockback for now
/// - 6s cooldown, up to 2 stacks (charges)
/// - Rocket travels at configurable speed and uses a loadable sprite
/// - AoE indicator uses an easing scale animation and fade-out
///
/// Attach this to the Player (GameObject: "f.c"). Uses OnAltFire(InputValue) from the Input System.
/// </summary>
[DisallowMultipleComponent]
public class FcAltFire : MonoBehaviour
{
    [Header("Ability Settings")]
    [SerializeField, Min(0f)] private float _radius = 1.5f;
    [SerializeField, Min(0f)] private float _damage = 8f;
    [SerializeField, Min(0f)] private float _cooldownSeconds = 6f;
    [SerializeField, Min(1)] private int _maxCharges = 2;
    [SerializeField, Min(0.1f)] private float _rocketSpeed = 12f;

    [Header("Targeting")]
    [Tooltip("Layer mask to search for enemies. If empty, uses tag 'Enemy' instead.")]
    [SerializeField] private LayerMask _enemyMask;

    [Header("Rocket Prefab")]
    [Tooltip("Prefab of the rocket to spawn and fly to target.")]
    [SerializeField] private GameObject _rocketPrefab;
    [SerializeField] private Transform _firePoint; // optional; if null, uses transform.position
    [SerializeField] private bool _alignRocketToVelocity = true;
    [SerializeField, Min(0f)] private float _rocketSpinDegreesPerSecond = 0f;

    [Header("Indicator Prefab")]
    [Tooltip("Prefab spawned at the explosion point (e.g., a circle). Will be auto-scaled to radius and eased.")]
    [SerializeField] private GameObject _indicatorPrefab;
    [SerializeField, Min(0f)] private float _indicatorDuration = 0.5f;
    [SerializeField] private Color _indicatorColor = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private int _indicatorSortingOrder = -1;
    [Header("Indicator Easing Animation")]
    [Tooltip("Scale-from-small to full size easing. X: time 0-1, Y: scale multiplier 0-1+.")]
    [SerializeField] private AnimationCurve _indicatorScaleEase = null; // set default in Awake
    [SerializeField, Range(0.1f, 3f)] private float _indicatorScaleTime = 0.25f;

    private int _currentCharges;

    // Track recharge coroutines so multiple spent charges can recharge independently
    private readonly List<Coroutine> _rechargeRoutines = new();

    [Header("Audio")]
    [SerializeField] private AudioClip _shootClip;
    [SerializeField, Range(0f, 1f)] private float _shootVolume = 1f;
    [SerializeField] private AudioClip _impactClip;
    [SerializeField, Range(0f, 1f)] private float _impactVolume = 1f;
    private AudioSource _audio;

    [Header("Knockback")]
    [Header("Drop Mode")]
    [Tooltip("When true, alt-fire spawns the rocket directly above the cursor and drops it straight down.")]
    [SerializeField] private bool _useDropMode = true;
    [SerializeField, Min(0f), Tooltip("Delay before the rocket starts dropping.")]
    private float _dropDelay = 0.25f;
    [SerializeField, Min(0f), Tooltip("Vertical height above the target to spawn the rocket in drop mode.")]
    private float _dropHeight = 8f;
    [SerializeField, Min(0f), Tooltip("Vertical drop speed after the delay. If zero, falls back to rocket speed.")]
    private float _dropSpeed = 12f;
    [Tooltip("Indicator prefab to mark the activation location immediately when alt-fire is pressed.")]
    [SerializeField] private GameObject _activationIndicatorPrefab;
    [SerializeField, Min(0f), Tooltip("How long the activation indicator stays fully visible before fading out.")]
    private float _activationIndicatorLifetime = 0.6f;
    [SerializeField, Min(0f), Tooltip("How long the activation indicator takes to fade out before being destroyed.")]
    private float _activationIndicatorFadeDuration = 0.3f;
    [Tooltip("Knockback force applied to enemies at the explosion (units: impulse for dynamic RB, distance for kinematic RB)")]
    [SerializeField, Min(0f)] private float _knockbackForce = 4f;
    [Tooltip("Duration of the knockback displacement for kinematic bodies")]
    [SerializeField, Min(0f)] private float _knockbackDuration = 0.15f;

    private void Awake()
    {
        _currentCharges = Mathf.Clamp(_maxCharges, 1, 10);

        // Default ease if none set: quick ease-out overshoot
        if (_indicatorScaleEase == null)
        {
            _indicatorScaleEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 4f),
                new Keyframe(0.6f, 1.1f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }

        // AudioSource setup
        _audio = GetComponent<AudioSource>();
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f; // 2D sound
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        _radius = Mathf.Max(0f, _radius);
        _damage = Mathf.Max(0f, _damage);
        _cooldownSeconds = Mathf.Max(0f, _cooldownSeconds);
        _maxCharges = Mathf.Max(1, _maxCharges);
    }
#endif

    // Input System callback (Alt-Fire action). Trigger only on press.
    private void OnAltFire(InputValue value)
    {
        if (!value.isPressed) return; // ignore release events
        TryCast();
    }

    public bool TryCast()
    {
        if (_currentCharges <= 0)
            return false;

        Vector3 dropPos;
        if (!TryGetCursorWorldPosition(out dropPos))
            return false;

        // Spend a charge and start recharge timer
        _currentCharges--;
        _rechargeRoutines.Add(StartCoroutine(RechargeRoutine()));

        // Show activation indicator immediately
        GameObject indicatorToUse = _activationIndicatorPrefab != null ? _activationIndicatorPrefab : _indicatorPrefab;
        if (indicatorToUse != null)
        {
            var act = Instantiate(indicatorToUse, dropPos, Quaternion.identity);
            // If it has AoeIndicatorSpawner, configure it to show quickly and small
            var spawner = act.GetComponent<AoeIndicatorSpawner>();
            if (spawner != null)
            {
                spawner.radius = Mathf.Max(0.1f, _radius * 0.6f);
                spawner.duration = Mathf.Max(0.1f, _indicatorDuration * 0.5f);
                spawner.sortingOrder = _indicatorSortingOrder;
                spawner.color = _indicatorColor;
                spawner.spawnOnStart = true;
            }

            // Ensure it fades out and destroys after a short while
            var fader = act.GetComponent<EarthenReverie.Utility.ActivationIndicatorFader>();
            if (fader == null)
            {
                fader = act.AddComponent<EarthenReverie.Utility.ActivationIndicatorFader>();
            }
            fader.Configure(_activationIndicatorLifetime, _activationIndicatorFadeDuration);
        }

        // Spawn rocket using either direct fly or drop mode
        if (_rocketPrefab != null)
        {
            if (_useDropMode)
            {
                Vector3 spawn = dropPos + Vector3.up * _dropHeight;
                var rocketGo = Instantiate(_rocketPrefab, spawn, Quaternion.identity);
                var rocket = rocketGo.GetComponent<FcRocket>();
                if (rocket == null) rocket = rocketGo.AddComponent<FcRocket>();
                rocket.InitDrop(
                    target: dropPos,
                    speed: _dropSpeed > 0f ? _dropSpeed : _rocketSpeed,
                    dropDelay: _dropDelay,
                    alignToVelocity: _alignRocketToVelocity,
                    spinDps: _rocketSpinDegreesPerSecond,
                    damage: _damage,
                    radius: _radius,
                    enemyMask: _enemyMask,
                    indicatorPrefab: _indicatorPrefab,
                    indicatorDuration: _indicatorDuration,
                    indicatorScaleEase: _indicatorScaleEase,
                    indicatorScaleTime: _indicatorScaleTime,
                    indicatorSortingOrder: _indicatorSortingOrder,
                    indicatorTint: _indicatorColor,
                    knockbackForce: _knockbackForce,
                    knockbackDuration: _knockbackDuration
                );
                
                // Set impact audio via DestructionAudio component if available
                if (_impactClip != null)
                {
                    var destructionAudio = rocketGo.GetComponent<EarthenReverie.Utility.DestructionAudio>();
                    if (destructionAudio != null)
                    {
                        destructionAudio.SetDestructionClip(_impactClip, _impactVolume);
                    }
                }
            }
            else
            {
                Vector3 start = _firePoint != null ? _firePoint.position : transform.position;
                var rocketGo = Instantiate(_rocketPrefab, start, Quaternion.identity);
                var rocket = rocketGo.GetComponent<FcRocket>();
                if (rocket == null) rocket = rocketGo.AddComponent<FcRocket>();
                rocket.Init(
                    target: dropPos,
                    speed: _rocketSpeed,
                    alignToVelocity: _alignRocketToVelocity,
                    spinDps: _rocketSpinDegreesPerSecond,
                    damage: _damage,
                    radius: _radius,
                    enemyMask: _enemyMask,
                    indicatorPrefab: _indicatorPrefab,
                    indicatorDuration: _indicatorDuration,
                    indicatorScaleEase: _indicatorScaleEase,
                    indicatorScaleTime: _indicatorScaleTime,
                    indicatorSortingOrder: _indicatorSortingOrder,
                    indicatorTint: _indicatorColor,
                    knockbackForce: _knockbackForce,
                    knockbackDuration: _knockbackDuration
                );
                
                // Set impact audio via DestructionAudio component if available
                if (_impactClip != null)
                {
                    var destructionAudio = rocketGo.GetComponent<EarthenReverie.Utility.DestructionAudio>();
                    if (destructionAudio != null)
                    {
                        destructionAudio.SetDestructionClip(_impactClip, _impactVolume);
                    }
                }
            }

            // Play shoot sound
            if (_shootClip != null && _audio != null)
            {
                _audio.PlayOneShot(_shootClip, _shootVolume);
            }
        }
        else
        {
            Debug.LogWarning("[FcAltFire] No rocket prefab assigned.");
        }

        return true;
    }

    private IEnumerator RechargeRoutine()
    {
        yield return new WaitForSeconds(_cooldownSeconds);
        _currentCharges = Mathf.Min(_currentCharges + 1, _maxCharges);
    }

    private bool TryGetCursorWorldPosition(out Vector3 worldPos)
    {
        worldPos = Vector3.zero;
        var cam = Camera.main;
        if (cam == null)
            return false;

        // Prefer mouse; fall back to last known pointer position if needed
        Vector2 screen;
        if (Mouse.current != null)
        {
            screen = Mouse.current.position.ReadValue();
        }
        else if (Pointer.current != null)
        {
            screen = Pointer.current.position.ReadValue();
        }
        else
        {
            return false;
        }

        worldPos = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, Mathf.Abs(cam.transform.position.z)));
        worldPos.z = 0f; // 2D plane
        return true;
    }

    // Removed sprite-loader based rocket/indicator logic in favor of prefabs handled by FcRocket

    // Debug draw in editor
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }

    // Public accessors
    public int CurrentCharges => _currentCharges;
    public int MaxCharges => _maxCharges;
    public float CooldownSeconds => _cooldownSeconds;
    public float Damage => _damage;
}
