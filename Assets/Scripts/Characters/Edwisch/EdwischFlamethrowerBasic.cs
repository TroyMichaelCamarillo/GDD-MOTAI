using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Edwisch flamethrower basic attack.
/// - Hold Fire to emit a triangular flame area from FirePoint toward the cursor.
/// - Triangle expands from 0 to max range over a short warmup.
/// - Deals ticking damage to all enemies inside the whole triangle.
/// - Spawns provided flame sprite prefab throughout the flame area while firing.
/// </summary>
public class EdwischFlamethrowerBasic : MonoBehaviour
{
    [Header("Aim & Origin")]
    [SerializeField] private Transform _firePoint;                 // Apex of the triangle; if null, uses this.transform
    [SerializeField] private LayerMask _enemyLayers = 1 << 7;      // Default to Enemy layer 7

    [Header("Triangle Shape")]
    [Tooltip("Max forward reach of the flame from the firePoint (world units).")]
    [SerializeField] private float _maxRange = 3.5f;
    [Tooltip("Total width of the triangle at the end of the range (world units).")]
    [SerializeField] private float _endWidth = 2.0f;
    [Tooltip("Seconds to expand from 0 to max range when you start firing.")]
    [SerializeField] private float _expandDuration = 0.15f;

    [Header("Damage Rate (decoupled from visuals)")]
    [Tooltip("Total damage per second applied to enemies inside the flame area.")]
    [SerializeField] private float _damagePerSecond = 20f;
    [Tooltip("How many times per second we apply fractions of the DPS. Higher = smoother.")]
    [SerializeField] private float _ticksPerSecond = 10f;

    [Header("Flame Visuals")]
    [Tooltip("Prefab for a flame sprite/particle to scatter inside the flame.")]
    [SerializeField] private GameObject _flameSpritePrefab;
    [Tooltip("Flame sprites spawned per second while firing.")]
    [SerializeField] private int _flamesPerSecond = 50;
    [Tooltip("Lifetime of each flame sprite in seconds.")]
    [SerializeField] private float _flameLifetime = 0.5f;
    [Tooltip("Optional min/max local scale for spawned flames.")]
    [SerializeField] private Vector2 _flameScaleRange = new Vector2(0.6f, 1.2f);
    [Tooltip("Position easing for flame travel from apex to tip.")]
    [SerializeField] private AnimationCurve _flameTravelEase = null;

    [Header("Ammo and Reload (PlayerShoot-style)")]
    [Tooltip("Max ticks per magazine. With 10 ticks/sec and 70 mag, that's ~7s of spray.")]
    [SerializeField] private int _maxMagazineSize = 70;
    [SerializeField] private int _currentMagazineSize = 0;
    [Tooltip("Seconds to reload when magazine is empty or reload is requested.")]
    [SerializeField] private float _reloadDuration = 2.0f;
    [Tooltip("Optional sprite to blink during reload (like PlayerShoot). Leave null to skip blinking.")]
    [SerializeField] private SpriteRenderer _weaponSpriteRenderer;

    [Header("Hit Rate Limit")]
    [Tooltip("Max damage applications per enemy per second while in the flame. Set to 0 to disable.")]
    [SerializeField] private float _maxHitsPerEnemyPerSecond = 1f;

    [Header("Misc")]
    [SerializeField] private int _maxOverlapBuffer = 64;           // for non-alloc overlap buffer
    
    [Header("Visual Locks")]
    [Tooltip("If true, prevents the weapon sprite from flipping when the aim crosses vertically.")]
    [SerializeField] private bool _preventWeaponFlip = true;

    [Header("Audio")]
    [Tooltip("Optional AudioSource to play a loop while firing. If null, will try GetComponentInChildren<AudioSource>().")]
    [SerializeField] private AudioSource _audioSource;
    [Tooltip("Loop clip to play while the flamethrower is firing.")]
    [SerializeField] private AudioClip _loopClip;
    [Range(0f, 1f)] [SerializeField] private float _loopVolume = 1f;

    [Header("Ultimate Visual Tint")]
    [Tooltip("If true, flame sprites spawned while ultimate is active will be tinted (alpha preserved).")]
    [SerializeField] private bool _tintFlamesDuringUlt = true;
    [SerializeField] private Color _flameTintDuringUlt = new Color(1f, 0.9f, 0.4f, 1f);
    [Tooltip("Optionally tint the weapon sprite while ultimate is active and firing (alpha preserved).")]
    [SerializeField] private bool _tintWeaponDuringUlt = false;
    [SerializeField] private Color _weaponTintDuringUlt = new Color(1f, 0.9f, 0.4f, 1f);

