using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Alt-Fire for Edwisch: hold to push the unit backwards while emitting alt flames.
/// - Independent of the basic script; does not modify it.
/// - Adjustable range and end width for the triangle.
/// - No color overrides or projectile overrides; purely movement + visuals spawn.
/// </summary>
public class EdwischFlamethrowerAltFire : MonoBehaviour
{
    [Header("Aim & Origin")]
    [SerializeField] private Transform _firePoint; // if null, uses this.transform

    [Header("Alt Triangle Shape")]
    [Tooltip("Forward reach of alt flames from the firePoint (world units).")]
    [SerializeField] private float _altRange = 3.5f;
    [Tooltip("Total width of the alt triangle at the end of the range (world units).")]
    [SerializeField] private float _altEndWidth = 2.0f;

    [Header("Alt Flame Visuals")]
    [SerializeField] private GameObject _flameSpritePrefab;
    [Tooltip("Flame sprites spawned per second while holding Alt-Fire.")]
    [SerializeField] private int _flamesPerSecond = 40;
    [Tooltip("Lifetime of each alt flame sprite in seconds.")]
    [SerializeField] private float _flameLifetime = 0.5f;
    [Tooltip("Fraction of lifetime over which spawned flames fade out (0..1). 0 = no fade, 0.25 = last quarter fades.")]
    [Range(0f,1f)] [SerializeField] private float _flameFadeOutFraction = 0.25f;
    [Tooltip("Optional min/max local scale for alt flames.")]
    [SerializeField] private Vector2 _flameScaleRange = new Vector2(0.6f, 1.2f);
    [Tooltip("Position easing for flame travel from apex to tip.")]
    [SerializeField] private AnimationCurve _flameTravelEase = null;

    [Header("Alt Movement (Back Push)")]
    [Tooltip("Units per second to push backwards while holding Alt-Fire.")]
    [SerializeField] private float _backSpeed = 6f;
    [Tooltip("Back push mode: Velocity sets linear velocity; Force adds instantaneous force each fixed step.")]
    [SerializeField] private PushMode _pushMode = PushMode.Velocity;
    public enum PushMode { Velocity, Force }
    [Tooltip("If assigned, we push this Rigidbody2D; otherwise fallback to Transform translation.")]
    [SerializeField] private Rigidbody2D _rb2d;
    [Tooltip("Force magnitude when PushMode=Force.")]
    [SerializeField] private float _backForce = 12f;

    [Header("Alt Duration & Cooldown")]
    [Tooltip("How long the alt-fire remains active after pressing (seconds).")]
    [SerializeField] private float _altDurationSeconds = 4f;
    [Tooltip("Cooldown after the alt-fire ends (seconds). Starts when duration completes.")]
    [SerializeField] private float _altCooldownSeconds = 4f;

    [Header("Audio")]
    [Tooltip("Optional AudioSource to play a loop while alt-fire is active. If null, will try GetComponentInChildren<AudioSource>().")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("Looping clip to play during alt-fire.")]
    [SerializeField] private AudioClip _altLoopClip;
    [Range(0f,1f)] [SerializeField] private float _altLoopVolume = 1f;

    // Damage override removed by request

    [Header("Skill Interaction")]
    [Tooltip("Optional reference to the basic flamethrower to disable while alt-fire is active.")]
    [SerializeField] private EdwischFlamethrowerBasic _basicToDisable;

    [Header("Visual Locks")]
    [Tooltip("If true, prevents the weapon sprite from flipping when the aim crosses vertically.")]
    [SerializeField] private bool _preventWeaponFlip = true;
    [Tooltip("Optional weapon sprite to keep from visually flipping.")]
    [SerializeField] private SpriteRenderer _weaponSpriteRenderer;

    // State
    private bool _isAltActive = false;
    private bool _isAltHeld = false;
    private float _altActiveTimer = 0f;
    private float _altCooldownTimer = 0f;
    private float _spawnTimer = 0f;
    private Camera _camera;

