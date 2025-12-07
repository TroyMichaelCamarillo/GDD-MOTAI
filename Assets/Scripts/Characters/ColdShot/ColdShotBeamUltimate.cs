using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public class ColdShotBeamUltimate : MonoBehaviour
{
    [Header("Channel Core (Toggle Mode)")]
    [SerializeField, Min(0.25f)] private float _channelMax = 5f; // maximum auto-charge duration before forced cancel (if player forgets to fire)
    [SerializeField, Min(0.05f)] private float _minHoldToBurst = 0.4f; // (legacy) no longer required in toggle mode; retained for backwards compatibility
    [SerializeField, Min(0f)] private float _cooldown = 30f;
    [Tooltip("Cooldown applied if charge auto-cancels by exceeding max hold time (overcharge). If <= 0 uses normal cooldown.")]
    [SerializeField, Min(0f)] private float _overchargeCooldown = 5f;
    [SerializeField, Range(0.05f,1f)] private float _channelMoveSpeedMultiplier = 0.5f;
    [SerializeField] private LayerMask _hitMask;
    [SerializeField] private LayerMask _projectileMask; // hostile projectiles to destroy

    [Header("Charge Shot Core")] 
    [Tooltip("Maximum beam reach in world units.")] [SerializeField, Min(0f)] private float _range = 25f;
    [Tooltip("Starting beam width at the shortest possible release.")] [SerializeField, Min(0.05f)] private float _startBeamWidth = 0.4f;
    [Tooltip("Maximum beam width at full charge.")] [SerializeField, Min(0.05f)] private float _maxBeamWidth = 1.2f;
    [Tooltip("Curve mapping normalized charge progress (0..1) to width growth fraction (0..1)."), SerializeField] private AnimationCurve _chargeGrowthCurve = AnimationCurve.EaseInOut(0,0,1,1);
    [Tooltip("If true, range no longer scales with charge (constant _range)."), SerializeField] private bool _disableRangeScaling = true;
    [Tooltip("(Legacy) Beam length at start if range scaling enabled."), SerializeField, Min(0f)] private float _chargeStartRange = 6f;
    [Tooltip("(Legacy) Range max multiplier if range scaling enabled."), SerializeField, Min(1f)] private float _chargeMaxRangeMultiplier = 1.6f;
    [Header("Sniper Sprite Swap")]
[Tooltip("Sprite to use for the sniper rifle during ultimate channeling.")]
[SerializeField] private Sprite _ultimateSniperSprite;
private Sprite _originalSniperSprite;
[SerializeField] private SpriteRenderer _sniperSpriteRenderer;

    [Header("Fired Beam Damage")] 
    [Tooltip("Minimum damage at the shortest possible release.")] [SerializeField, Min(0)] private int _minBeamDamage = 10;
    [Tooltip("Maximum damage at full charge time.")] [SerializeField, Min(1)] private int _maxBeamDamage = 30;
    [Tooltip("Optional separate curve for damage scaling; if null uses charge growth curve.")] [SerializeField] private AnimationCurve _damageCurve = null; // falls back to _chargeGrowthCurve
    [Tooltip("Extra range multiplier for projectile destruction sweep (relative to beam length).")] [SerializeField, Range(1f,5f)] private float _burstProjectileDestroyMultiplier = 1f;

    [Header("Integration / Restrictions")]
    [Tooltip("Cancel stealth when channel starts.")] [SerializeField] private bool _cancelStealth = true;
    [Tooltip("Block mine ability while channeling (if script present)." )] [SerializeField] private bool _blockMines = true;
    [Tooltip("Block primary fire while channeling (sniper)." )] [SerializeField] private bool _blockPrimary = true;

    [Header("Cancel / Interrupts")] 
    [Tooltip("Cancel charging if player becomes invisible (stealth)." )] [SerializeField] private bool _cancelIfInvisible = true;

    [Header("Visual References")]
    [SerializeField] private GameObject _beamGunVisual; // assign the "Cold Shot Laser Gun" child here
    [SerializeField] private LineRenderer _lineRenderer; // optional; created at runtime if null
    // Removed legacy stretch sprite beam; using line flash + optional prefab weapon instead
    

    [Header("Ultimate Gun Prefab Visual")] 
    [Tooltip("Prefab to spawn ONLY while charging the ultimate (e.g., large laser rifle). If null, falls back to enabling _beamGunVisual GameObject.")]
    [SerializeField] private GameObject _ultimateGunPrefab;
    [Tooltip("Local offset applied after rotation towards aim (in prefab's local forward = +X).")]
    [SerializeField] private Vector3 _ultimateGunLocalOffset = Vector3.zero;
    private GameObject _spawnedUltimateGun;
    [Tooltip("Override local scale applied to spawned ultimate gun prefab (1,1,1 = use prefab's own)."), SerializeField]
    private Vector3 _ultimateGunBaseScale = Vector3.one;
    [Tooltip("If > 1, the gun will scale up to this multiplier at full charge (applied to base scale)."), SerializeField, Min(1f)]
    private float _ultimateGunMaxScaleMultiplier = 1f;
    [Tooltip("Curve for gun scaling over charge time (0..1). Falls back to charge growth curve if null."), SerializeField]
    private AnimationCurve _gunScaleCurve = null;
    [Header("Ultimate Gun Auto Fit")]
    [Tooltip("Attempt to re-center the spawned gun so its visual bounds center aligns with the player/muzzle origin.")]
    [SerializeField] private bool _autoPivotCenterGun = true;
    [Tooltip("Auto-scale gun height relative to player body sprite (assign body sprite below).")]
    [SerializeField] private bool _autoScaleGunToPlayer = false;
    [Tooltip("Player body SpriteRenderer used for auto scaling; if null, first SpriteRenderer on this object is used.")]
    [SerializeField] private SpriteRenderer _playerBodySprite;
    [Tooltip("Target fraction of player height the gun should occupy when spawned (only if auto scale enabled).")]
    [SerializeField, Min(0.05f)] private float _autoScaleTargetPlayerHeightFraction = 0.9f;
    private Vector3 _runtimeGunExtraOffset = Vector3.zero; // computed pivot compensation (local)

    [Header("Ghost Preview Line")]
    [Tooltip("Show a translucent line while charging to preview the beam path & current width.")]
    [SerializeField] private bool _enableGhostLine = true;
    [Tooltip("Color of the ghost preview line (alpha controls transparency).")]
    [SerializeField] private Color _ghostLineColor = new Color(0.3f,0.7f,1f,0.25f);
    [Tooltip("Optional separate material for the ghost line. If null a default sprite material is used.")]
    [SerializeField] private Material _ghostLineMaterial;
    [Tooltip("If true, ghost line width also interpolates from start to max like the final beam.")]
    [SerializeField] private bool _ghostReflectsWidthGrowth = true;
    private LineRenderer _ghostLine;

    [Header("Audio")] 
    [SerializeField] private AudioClip _fireSfx;
    [SerializeField] private AudioClip _chargeLoopSfx;
    [SerializeField] private AudioClip _tickSfx;
    [SerializeField, Range(0f,1f)] private float _sfxVolume = 1f;
    [SerializeField] private AudioSource _fireAudioSource;

    [Header("Beam Visual Tweaks")] 
    [SerializeField] private Color _beamColorStart = new Color(0.3f,0.7f,1f,0.95f); // blue-ish
    [SerializeField] private Color _beamColorEnd = new Color(0.1f,0.4f,1f,0.5f);
    [Tooltip("Optional muzzle override. If set, beam originates here instead of this transform position.")] [SerializeField] private Transform _muzzle;
    [Tooltip("If no muzzle transform is provided, this local offset (relative to this object) is applied to the origin BEFORE aiming. Useful to shift beam forward so it doesn't start at player center.")] [SerializeField] private Vector2 _localOriginOffset = Vector2.zero;
    [Tooltip("If true, when an ultimate gun prefab is spawned the system attempts to use its forward (+X) bounds edge as the beam origin (plus Local Origin Offset). Overrides muzzle if muzzle is null.")] [SerializeField] private bool _useGunTipAsOrigin = true;
    [Tooltip("Layers that block / clamp the beam visual length (e.g., walls). Leave empty for unrestricted.")] [SerializeField] private LayerMask _beamBlockMask;
    [Header("Beam Shape Taper")] 
    [Tooltip("If assigned, the beam uses multiple segments and evaluates this curve from 0 (origin) to 1 (tip) to set width. Value 0 = pinch, 1 = full width. Leave null for flat width.")]
    [SerializeField] private AnimationCurve _widthOverLengthCurve = null; // null => uniform
    [Tooltip("Number of segments for tapered beam (including start & end). Higher = smoother.")]
    [SerializeField, Range(2,32)] private int _taperSegments = 8;
    [Tooltip("If true, ghost preview also shows tapered shape.")]
    [SerializeField] private bool _taperAffectsGhost = true;
    // Gun sprite swap removed per user request (fields & logic stripped)

    // Removed legacy continuous channel growth features for new charge-fire design

    [Header("Auto Hide Gun Visual")] 
    [Tooltip("If true, the beam gun visual object will stay hidden whenever Space is not currently held (even outside channel). It will appear only during an active channel.")] [SerializeField] private bool _autoHideGunWhenIdle = true;

    [Header("Ultimate Charge (Shared Component)")]
    [Tooltip("Reference to a generic UltimateCharge component that determines if the beam ultimate can be used.")]
    [SerializeField] private UltimateCharge _ultimateCharge; // will attempt auto-fetch if left null
    [Tooltip("If true, logs readiness checks and usage related to the UltimateCharge component.")]
    [SerializeField] private bool _debugUltimateCharge = false;
    private bool UltimateReady => _ultimateCharge != null && _ultimateCharge.IsUltimateReady();
    private bool _charging = false;
    private bool _onCooldown = false; // Now only used for overcharge cooldown
    private float _cooldownEnd = 0f;
    private float _chargeStartTime;
    private bool _inputProcessedThisFrame = false;


    private MovementBase _movementBase;
    private float _originalSpeed;
    private AudioSource _audioSource;
    private ColdShotStealth _stealth;
    private ColdShotMineAbility _mineAbility;
    private ColdShotSniper _sniper; // assumed script name for primary
    private Coroutine _channelRoutine;
    // Toggle mode: first Space press starts charging, second Space press fires. No hold tracking variable needed.

    // Cached per-frame beam state used by both visuals and damage
    private Vector2 _beamOrigin;
    private Vector2 _beamDir;
    private float _beamEffectiveLength;
    private float _beamWidth; // dynamically computed at fire time based on charge

    // (Removed) Sorting order management fields stripped per user request

    private PlayerShoot _playerShoot;

    private void Awake()
    {
        // Find UltimateController in the scene
        GameObject ultimateController = GameObject.Find("UltimateController");
        if (ultimateController != null && _ultimateCharge == null)
        {
            _ultimateCharge = ultimateController.GetComponent<UltimateCharge>();
            if (_debugUltimateCharge) Debug.Log("[ColdShotBeamUltimate] Found UltimateCharge on UltimateController", this);
        }

        _movementBase = GetComponent<MovementBase>() ?? GetComponentInParent<MovementBase>();
        if (_movementBase != null) _originalSpeed = _movementBase.GetSpeed();
        _stealth = GetComponent<ColdShotStealth>() ?? GetComponentInParent<ColdShotStealth>();
        _mineAbility = GetComponent<ColdShotMineAbility>() ?? GetComponentInParent<ColdShotMineAbility>();
        _sniper = GetComponent<ColdShotSniper>() ?? GetComponentInParent<ColdShotSniper>();
        _playerShoot = GetComponent<PlayerShoot>() ?? GetComponentInParent<PlayerShoot>();
        if (_ultimateCharge == null)
        {
            _ultimateCharge = GetComponent<UltimateCharge>() ?? GetComponentInParent<UltimateCharge>();
        }
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
        }
        _originalSniperSprite = _sniperSpriteRenderer.sprite;

        // Hide gun visual until ultimate is actually channeled
        if (_beamGunVisual != null)
        {
            _beamGunVisual.SetActive(false);
        }

        // Sorting order feature removed

        // Gun sprite swap logic removed

    // initialize removed dynamic width system

        if (_lineRenderer == null)
        {
            GameObject lrObj = new GameObject("BeamLineRenderer");
            lrObj.transform.SetParent(transform, false);
            _lineRenderer = lrObj.AddComponent<LineRenderer>();
            _lineRenderer.enabled = false;
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.positionCount = 2; // may be overridden for taper
            _lineRenderer.startWidth = _beamWidth; // fallback before first fire
            _lineRenderer.endWidth = _beamWidth;
            _lineRenderer.material = new Material(Shader.Find("Sprites/Default"));
            _lineRenderer.startColor = new Color(1f, 0.9f, 0.4f, 0.9f);
            _lineRenderer.endColor = new Color(1f, 0.4f, 0.1f, 0.6f);
        }

        if (_enableGhostLine && _ghostLine == null)
        {
            GameObject gObj = new GameObject("BeamGhostLine");
            gObj.transform.SetParent(transform, false);
            _ghostLine = gObj.AddComponent<LineRenderer>();
            _ghostLine.enabled = false;
            _ghostLine.useWorldSpace = true;
            _ghostLine.positionCount = 2; // may expand if taper ghost enabled
            _ghostLine.startWidth = _startBeamWidth;
            _ghostLine.endWidth = _startBeamWidth;
            _ghostLine.material = _ghostLineMaterial ? _ghostLineMaterial : new Material(Shader.Find("Sprites/Default"));
            _ghostLine.startColor = _ghostLineColor;
            _ghostLine.endColor = _ghostLineColor;
            // Sorting order feature removed; default order used
        }

        // Legacy sprite beam fully removed
    }

    private void Update()
    {
        _inputProcessedThisFrame = false; // Reset at start of frame
        
        // No passive gain; gating purely by primary shot count now.
        // Toggle keyboard handling: press = start (if idle & off cooldown) OR fire (if currently charging)
        if (Keyboard.current != null && !_inputProcessedThisFrame)
        {
            var kb = Keyboard.current;
            if (kb.spaceKey.wasPressedThisFrame)
            {
                _inputProcessedThisFrame = true;
                if (_charging)
                {
                    FireChargedBeam();
                }
                else
                {
                    TryStartCharge();
                }
            }
        }

        // Check for primary fire input to fire the beam while charging
        // Only check if we haven't already processed input this frame
        if (_charging && _playerShoot != null && !_inputProcessedThisFrame)
        {
            // Check if primary fire is being pressed
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                _inputProcessedThisFrame = true;
                FireChargedBeam();
            }
        }

        // Auto hide visuals when not charging
        if (!_charging)
        {
            if (_spawnedUltimateGun != null)
            {
                DespawnUltimateGunPrefab();
            }
            else if (_beamGunVisual != null && _beamGunVisual.activeSelf && _autoHideGunWhenIdle)
            {
                _beamGunVisual.SetActive(false);
            }
        }
    }

    public void OnBeam(InputValue value)
    {
        // Only process if we haven't already handled input this frame
        if (_inputProcessedThisFrame) return;
        
        // Input System action: treat every performed press as a toggle
        if (!value.isPressed) return; // ignore release/cancel events
        
        _inputProcessedThisFrame = true;
        if (_charging)
        {
            FireChargedBeam();
        }
        else
        {
            TryStartCharge();
        }
    }

    private void TryStartCharge()
    {
        // REMOVED: if (_onCooldown) return;
        if (!UltimateReady)
        {
            if (_debugUltimateCharge) Debug.Log("[ColdShotBeamUltimate] Ultimate not ready (UltimateCharge)." , this);
            return; // charge not ready
        }
        if (_channelRoutine != null) StopCoroutine(_channelRoutine);
        _channelRoutine = StartCoroutine(ChargeRoutine());
    }


    private IEnumerator ChargeRoutine()
{
    _charging = true;
    _chargeStartTime = Time.time;
    
    // Play tick sound on activation
    if (_tickSfx && _audioSource)
    {
        _audioSource.PlayOneShot(_tickSfx, _sfxVolume);
    }
    // Swap to ultimate sniper sprite
    if (_sniperSpriteRenderer != null && _ultimateSniperSprite != null)
    {
        _sniperSpriteRenderer.sprite = _ultimateSniperSprite;
    }
        if (_stealth != null)
        {
            _stealth.NotifyBeamUltimateStart();
        }
        // Visual handling: spawn prefab or enable fallback object
        if (_ultimateGunPrefab != null)
        {
            SpawnUltimateGunPrefab();
        }
        else if (_beamGunVisual != null)
        {
            _beamGunVisual.SetActive(true);
        }
        if (_movementBase != null) _movementBase.SetSpeed(_originalSpeed * _channelMoveSpeedMultiplier);
        if (_cancelStealth && _stealth != null && _stealth.IsInvisible) _stealth.CancelStealthEarly();
        if (_chargeLoopSfx && _audioSource)
        {
            _audioSource.clip = _chargeLoopSfx;
            _audioSource.loop = true;
            _audioSource.volume = _sfxVolume;
            _audioSource.Play();
        }
        // Hide beam flash line during charge until fired
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        // No sprite swapping

        while (_charging)
        {
            float elapsed = Time.time - _chargeStartTime;
            // Continuously rotate prefab (or fallback visual) to current aim
            if (_spawnedUltimateGun != null)
            {
                UpdateUltimateGunOrientation();
                UpdateUltimateGunScale(elapsed);
            }
            else if (_beamGunVisual != null && _beamGunVisual.activeSelf)
            {
                UpdateUltimateGunOrientation(_beamGunVisual.transform);
            }
            // Sorting order feature removed

            // Update ghost preview line
            if (_enableGhostLine && _ghostLine != null)
            {
                ComputeBeamAim(out var gOrigin, out var gDir, out var gLen);
                float t = Mathf.Clamp01(_channelMax <= 0f ? 1f : (elapsed / _channelMax));
                float curveT = _chargeGrowthCurve != null ? Mathf.Clamp01(_chargeGrowthCurve.Evaluate(t)) : t;
                float width = _ghostReflectsWidthGrowth ? Mathf.Lerp(_startBeamWidth, _maxBeamWidth, curveT) : _startBeamWidth;
                _ghostLine.enabled = true;
                if (_taperAffectsGhost && _widthOverLengthCurve != null && _taperSegments >= 2)
                {
                    int segs = Mathf.Clamp(_taperSegments, 2, 32);
                    _ghostLine.positionCount = segs;
                    for (int i = 0; i < segs; i++)
                    {
                        float f = (float)i / (segs - 1);
                        Vector2 p = gOrigin + gDir * (gLen * f);
                        _ghostLine.SetPosition(i, p);
                    }
                    // Use width curve to set start/end width approximations
                    _ghostLine.startWidth = width * Mathf.Max(0.01f, _widthOverLengthCurve.Evaluate(0f));
                    _ghostLine.endWidth = width * Mathf.Max(0.01f, _widthOverLengthCurve.Evaluate(1f));
                }
                else
                {
                    _ghostLine.positionCount = 2;
                    _ghostLine.startWidth = width;
                    _ghostLine.endWidth = width;
                    _ghostLine.SetPosition(0, gOrigin);
                    _ghostLine.SetPosition(1, gOrigin + gDir * gLen);
                }
            }
            if (elapsed >= _channelMax)
            {
                // Auto-cancel after max charge time if player still holding => reduced cooldown
                CancelCharge(true);
                yield break;
            }
            if (_cancelIfInvisible && _stealth != null && _stealth.IsInvisible)
            {
                CancelCharge();
                yield break;
            }
            yield return null;
        }
    }

    private void FireChargedBeam()
{
    if (!_charging) return;
    
    // Temporarily disable PlayerShoot to prevent audio overlap
    if (_playerShoot != null)
    {
        _playerShoot.SetCanShoot(false);
    }
    
    ComputeBeamAim(out _beamOrigin, out _beamDir, out _beamEffectiveLength);
    _charging = false;
    
    // Play fire sound on the separate AudioSource
    if (_fireSfx && _fireAudioSource)
    {
        _fireAudioSource.PlayOneShot(_fireSfx, _sfxVolume);
    }
    
    // NOW stop the charge loop and restore settings
    RestoreAfterCharge();
    
    if (_stealth != null)
    {
        _stealth.NotifyBeamUltimateFire();
    }
    
        // Revert sniper sprite
        RevertSniperSprite();
        DespawnUltimateGunPrefab();
        if (_ghostLine != null) _ghostLine.enabled = false;
        int finalDamage = ComputeChargedDamage();
    ApplyDamageLine(_beamOrigin, _beamDir, finalDamage, _beamEffectiveLength);
        if (_projectileMask.value != 0)
        {
            float projRange = _beamEffectiveLength * _burstProjectileDestroyMultiplier;
            float ang = Mathf.Atan2(_beamDir.y, _beamDir.x) * Mathf.Rad2Deg;
            Vector2 boxCenter = _beamOrigin + _beamDir * (projRange * 0.5f);
            float damageWidth = Mathf.Max(_beamWidth, 0.1f);
            Vector2 boxSize = new Vector2(projRange, damageWidth);
            Collider2D[] projColliders = Physics2D.OverlapBoxAll(boxCenter, boxSize, ang, _projectileMask);
            HashSet<GameObject> destroyed = new HashSet<GameObject>();
            foreach (var col in projColliders)
            {
                if (col == null) continue;
                GameObject root = col.transform.root.gameObject;
                if (!destroyed.Contains(root))
                {
                    Destroy(root);
                    destroyed.Add(root);
                }
            }
        }
        StartCoroutine(CooldownRoutine());
        // Flash beam visual once
        ShowFiredBeamFlash();
        if (_playerShoot != null)
    {
        StartCoroutine(ReenablePlayerShoot());
    }
        // Reset / consume generic ultimate charge via its API
        if (_ultimateCharge != null)
        {
            _ultimateCharge.ResetCharge();
            if (_debugUltimateCharge) Debug.Log("[ColdShotBeamUltimate] Ultimate fired: resetting UltimateCharge.", this);
        }
        // No sprite restoration needed
    }

    private void CancelCharge(bool overcharge = false)
{
    if (!_charging) return;
    _charging = false;
    RestoreAfterCharge();
        if (_beamGunVisual != null && _autoHideGunWhenIdle) _beamGunVisual.SetActive(false);
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        // Revert sniper sprite
        RevertSniperSprite();
        DespawnUltimateGunPrefab();
        if (_ghostLine != null) _ghostLine.enabled = false;
        // No sprite restoration needed
        // Start cooldown even on cancel to prevent spam (reduced if overcharge)
        float cd = overcharge && _overchargeCooldown > 0f ? _overchargeCooldown : _cooldown;
        StartCoroutine(CooldownRoutine(cd));
    }

    // Public helper for UI if needed
    public bool IsUltimateReadyExternal() => UltimateReady;
    public float GetUltimateChargePercentSafe()
    {
        if (_ultimateCharge == null) return 1f; // treat as always ready if no component
        return _ultimateCharge.GetChargePercentage();
    }
    private IEnumerator ReenablePlayerShoot()
{
    // Wait enough time to ensure PlayerShoot doesn't process the same input
    yield return new WaitForSeconds(0.1f);
    _playerShoot.SetCanShoot(true);
}

    private void ClampAndMaybeNotifyCharge() { }

    // Removed legacy charge API methods.

    // Removed per-tick damage (old continuous channel design)

    private void ApplyDamageLine(Vector2 origin, Vector2 dir, int damage, float range)
    {
        if (damage <= 0) return;
        HashSet<HealthController> unique = new HashSet<HealthController>();
        // Central thin ray
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, range, _hitMask);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null) continue;
            var hc = hits[i].collider.GetComponent<HealthController>();
            if (hc != null) unique.Add(hc);
        }
        // Width sweep to match visual thickness
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 boxCenter = origin + dir * (range * 0.5f);
    float damageWidth = Mathf.Max(_beamWidth, 0.1f);
    Vector2 boxSize = new Vector2(range, damageWidth);
        Collider2D[] wide = Physics2D.OverlapBoxAll(boxCenter, boxSize, ang, _hitMask);
        for (int i = 0; i < wide.Length; i++)
        {
            if (wide[i] == null) continue;
            var hc = wide[i].GetComponent<HealthController>();
            if (hc != null) unique.Add(hc);
        }
        foreach (var hc in unique)
        {
            hc.TakeDamage(damage);
        }
    }

    // Removed dynamic width growth system
    private void RevertSniperSprite()
{
    if (_sniperSpriteRenderer != null && _originalSniperSprite != null)
    {
        _sniperSpriteRenderer.sprite = _originalSniperSprite;
    }
}

    private void ShowFiredBeamFlash()
    {
        // Compute again (already computed earlier) if needed for safety
        Vector3 origin3 = _beamOrigin;
        Vector3 dir3 = _beamDir;
        float visLen = _beamEffectiveLength;
        // Compute final width for flash based on charge
        float elapsed = Mathf.Max(0f, Time.time - _chargeStartTime);
        float t = Mathf.Clamp01(_channelMax <= 0f ? 1f : elapsed / _channelMax);
        float curveT = _chargeGrowthCurve != null ? Mathf.Clamp01(_chargeGrowthCurve.Evaluate(t)) : t;
        _beamWidth = Mathf.Lerp(_startBeamWidth, _maxBeamWidth, curveT);
        if (_lineRenderer != null)
        {
            _lineRenderer.enabled = true;
            _lineRenderer.startColor = _beamColorStart;
            _lineRenderer.endColor = _beamColorEnd;
            if (_widthOverLengthCurve != null && _taperSegments >= 2)
            {
                int segs = Mathf.Clamp(_taperSegments, 2, 32);
                _lineRenderer.positionCount = segs;
                for (int i = 0; i < segs; i++)
                {
                    float f = (float)i / (segs - 1);
                    Vector3 p = origin3 + dir3 * (visLen * f);
                    _lineRenderer.SetPosition(i, p);
                }
                // LineRenderer only supports start & end width directly; for interior taper we approximate by start/end and let material handle rest.
                float startW = _beamWidth * Mathf.Max(0.01f, _widthOverLengthCurve.Evaluate(0f));
                float endW = _beamWidth * Mathf.Max(0.01f, _widthOverLengthCurve.Evaluate(1f));
                _lineRenderer.startWidth = startW;
                _lineRenderer.endWidth = endW;
            }
            else
            {
                _lineRenderer.positionCount = 2;
                _lineRenderer.startWidth = _beamWidth;
                _lineRenderer.endWidth = _beamWidth;
                _lineRenderer.SetPosition(0, origin3);
                _lineRenderer.SetPosition(1, origin3 + dir3 * visLen);
            }
        }
        StartCoroutine(BeamFlashHideRoutine());
    }

    [SerializeField, Min(0.01f)] private float _beamFlashDuration = 0.15f;
    private IEnumerator BeamFlashHideRoutine()
    {
        yield return new WaitForSeconds(_beamFlashDuration);
        if (_lineRenderer != null) _lineRenderer.enabled = false;
        if (_beamGunVisual != null && _autoHideGunWhenIdle) _beamGunVisual.SetActive(false);
        if (_spawnedUltimateGun != null) DespawnUltimateGunPrefab();
    }

    private void ComputeBeamAim(out Vector2 origin, out Vector2 dir, out float effectiveLength)
    {
        // 1. Base origin from explicit muzzle if provided
        if (_muzzle != null)
        {
            origin = _muzzle.position;
        }
        else
        {
            // 2. If using gun tip and a spawned ultimate gun exists, approximate its front bound in +X local direction
            if (_useGunTipAsOrigin && _spawnedUltimateGun != null)
            {
                origin = ApproximateGunTipWorldPosition();
            }
            else if (_useGunTipAsOrigin && _beamGunVisual != null && _beamGunVisual.activeSelf)
            {
                origin = ApproximateGunTipWorldPosition(_beamGunVisual.transform);
            }
            else
            {
                // 3. Fallback to this transform position
                origin = transform.position;
            }
            // Apply local offset relative to base transform (not gun) for consistency
            if (_localOriginOffset != Vector2.zero)
            {
                origin += (Vector2)transform.TransformVector(_localOriginOffset);
            }
        }
        dir = transform.right;
        var cam = Camera.main;
        if (cam != null && Mouse.current != null)
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector3 mw = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -cam.transform.position.z));
            Vector2 diff = (Vector2)mw - origin;
            if (diff.sqrMagnitude > 0.0004f) dir = diff.normalized;
        }
        float desired = GetDynamicRange();
        float maxLen = desired;
        if (_beamBlockMask.value != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(origin, dir, desired, _beamBlockMask);
            if (hit.collider != null) maxLen = hit.distance;
        }
        effectiveLength = maxLen;
    }

    private float GetDynamicRange()
    {
        if (_disableRangeScaling)
        {
            return _range; // fixed range
        }
        float elapsed = Mathf.Max(0f, Time.time - _chargeStartTime);
        float t = Mathf.Clamp01(_channelMax <= 0f ? 1f : elapsed / _channelMax);
        float curveT = _chargeGrowthCurve != null ? Mathf.Clamp01(_chargeGrowthCurve.Evaluate(t)) : t;
        float targetMax = _range * _chargeMaxRangeMultiplier;
        return Mathf.Lerp(_chargeStartRange, targetMax, curveT);
    }

    private int ComputeChargedDamage()
    {
        float elapsed = Mathf.Max(0f, Time.time - _chargeStartTime);
        float t = Mathf.Clamp01(_channelMax <= 0f ? 1f : elapsed / _channelMax);
        AnimationCurve curve = _damageCurve != null ? _damageCurve : _chargeGrowthCurve;
        float curveT = curve != null ? Mathf.Clamp01(curve.Evaluate(t)) : t;
        float dmg = Mathf.Lerp(_minBeamDamage, _maxBeamDamage, curveT);
        return Mathf.RoundToInt(dmg);
    }

    // Minimum hold removed – beam fires upon release any time before timeout

    private void RestoreAfterCharge()
{
    if (_movementBase != null) _movementBase.SetSpeed(_originalSpeed);
    if (_audioSource)
    {
        // Only stop if we're playing the charge loop
        if (_audioSource.isPlaying && _audioSource.loop)
        {
            _audioSource.Stop();
        }
        _audioSource.loop = false;
    }
    // Sorting order feature removed
}

    private IEnumerator CooldownRoutine(float custom = -1f)
    {
        _onCooldown = true;
        float use = custom > -0.5f ? custom : _cooldown;
        _cooldownEnd = Time.time + use;
        yield return new WaitForSeconds(use);
        _onCooldown = false;
    }

    public bool IsCharging => _charging;
    public float CooldownRemaining => _onCooldown ? Mathf.Max(0f, _cooldownEnd - Time.time) : 0f;

    #region Ultimate Gun Prefab Helpers
    private void SpawnUltimateGunPrefab()
    {
        if (_ultimateGunPrefab == null || _spawnedUltimateGun != null) return;
        Transform baseTf = _muzzle != null ? _muzzle : transform;
        _spawnedUltimateGun = Instantiate(_ultimateGunPrefab, baseTf.position, baseTf.rotation);
        _spawnedUltimateGun.transform.SetParent(transform, true);
        UpdateUltimateGunOrientation();
        // apply base scale immediately
        if (_ultimateGunBaseScale != Vector3.zero)
        {
            _spawnedUltimateGun.transform.localScale = _ultimateGunBaseScale;
        }
        _runtimeGunExtraOffset = Vector3.zero; // reset

        // Collect gun bounds
        var gunRenderers = _spawnedUltimateGun.GetComponentsInChildren<SpriteRenderer>();
        if (gunRenderers.Length > 0)
        {
            Bounds gunBounds = gunRenderers[0].bounds;
            for (int i = 1; i < gunRenderers.Length; i++)
            {
                gunBounds.Expand(gunRenderers[i].bounds.size); // simplistic merge (less precise but fine for centering visually)
            }

            // Auto scale relative to player height if enabled
            if (_autoScaleGunToPlayer)
            {
                SpriteRenderer body = _playerBodySprite;
                if (body == null)
                {
                    body = GetComponent<SpriteRenderer>();
                    if (body == null) body = GetComponentInChildren<SpriteRenderer>();
                }
                if (body != null)
                {
                    float playerH = body.bounds.size.y;
                    float gunH = gunBounds.size.y;
                    if (playerH > 0.01f && gunH > 0.01f)
                    {
                        float targetH = playerH * _autoScaleTargetPlayerHeightFraction;
                        float mul = targetH / gunH;
                        _spawnedUltimateGun.transform.localScale *= mul;
                        // recompute bounds after scale
                        gunBounds.center = gunRenderers[0].bounds.center; // quick refresh
                        gunBounds.size = gunRenderers[0].bounds.size;
                        for (int i = 1; i < gunRenderers.Length; i++)
                        {
                            gunBounds.Encapsulate(gunRenderers[i].bounds);
                        }
                    }
                }
            }

            // Auto pivot center compensation (compute delta from root pos to visual center)
            if (_autoPivotCenterGun)
            {
                Vector3 rootPos = _spawnedUltimateGun.transform.position;
                // Use encapsulated bounds center for more accurate visual center
                Bounds preciseBounds = gunRenderers[0].bounds;
                for (int i = 1; i < gunRenderers.Length; i++) preciseBounds.Encapsulate(gunRenderers[i].bounds);
                Vector3 worldCenter = preciseBounds.center;
                Vector3 worldDelta = worldCenter - rootPos;
                if (worldDelta.sqrMagnitude > 0.0001f)
                {
                    // Convert to local for orientation application
                    _runtimeGunExtraOffset = -_spawnedUltimateGun.transform.InverseTransformVector(worldDelta);
                }
            }
        }
    }

    private void DespawnUltimateGunPrefab()
    {
        if (_spawnedUltimateGun != null)
        {
            Destroy(_spawnedUltimateGun);
            _spawnedUltimateGun = null;
        }
    }

    private void UpdateUltimateGunOrientation()
    {
        if (_spawnedUltimateGun == null) return;
        UpdateUltimateGunOrientation(_spawnedUltimateGun.transform);
    }

    private void UpdateUltimateGunOrientation(Transform target)
    {
        if (target == null) return;
        // Aim direction based on current mouse each frame (similar logic to ComputeBeamAim but lighter)
        Vector2 origin = _muzzle ? (Vector2)_muzzle.position : (Vector2)transform.position;
        Vector2 dir = transform.right;
        var cam = Camera.main;
        if (cam != null && Mouse.current != null)
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector3 mw = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -cam.transform.position.z));
            Vector2 diff = (Vector2)mw - origin;
            if (diff.sqrMagnitude > 0.0004f) dir = diff.normalized;
        }
        float angZ = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector3 combinedLocalOffset = _ultimateGunLocalOffset + _runtimeGunExtraOffset;
        target.position = origin + (Vector2)(Quaternion.Euler(0,0,angZ) * combinedLocalOffset);
        target.rotation = Quaternion.Euler(0f, 0f, angZ);
    }
    #endregion

    private void UpdateUltimateGunScale(float elapsed)
    {
        if (_spawnedUltimateGun == null) return;
        if (_ultimateGunMaxScaleMultiplier <= 1f) return; // no scaling needed
        float t = Mathf.Clamp01(_channelMax <= 0f ? 1f : elapsed / _channelMax);
        AnimationCurve curve = _gunScaleCurve != null ? _gunScaleCurve : _chargeGrowthCurve;
        float curveT = curve != null ? Mathf.Clamp01(curve.Evaluate(t)) : t;
        float mul = Mathf.Lerp(1f, _ultimateGunMaxScaleMultiplier, curveT);
        Vector3 baseScale = _ultimateGunBaseScale == Vector3.zero ? Vector3.one : _ultimateGunBaseScale;
        _spawnedUltimateGun.transform.localScale = baseScale * mul;
    }

    // Sorting order helper removed
    // Attempts to approximate the forward (+X) tip of the gun prefab or visual for a cleaner beam origin.
    private Vector2 ApproximateGunTipWorldPosition(Transform gunRootOverride = null)
    {
        Transform root = gunRootOverride != null ? gunRootOverride : (_spawnedUltimateGun != null ? _spawnedUltimateGun.transform : null);
        if (root == null) return transform.position;
        var renderers = root.GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length == 0) return root.position;
        // Combine bounds precisely
        Bounds combined = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combined.Encapsulate(renderers[i].bounds);
        }
        // Determine which side corresponds to +X in local space by sampling two local directions
        // Simpler approach: project center->extents points along right vector of root
        // We'll pick world point with max dot vs root.right
        Vector3 right = root.right.normalized;
        Vector3[] corners = new Vector3[8];
        Vector3 c = combined.center;
        Vector3 e = combined.extents;
        int idx = 0;
        for (int xi = -1; xi <= 1; xi += 2)
        for (int yi = -1; yi <= 1; yi += 2)
        for (int zi = -1; zi <= 1; zi += 2)
        {
            corners[idx++] = c + new Vector3(e.x * xi, e.y * yi, e.z * zi);
        }
        float bestDot = float.NegativeInfinity;
        Vector3 best = root.position;
        for (int i = 0; i < corners.Length; i++)
        {
            float d = Vector3.Dot((corners[i] - root.position), right);
            if (d > bestDot)
            {
                bestDot = d;
                best = corners[i];
            }
        }
        return best;
    }
}