    // State
    private bool _isFiring = false;
    private float _currentRange = 0f;
    private float _tickTimer = 0f;
    private float _flameSpawnTimer = 0f;
    private Camera _camera;
    private bool _isReloading = false;
    private Color _originalWeaponColor;
    [Header("Ultimate Link (optional)")]
    [Tooltip("If set, use this ultimate reference for burn-on-hit gating. If null, we'll search up the hierarchy, then globally.")]
    [SerializeField] private EdwischUltimate _ultimateOverride;
    private EdwischUltimate _ultimate; // to check burn-on-hit state

    // Per-enemy last-hit times to rate-limit damage
    private readonly Dictionary<HealthController, float> _lastHitAt = new Dictionary<HealthController, float>();

    // Reusable buffers
    private readonly Collider2D[] _overlapBuffer = null; // will be created in Awake

    private void Awake()
    {
        _camera = Camera.main;
        if (_firePoint == null) _firePoint = transform;
        // init buffer
        var size = Mathf.Max(8, _maxOverlapBuffer);
        // cannot create readonly at runtime; use field shadow
        _overlapList = new Collider2D[size];
        // Initialize magazine
        if (_maxMagazineSize <= 0) _maxMagazineSize = 70;
        _currentMagazineSize = _maxMagazineSize;
        if (_weaponSpriteRenderer != null) _originalWeaponColor = _weaponSpriteRenderer.color;
        // Default travel ease if none set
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

        // Ultimate may live on a parent object; prefer explicit override, then parent, then global fallback
        _ultimate = _ultimateOverride != null ? _ultimateOverride : GetComponentInParent<EdwischUltimate>();
        if (_ultimate == null)
        {
            _ultimate = FindFirstObjectByType<EdwischUltimate>();
        }
    }

    // Backing array for non-alloc
    private Collider2D[] _overlapList;

    private void Update()
    {
        if (_isFiring && !_isReloading)
        {
            // Optional weapon tint while ult is active
            if (_tintWeaponDuringUlt && _weaponSpriteRenderer != null)
            {
                if (_ultimate != null && _ultimate.IsActive)
                {
                    var c = _weaponSpriteRenderer.color;
                    _weaponSpriteRenderer.color = new Color(_weaponTintDuringUlt.r, _weaponTintDuringUlt.g, _weaponTintDuringUlt.b, c.a);
                }
                else
                {
                    _weaponSpriteRenderer.color = new Color(_originalWeaponColor.r, _originalWeaponColor.g, _originalWeaponColor.b, _weaponSpriteRenderer.color.a);
                }
            }

            // Audio: ensure loop is playing
            if (_audioSource != null)
            {
                if (_loopClip != null && _audioSource.clip != _loopClip)
                {
                    _audioSource.clip = _loopClip;
                }
                _audioSource.loop = true;
                _audioSource.volume = _loopVolume;
                if (!_audioSource.isPlaying && _audioSource.clip != null)
                {
                    _audioSource.Play();
                }
            }

            // Start at full range immediately (no expansion)
            _currentRange = _maxRange;

            // Do damage ticks
            float tickInterval = 1f / Mathf.Max(0.01f, _ticksPerSecond);
            _tickTimer += Time.deltaTime;
            while (_tickTimer >= tickInterval)
            {
                _tickTimer -= tickInterval;
                ApplyDamageTick();
            }

            // Spawn flame visuals
            if (_flameSpritePrefab != null && _flamesPerSecond > 0)
            {
                float spawnInterval = 1f / _flamesPerSecond;
                _flameSpawnTimer += Time.deltaTime;
                while (_flameSpawnTimer >= spawnInterval)
                {
                    _flameSpawnTimer -= spawnInterval;
                    SpawnFlameSpriteInTriangle();
                }
            }
        }
        else
        {
            // Reset when not firing
            _currentRange = 0f;
            _tickTimer = 0f;
            _flameSpawnTimer = 0f;

            // Restore weapon color if we tinted it (avoid if reloading; reload coroutine manages color)
            if (_tintWeaponDuringUlt && _weaponSpriteRenderer != null && !_isReloading)
            {
                _weaponSpriteRenderer.color = _originalWeaponColor;
            }

            // Stop audio loop when not firing
            if (_audioSource != null && _audioSource.isPlaying)
            {
                _audioSource.Stop();
            }
        }
    }

