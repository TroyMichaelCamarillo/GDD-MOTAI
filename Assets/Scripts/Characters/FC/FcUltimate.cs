using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using EarthenReverie.Utility;

/// <summary>
/// FC Ultimate: 
/// 1) For 2 seconds, all enemies take 2 damage at 3 hits per second (global DoT).
/// 2) Then drop a nuclear warhead at cursor position (from sky), dealing 25 damage to enemies
///    within line-of-sight inside AoE.
/// Includes activation indicator (flashing + fade) and AoE indicator handled by FcRocket.
/// </summary>
[DisallowMultipleComponent]
public class FcUltimate : MonoBehaviour
{
    [Header("Gating")]
    [SerializeField] private UltimateCharge _ultimateCharge;

    [Header("Phase 1: Global DoT")]
    [SerializeField, Min(0f)] private float _dotDuration = 2f;
    [SerializeField, Min(0f)] private float _dotDps = 6f; // 2 damage per tick at 3 rps => 6 DPS effective; we implement by tick freq below
    [SerializeField, Min(0.01f)] private float _dotTicksPerSecond = 3f; // 3 rps
    [SerializeField] private LayerMask _enemyMask;

    [Header("Phase 2: Nuke Drop")] 
    [SerializeField] private GameObject _rocketPrefab; // must have FcRocket
    [SerializeField] private GameObject _activationIndicatorPrefab; // visual indicator at cursor before drop
    [SerializeField] private GameObject _aoeIndicatorPrefab; // passed into rocket for impact indicator
    [SerializeField, Min(0f)] private float _dropHeight = 10f;
    [SerializeField, Min(0f)] private float _dropDelay = 0.3f;
    [SerializeField, Min(0f)] private float _dropSpeed = 14f;
    [SerializeField, Min(0f)] private float _aoeRadius = 3.5f;
    [SerializeField, Min(0f)] private float _aoeDamage = 25f;
    [SerializeField] private LayerMask _losBlockers; // walls/obstacles that block LOS