    private void Awake()
    {
        _camera = Camera.main;
        if (_firePoint == null) _firePoint = transform;
        if (_rb2d == null) _rb2d = GetComponent<Rigidbody2D>();
        if (_flameTravelEase == null)
        {
            _flameTravelEase = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 2.5f),
                new Keyframe(0.7f, 1.1f, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f)
            );
        }

        if (_audioSource == null)
        {
            _audioSource = GetComponentInChildren<AudioSource>();
        }
    }

    private void Update()
    {
        // Update cooldown/duration timers
        if (_altCooldownTimer > 0f)
            _altCooldownTimer = Mathf.Max(0f, _altCooldownTimer - Time.deltaTime);
        if (_isAltActive)
        {
            // Stop immediately if player released the button
            if (!_isAltHeld)
            {
                ForceEndAlt();
                return;
            }
            _altActiveTimer = Mathf.Max(0f, _altActiveTimer - Time.deltaTime);
            if (_altActiveTimer <= 0f)
            {
                ForceEndAlt();
                return;
            }
        }
        else
        {
            return; // not active; nothing to update/spawn
        }

        // Push backwards relative to aim
        Vector3 apex = _firePoint.position;
        Vector3 aim = GetAimDirection(apex);
        Vector3 back = -aim;
        // For visuals/spawn, movement is applied in FixedUpdate if using Rigidbody2D

        // Spawn alt-flame visuals at configured rate
        if (_flameSpritePrefab != null && _flamesPerSecond > 0)
        {
            float spawnInterval = 1f / _flamesPerSecond;
            _spawnTimer += Time.deltaTime;
            while (_spawnTimer >= spawnInterval)
            {
                _spawnTimer -= spawnInterval;
                SpawnAltFlame(apex, aim);
            }
        }
    }

    private void LateUpdate()
    {
        // Keep weapon from flipping visually across vertical crossings (same behavior as Basic)
        if (_preventWeaponFlip && _weaponSpriteRenderer != null)
        {
            var t = _weaponSpriteRenderer.transform;
            float localX = Mathf.Approximately(t.localScale.x, 0f) ? 1f : t.localScale.x;
            float parentWorldX = t.lossyScale.x;
            if (parentWorldX * Mathf.Sign(localX) < 0f)
            {
                var s = t.localScale;
                s.x = -s.x;
                t.localScale = s;
            }
            _weaponSpriteRenderer.flipX = false;
            _weaponSpriteRenderer.flipY = false;
        }
    }

    private void FixedUpdate()
    {
        if (!_isAltActive) return;
        Vector3 apex = _firePoint.position;
        Vector3 aim = GetAimDirection(apex);
        Vector3 back = -aim;
        if (_rb2d != null)
        {
            if (_pushMode == PushMode.Velocity)
            {
                _rb2d.linearVelocity = new Vector2(back.x, back.y) * _backSpeed;
            }
            else
            {
                _rb2d.AddForce(new Vector2(back.x, back.y) * _backForce, ForceMode2D.Force);
            }
        }
        else
        {
            transform.position += back * (_backSpeed * Time.fixedDeltaTime);
        }
    }

    // New Input System hook
    public void OnAltFire(InputValue value)
    {
        _isAltHeld = value.isPressed;
        if (_isAltHeld)
        {
            TryActivateAlt();
        }
        else
        {
            if (_isAltActive)
            {
                ForceEndAlt();
            }
        }
    }

    private void TryActivateAlt()
    {
        if (_isAltActive) return;
        if (_altCooldownTimer > 0f) return;
        _isAltActive = true;
        _altActiveTimer = _altDurationSeconds;
        _spawnTimer = 0f;

        // Start audio loop
        if (_audioSource != null)
        {
            if (_altLoopClip != null && _audioSource.clip != _altLoopClip)
            {
                _audioSource.clip = _altLoopClip;
            }
            _audioSource.loop = true;
            _audioSource.volume = _altLoopVolume;
            if (_audioSource.clip != null)
            {
                _audioSource.Play();
            }
        }

        // Disable basic while alt is active
        if (_basicToDisable != null)
        {
            _basicToDisable.enabled = false;
        }
    }

    private void ForceEndAlt()
    {
        _isAltActive = false;
        _altCooldownTimer = _altCooldownSeconds;
        // Stop push velocity if we were driving it
        if (_rb2d != null && _pushMode == PushMode.Velocity)
        {
            _rb2d.linearVelocity = Vector2.zero;
        }
        // Stop audio loop
        if (_audioSource != null && _audioSource.isPlaying)
        {
            _audioSource.Stop();
        }
        // Re-enable basic
        if (_basicToDisable != null)
        {
            _basicToDisable.enabled = true;
        }
    }

    private void SpawnAltFlame(Vector3 apex, Vector3 aimDir)
    {
        // Perpendicular unit vector to aimDir
        Vector3 right = new Vector3(-aimDir.y, aimDir.x, 0f);
        // Choose lateral lane at the triangle tip (v in [-1,1])
        float v = UnityEngine.Random.Range(-1f, 1f);
        float halfWidthTip = _altEndWidth * 0.5f;
        // Start at apex (small forward nudge to avoid exact overlap)
        Vector3 start = apex + aimDir * 0.02f;
        Vector3 end = apex + aimDir * _altRange + right * (v * halfWidthTip);

    var go = Instantiate(_flameSpritePrefab, start, Quaternion.identity);
        float s = UnityEngine.Random.Range(_flameScaleRange.x, _flameScaleRange.y);
        go.transform.localScale *= s;

    // Attach burn applicator so alt flames can apply burn only during ultimate
    var ult = GetComponentInParent<EdwischUltimate>();
    if (ult == null) ult = FindFirstObjectByType<EdwischUltimate>();
    var applier = go.GetComponent<FlameBurnApplicator>();
    if (applier == null) applier = go.AddComponent<FlameBurnApplicator>();
    applier.SetOwnerUltimate(ult);

        // Neutralize physics to avoid drifting
        var rb2d = go.GetComponent<Rigidbody2D>();
        if (rb2d != null)
        {
            rb2d.bodyType = RigidbodyType2D.Kinematic;
            rb2d.gravityScale = 0f;
            rb2d.linearVelocity = Vector2.zero;
            rb2d.angularVelocity = 0f;
        }
        var rb3d = go.GetComponent<Rigidbody>();
        if (rb3d != null)
        {
            rb3d.isKinematic = true;
            rb3d.useGravity = false;
            rb3d.linearVelocity = Vector3.zero;
            rb3d.angularVelocity = Vector3.zero;
        }

        // No damage override and no hue modifications by request

        // Travel and cleanup
        StartCoroutine(TravelFlame(go, start, end, _flameLifetime));
    }

    // Note: No projectile override/removal logic anymore by request.

    private IEnumerator TravelFlame(GameObject go, Vector3 start, Vector3 end, float duration)
    {
        if (duration <= 0f)
        {
            go.transform.position = end;
            Destroy(go);
            yield break;
        }
        // Cache renderers and their original alphas once for fade-out
        var renderers = go != null ? go.GetComponentsInChildren<SpriteRenderer>(true) : null;
        float[] originalAlphas = null;
        if (renderers != null && renderers.Length > 0)
        {
            originalAlphas = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalAlphas[i] = renderers[i] != null ? renderers[i].color.a : 1f;
            }
        }
        float t = 0f;
        while (t < duration && go != null)
        {
            float p = Mathf.Clamp01(t / duration);
            float k = _flameTravelEase != null ? _flameTravelEase.Evaluate(p) : p;
            go.transform.position = Vector3.LerpUnclamped(start, end, k);

            // Fade out during the last fraction of life
            if (_flameFadeOutFraction > 0f && renderers != null)
            {
                float fadeStart = 1f - _flameFadeOutFraction;
                if (p >= fadeStart)
                {
                    float fadeT = Mathf.InverseLerp(fadeStart, 1f, p); // 0..1 over fade window
                    float alphaMul = 1f - fadeT; // 1 -> 0
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        var r = renderers[i];
                        if (r == null) continue;
                        var c = r.color;
                        c.a = (originalAlphas != null ? originalAlphas[i] : c.a) * alphaMul;
                        r.color = c;
                    }
                }
            }
            t += Time.deltaTime;
            yield return null;
        }
        if (go != null)
        {
            go.transform.position = end;
            Destroy(go);
        }
    }

    private Vector3 GetAimDirection(Vector3 origin)
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return transform.right;
        Vector3 mp = Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : (Vector3)Input.mousePosition;
        Vector3 wp = _camera.ScreenToWorldPoint(new Vector3(mp.x, mp.y, -_camera.transform.position.z));
        wp.z = origin.z;
        Vector3 dir = (wp - origin);
        dir.z = 0f;
        if (dir.sqrMagnitude < 0.0001f) return transform.right;
        return dir.normalized;
    }

}