    private void LateUpdate()
    {
        // Keep weapon from flipping visually across vertical crossings
        if (_preventWeaponFlip && _weaponSpriteRenderer != null)
        {
            var t = _weaponSpriteRenderer.transform;
            // Maintain positive world X scale by adjusting local X
            float localX = Mathf.Approximately(t.localScale.x, 0f) ? 1f : t.localScale.x;
            float parentWorldX = t.lossyScale.x;
            // If parentWorldX * sign(localX) is negative, flip local back
            if (parentWorldX * Mathf.Sign(localX) < 0f)
            {
                var s = t.localScale;
                s.x = -s.x;
                t.localScale = s;
            }
            // Also ensure SpriteRenderer flips are disabled
            _weaponSpriteRenderer.flipX = false;
            _weaponSpriteRenderer.flipY = false;
        }
    }

    // Input System hook
    public void OnFire(InputValue value)
    {
        bool pressed = value.isPressed;
        if (pressed)
        {
            if (!_isReloading && _currentMagazineSize > 0)
            {
                _isFiring = true;
            }
            else if (!_isReloading)
            {
                StartReload();
                _isFiring = false;
            }
        }
        else
        {
            _isFiring = false;
        }
    }

    // Optional: New Input System hook if you bind a Reload action
    public void OnReload(InputValue value)
    {
        if (value.isPressed) StartReload();
    }

    private void StartReload()
    {
        if (_isReloading) return;
        if (_currentMagazineSize >= _maxMagazineSize) return;
        StartCoroutine(ReloadCoroutine());
    }

    private IEnumerator ReloadCoroutine()
    {
        _isReloading = true;
        _isFiring = false;
        _tickTimer = 0f;
        _flameSpawnTimer = 0f;

        // Stop audio while reloading
        if (_audioSource != null && _audioSource.isPlaying)
        {
            _audioSource.Stop();
        }

        float reloadTime = 0f;
        float blinkInterval = 0.1f;
        float lastBlinkTime = 0f;
        bool isRed = false;

        while (reloadTime < _reloadDuration)
        {
            reloadTime += Time.deltaTime;
            if (_weaponSpriteRenderer != null && reloadTime - lastBlinkTime > blinkInterval)
            {
                isRed = !isRed;
                _weaponSpriteRenderer.color = isRed ? Color.red : _originalWeaponColor;
                lastBlinkTime = reloadTime;
            }
            yield return null;
        }

        if (_weaponSpriteRenderer != null)
            _weaponSpriteRenderer.color = _originalWeaponColor;

        _currentMagazineSize = _maxMagazineSize;
        _isReloading = false;
    }

    private void ApplyDamageTick()
    {
        // Consume one ammo per tick; auto-reload if empty
        if (_currentMagazineSize <= 0)
        {
            if (!_isReloading) StartReload();
            return; // no damage while empty
        }
        _currentMagazineSize = Mathf.Max(0, _currentMagazineSize - 1);

        // Build wedge parameters
        Vector3 apex = _firePoint.position;
        Vector3 aimDir = GetAimDirection(apex);
        float halfAngle = Mathf.Atan2(_endWidth * 0.5f, _maxRange); // constant slope
        float cosHalf = Mathf.Cos(halfAngle);
        float slope = (_endWidth * 0.5f) / _maxRange; // lateral allowance grows linearly with distance

        // Overlap all within currentRange radius from apex to limit checks
        var overlaps = Physics2D.OverlapCircleAll(apex, _currentRange, _enemyLayers);
        var hitSet = new HashSet<HealthController>();
        foreach (var col in overlaps)
        {
            if (!col) continue;
            // Enemies may keep HealthController on a parent; search in parent first
            var hc = col.GetComponentInParent<HealthController>();
            if (hc == null) continue;

            Vector3 to = (Vector3)col.transform.position - apex;
            float dist = to.magnitude;
            if (dist <= 0.0001f || dist > _currentRange) continue;
            Vector3 dir = to / dist;

            // Angle check (optional; slope check already captures the triangle)
            float dot = Vector3.Dot(aimDir, dir);
            if (dot < cosHalf) continue;

            // Lateral width test: |perpendicular offset| <= slope * dist
            float lateral = Mathf.Abs(Vector3.Cross(aimDir, dir).z) * dist; // 2D perp distance
            if (lateral > slope * dist) continue;

            if (hitSet.Add(hc))
            {
                // Guaranteed one damage instance per enemy per second
                float now = Time.time;
                const float minInterval = 1f;
                float last;
                if (_lastHitAt.TryGetValue(hc, out last))
                {
                    if ((now - last) < minInterval)
                    {
                        continue; // too soon; skip this enemy for this tick
                    }
                }
                _lastHitAt[hc] = now;
                hc.TakeDamage(_damagePerSecond);

                // If ultimate is active, apply/refresh burn DoT on this enemy
                if (_ultimate != null && _ultimate.IsActive)
                {
                    var burn = hc.GetComponent<global::BurnDoT>();
                    if (burn == null)
                    {
                        burn = hc.gameObject.AddComponent<global::BurnDoT>();
                    }
                    burn.Apply(_ultimate.BurnDps, _ultimate.BurnDuration);
                }
            }
        }

        // If we just used the last ammo, start reload
        if (_currentMagazineSize <= 0 && !_isReloading)
        {
            StartReload();
        }
    }