    [Header("Indicator Visuals")] 
    [SerializeField] private Color _indicatorColor = new Color(1f, 0.9f, 0.1f, 0.9f);
    [SerializeField] private int _indicatorSortingOrder = 5;
    [SerializeField, Min(0f)] private float _indicatorDuration = 0.6f; // AoE indicator duration on impact
    [SerializeField] private AnimationCurve _indicatorScaleEase = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField, Min(0.01f)] private float _indicatorScaleTime = 0.2f;
    [Header("Nuke Indicator (Activation) Flash")]
    [SerializeField, Min(0f)] private float _nukeIndicatorFlashDuration = 0.6f;
    [SerializeField, Range(0f,1f)] private float _nukeIndicatorMinAlpha = 0.35f;
    [SerializeField, Min(0f)] private float _nukeIndicatorFlashSpeed = 7f;
    [Header("Nuke Indicator Lifetime")]
    [SerializeField, Min(0f)] private float _nukeIndicatorLifetime = 0.6f;
    [SerializeField, Min(0f)] private float _nukeIndicatorFade = 0.25f;

    [Header("Knockback (Impact)")]
    [SerializeField, Min(0f)] private float _knockbackForce = 6f;
    [SerializeField, Min(0f)] private float _knockbackDuration = 0.15f;

    [Header("Audio")] 
    [SerializeField] private AudioClip _alarmClip;
    [SerializeField] private AudioClip _shootClip;
    [SerializeField, Range(0f, 1f)] private float _shootVolume = 1f;
    [Tooltip("Optional extra SFX that plays right after the nuke explodes/impacts.")]
    [SerializeField] private AudioClip _postNukeClip;
    [SerializeField, Range(0f,1f)] private float _postNukeVolume = 1f;
    [SerializeField, Min(0f)] private float _postNukeDelay = 0.15f;
    private AudioSource _audio;

    [Header("Misc")] 
    [SerializeField] private Transform _firePoint; // optional
    [SerializeField] private bool _alignRocketToVelocity = true;
    [SerializeField] private float _spinDps = 0f;
    [Header("Timing")]
    [Tooltip("If true, the nuke impacts immediately after DoT ends (no descent time). If false, a rocket descends from height.")]
    [SerializeField] private bool _instantImpactAfterDot = true;
    [Tooltip("Seconds before DoT ends to start the rocket drop so it's already falling when DoT finishes.")]
    [SerializeField, Min(0f)] private float _phase2LeadIn = 1.5f;

    private Camera _cam;
    [Header("Cooldown")]
    [SerializeField] private bool _useCooldown = true;
    [SerializeField, Min(0f)] private float _cooldown = 8f;
    private float _cooldownEnd;

    private bool _running;

    private void Awake()
    {
        _cam = Camera.main;
        if (_audio == null)
        {
            _audio = GetComponent<AudioSource>();
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
            }
        }
        if (_ultimateCharge == null)
        {
            _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        }
    }

    public void OnUltimate(InputValue value)
    {
        if (!value.isPressed) return;
        if (_running) return;
        if (_ultimateCharge != null && !_ultimateCharge.IsUltimateReady()) return;
        if (_useCooldown && Time.time < _cooldownEnd) return;
        StartCoroutine(ExecuteUltimate());
    }

    private IEnumerator ExecuteUltimate()
    {
    _running = true;
    if (_useCooldown)
    {
        _cooldownEnd = Time.time + _cooldown;
    }
        // Lock target at trigger time and pre-spawn AoE indicator immediately
        Vector3 mouse = _cam != null ? _cam.ScreenToWorldPoint(Mouse.current.position.ReadValue()) : (Vector3)Mouse.current.position.ReadValue();
        mouse.z = 0f;
        if (_shootClip != null && _audio != null)
        {
            _audio.PlayOneShot(_shootClip, _shootVolume);
        }
        if (_alarmClip != null && _audio != null)
        {
            _audio.PlayOneShot(_alarmClip, _shootVolume);
        }

        // Show the NUKE (activation) indicator immediately and keep it visible through DoT + drop delay
        if (_activationIndicatorPrefab != null)
        {
            // Keep activation indicator visible through DoT only (drop starts immediately after)
            float life = Mathf.Max(0.05f, _dotDuration + 0.25f);
            var act = Instantiate(_activationIndicatorPrefab, mouse, Quaternion.identity);
            var spawner = act.GetComponent<AoeIndicatorSpawner>();
            if (spawner != null)
            {
                spawner.radius = Mathf.Max(0.1f, _aoeRadius * 0.6f);
                spawner.duration = life;
                spawner.sortingOrder = _indicatorSortingOrder;
                spawner.color = _indicatorColor;
                spawner.spawnOnStart = true;
            }
            var flash = act.GetComponent<FlashPulse>();
            if (flash == null) flash = act.AddComponent<FlashPulse>();
            // Flash for either configured flash duration or full life, whichever you prefer
            flash.Configure(_nukeIndicatorMinAlpha, 1f, _nukeIndicatorFlashSpeed, Mathf.Min(_nukeIndicatorFlashDuration <= 0f ? life : _nukeIndicatorFlashDuration, life));
            var fader = act.GetComponent<ActivationIndicatorFader>();
            if (fader == null) fader = act.AddComponent<ActivationIndicatorFader>();
            fader.Configure(life, _nukeIndicatorFade);
        }

        // If we're using the rocket path, start it during DoT with lead-in so it's already dropping as DoT ends
        bool useRocket = !_instantImpactAfterDot && _rocketPrefab != null && _dropHeight > 0f && _dropSpeed > 0f;
        if (useRocket)
        {
            StartCoroutine(SpawnRocketWithLeadIn(mouse));
        }

        // Phase 1: DoT
        yield return StartCoroutine(DoGlobalDot(mouse, _dotDuration));

        // Activation indicator was already spawned at trigger time; no need to spawn again here

        // Phase 2: Impact (instant if configured or if rocket path is not viable); otherwise the rocket is already en route
        if (_instantImpactAfterDot || !useRocket)
        {
            ImpactNow(mouse);
        }

        // Consume ultimate
        _ultimateCharge?.ResetCharge();
        _running = false;
    }

    private IEnumerator SpawnRocketWithLeadIn(Vector3 target)
    {
        float lead = Mathf.Clamp(_phase2LeadIn, 0f, _dotDuration);
        float wait = Mathf.Max(0f, _dotDuration - lead);
        if (wait > 0f)
            yield return new WaitForSeconds(wait);

        Vector3 spawn = target + Vector3.up * Mathf.Max(0f, _dropHeight);
        var go = Instantiate(_rocketPrefab, spawn, Quaternion.identity);
        var rocket = go.GetComponent<FcRocket>();
        if (rocket == null) rocket = go.AddComponent<FcRocket>();
        rocket.InitDrop(
            target: target,
            speed: Mathf.Max(0.01f, _dropSpeed),
            dropDelay: 0f,
            alignToVelocity: _alignRocketToVelocity,
            spinDps: _spinDps,
            damage: _aoeDamage,
            radius: _aoeRadius,
            enemyMask: _enemyMask,
            indicatorPrefab: _aoeIndicatorPrefab,
            indicatorDuration: _indicatorDuration,
            indicatorScaleEase: _indicatorScaleEase,
            indicatorScaleTime: _indicatorScaleTime,
            indicatorSortingOrder: _indicatorSortingOrder,
            indicatorTint: _indicatorColor,
            knockbackForce: _knockbackForce,
            knockbackDuration: _knockbackDuration
        );
        if (_losBlockers.value != 0)
        {
            rocket.SetLineOfSightBlockers(_losBlockers);
        }
        // Play launch SFX
        
        // When the rocket explodes, play optional post-nuke SFX after a short delay
        rocket.Exploded += () =>
        {
            if (this == null) return; // owner destroyed
            if (!isActiveAndEnabled) return;
            if (_postNukeClip == null || _audio == null) return;
            StartCoroutine(PlayPostNukeAfterDelay(_postNukeDelay));
        };
    }

    private void ImpactNow(Vector3 center)
    {
        // Play fire/impact SFX
        if (_shootClip != null && _audio != null)
        {
            _audio.PlayOneShot(_shootClip, _shootVolume);
        }

        // Spawn AoE indicator (mirrors FcRocket behavior)
        if (_aoeIndicatorPrefab != null)
        {
            var go = Instantiate(_aoeIndicatorPrefab, center, Quaternion.identity);
            var spawner = go.GetComponent<AoeIndicatorSpawner>();
            if (spawner != null)
            {
                spawner.radius = _aoeRadius;
                spawner.duration = _indicatorDuration;
                spawner.sortingOrder = _indicatorSortingOrder;
                spawner.color = _indicatorColor;
                spawner.spawnOnStart = true;
            }
            else
            {
                var sr = go.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    var c = sr.color; c.r = _indicatorColor.r; c.g = _indicatorColor.g; c.b = _indicatorColor.b; c.a = _indicatorColor.a; sr.color = c;
                    sr.sortingOrder = _indicatorSortingOrder;
                    float diameter = _aoeRadius * 2f;
                    float spriteWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
                    float targetScale = spriteWidth > 0.0001f ? (diameter / spriteWidth) : 1f;
                    go.transform.localScale = Vector3.one * 0.01f;
                    var fade = go.GetComponent<SpriteFadeAndDestroy>();
                    if (fade == null) fade = go.AddComponent<SpriteFadeAndDestroy>();
                    fade.duration = _indicatorDuration;
                    var scaler = go.AddComponent<ScaleEase>();
                    scaler.Init(targetScale, _indicatorScaleTime, _indicatorScaleEase);
                }
            }
        }

        // Apply AoE damage and knockback with LOS gating
        Collider2D[] hits;
        if (_enemyMask.value != 0)
            hits = Physics2D.OverlapCircleAll(center, _aoeRadius, _enemyMask);
        else
            hits = Physics2D.OverlapCircleAll(center, _aoeRadius);

        if (hits == null || hits.Length == 0) return;
        foreach (var hit in hits)
        {
            if (hit == null) continue;
            if (_enemyMask.value == 0 && !hit.CompareTag("Enemy")) continue;

            if (_losBlockers.value != 0)
            {
                Vector2 to = (Vector2)hit.bounds.center - (Vector2)center;
                float dist = to.magnitude;
                if (dist > 0.0001f)
                {
                    Vector2 dir = to / dist;
                    var block = Physics2D.Raycast(center, dir, dist, _losBlockers);
                    if (block.collider != null)
                    {
                        continue; // blocked
                    }
                }
            }

            var health = hit.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_aoeDamage);
            }

            if (_knockbackForce > 0f)
            {
                Vector2 dir = ((Vector2)hit.transform.position - (Vector2)center);
                float dist = dir.magnitude;
                if (dist > 0.0001f) dir /= dist; else dir = Random.insideUnitCircle.normalized;
                float falloff = Mathf.Clamp01(1f - (dist / Mathf.Max(0.0001f, _aoeRadius)));
                float force = _knockbackForce * falloff;
                var rb = hit.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
                {
                    rb.AddForce(dir * force, ForceMode2D.Impulse);
                }
                else
                {
                    var kb = hit.GetComponent<KnockbackDisplacer>();
                    if (kb == null) kb = hit.gameObject.AddComponent<KnockbackDisplacer>();
                    kb.StartDisplace(dir * force, _knockbackDuration);
                }
            }
        }

        // Schedule post-nuke SFX in instant-impact path
        if (_postNukeClip != null && _audio != null)
        {
            StartCoroutine(PlayPostNukeAfterDelay(_postNukeDelay));
        }
    }
    private IEnumerator DoGlobalDot(Vector3 center, float duration)
    {
        float tickInterval = 1f / Mathf.Max(0.01f, _dotTicksPerSecond);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            // Global DoT: damage every enemy in the scene (no radius, no LOS gating)
            var all = FindObjectsByType<HealthController>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var hc = all[i];
                if (hc == null) continue;
                var go = hc.gameObject;
                // Filter to enemies only
                bool isEnemy = go.CompareTag("Enemy");
                if (!isEnemy && _enemyMask.value != 0)
                {
                    isEnemy = ((_enemyMask.value & (1 << go.layer)) != 0);
                }
                if (!isEnemy) continue;
                hc.TakeDamage(2f); // 2 damage per tick
            }

            yield return new WaitForSeconds(tickInterval);
            elapsed += tickInterval;
        }
    }

    private IEnumerator PlayPostNukeAfterDelay(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);
        if (_postNukeClip != null && _audio != null)
        {
            _audio.PlayOneShot(_postNukeClip, _postNukeVolume);
        }
    }
}