    private void SpawnFlameSpriteInTriangle()
    {
        if (_currentRange <= 0f) return;
        if (_isReloading) return; // no visuals during reload
        Vector3 apex = _firePoint.position;
        Vector3 aimDir = GetAimDirection(apex);

        // Perpendicular unit vector to aimDir
        Vector3 right = new Vector3(-aimDir.y, aimDir.x, 0f);

        // Choose a lateral lane at the triangle tip (v in [-1,1])
        float v = Random.Range(-1f, 1f);
        float halfWidthTip = _endWidth * 0.5f;

        // Start at apex (small forward nudge to avoid exact overlap)
        Vector3 start = apex + aimDir * 0.02f;
        // End at the tip with lateral offset clamped by triangle width
        Vector3 end = apex + aimDir * _currentRange + right * (v * halfWidthTip);

        var go = Object.Instantiate(_flameSpritePrefab, start, Quaternion.identity);
        float s = Random.Range(_flameScaleRange.x, _flameScaleRange.y);
        go.transform.localScale *= s;

        // Apply flame tint while ultimate is active (preserve alpha)
        if (_tintFlamesDuringUlt && _ultimate != null && _ultimate.IsActive)
        {
            var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var sr in srs)
            {
                if (sr == null) continue;
                var c = sr.color;
                sr.color = new Color(_flameTintDuringUlt.r, _flameTintDuringUlt.g, _flameTintDuringUlt.b, c.a);
            }
        }
        // Attach burn applicator so flames can apply burn only during ultimate
        var burnApplier = go.GetComponent<FlameBurnApplicator>();
        if (burnApplier == null)
        {
            burnApplier = go.AddComponent<FlameBurnApplicator>();
        }
        burnApplier.SetOwnerUltimate(_ultimate);
        // Neutralize any physics so the sprite doesn't fly away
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

        // Animate travel with easing from start -> end over lifetime
    StartCoroutine(TravelFlame(go, start, end, _flameLifetime));
    }

    private IEnumerator TravelFlame(GameObject go, Vector3 start, Vector3 end, float duration)
    {
        if (duration <= 0f)
        {
            go.transform.position = end;
            Destroy(go);
            yield break;
        }
        float t = 0f;
        while (t < duration && go != null)
        {
            float p = Mathf.Clamp01(t / duration);
            float k = _flameTravelEase != null ? _flameTravelEase.Evaluate(p) : p;
            go.transform.position = Vector3.LerpUnclamped(start, end, k);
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

    private void OnDrawGizmosSelected()
    {
        // Visualize max triangle from fire point toward current aim
        Transform fp = _firePoint != null ? _firePoint : transform;
        Vector3 apex = fp.position;
        Vector3 aimDir = Application.isPlaying ? GetAimDirection(apex) : (fp.right);
        float halfWidth = _endWidth * 0.5f;
        Vector3 right = new Vector3(-aimDir.y, aimDir.x, 0f);
        Vector3 tip = apex + aimDir * _maxRange;
        Vector3 leftEnd = tip - right * halfWidth;
        Vector3 rightEnd = tip + right * halfWidth;

        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawLine(apex, leftEnd);
        Gizmos.DrawLine(apex, rightEnd);
        Gizmos.DrawLine(leftEnd, rightEnd);
    }
}
