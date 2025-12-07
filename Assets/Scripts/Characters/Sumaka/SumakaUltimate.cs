using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sumakabilandalampasigan's Ultimate Ability
/// Slow down and become unable to attack for 3s, then unleash a devastating punch
/// that deals 42 damage to a single enemy and destroys all projectiles.
/// Uses global UltimateCharge for gating/reset to match other ultimates.
/// </summary>
public class SumakaUltimate : MonoBehaviour
{
    [Header("Ultimate Settings")]
    [SerializeField] private float _damage = 42f;
    [SerializeField] private float _chargeTime = 3f;
    [SerializeField] private float _attackRange = 8f;        // How far to search for a target in punch direction
    [SerializeField] private float _punchDistance = 3f;       // Fist extension distance during the punch
    [SerializeField] private LayerMask _enemyLayers = -1;     // Enemies to damage

    [Header("Projectile Cleanup")]
    [SerializeField] private float _projectileDestroyRadius = 15f;
    [SerializeField] private LayerMask _projectileLayers = -1;

    [Header("Charging/Movement")]
    [SerializeField] private float _movementSlowdown = 0.2f;  // 20% of normal speed during charge
    [SerializeField] private Color _chargeColor = Color.red;  // Pulsing color during charge
    [SerializeField] private float _chargeFlashSpeed = 2f;    // Pulsing speed

    [Header("Fists/Visuals")]
    [SerializeField] private Transform _leftFist;
    [SerializeField] private Transform _rightFist;
    [SerializeField] private SpriteRenderer _leftFistRenderer;
    [SerializeField] private SpriteRenderer _rightFistRenderer;
    [SerializeField] private ParticleSystem _chargeParticles;
    [SerializeField] private ParticleSystem _impactParticles;
    [Tooltip("If true, use the right fist for the ultimate. Otherwise, use the left fist.")]
    [SerializeField] private bool _useRightFistForUltimate = true;
    [Tooltip("Max scale multiplier the fist grows to at the end of charge.")]
    [SerializeField] private float _maxChargeScale = 3.5f;

    [Header("Audio")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _activationClip;
    [SerializeField] private AudioClip _impactClip;
    [Header("Cinematic Audio")]
    [SerializeField] private AudioClip _zoomStageClip;   // Played at each charge stage
    [SerializeField] private AudioClip _releaseClip;     // Played right at release before punch

    [Header("Cinematic")]
    [Tooltip("Number of charging stages for dramatic buildup.")]
    [SerializeField] private int _chargeStages = 3;
    [Tooltip("Per-stage zoom factor (orthographic size or FOV multiplier). < 1 means zoom in.")]
    [SerializeField] private float _stageZoomFactor = 0.85f;
    [Tooltip("Max camera tilt (degrees) at final stage.")]
    [SerializeField] private float _maxTiltDegrees = 12f;
    [Tooltip("Easing for each charge stage animation.")]
    [SerializeField] private AnimationCurve _stageEase = null;

    [Header("Release Flash")]
    [SerializeField] private bool _enableFlash = true;
    [SerializeField] private Color _flashColor = Color.white;
    [SerializeField] private float _flashHoldSeconds = 2f;
    [SerializeField] private float _flashFadeSeconds = 0.8f;

    // Components
    private MovementBase _movementBase;
    private SumakaBasicAttack _basicAttack;
    private SumakaChargeAttack _chargeAttack;
    private SumakaLeapAttack _leapAttack;
    private UltimateCharge _ultimateCharge;
    private Camera _camera;

    // State
    private bool _isUltimateActive = false;
    private float _originalSpeed;
    private Color _leftOriginalColor;
    private Color _rightOriginalColor;
    private Vector3 _leftOriginalScale;
    private Vector3 _rightOriginalScale;
    private Transform _punchFist;
    private SpriteRenderer _punchFistRenderer;
    private Vector3 _punchFistOriginalScale;
    private Vector3 _punchFistOriginalLocalPos;
    private Quaternion _punchFistOriginalLocalRot;
    private float _chargeElapsed;
    // Camera state
    private bool _cameraIsOrtho;
    private float _originalOrthoSize;
    private float _originalFov;
    private float _originalCamZRot;
    // FX overlay
    private Canvas _fxCanvas;
    private Image _flashImage;
    // Charging stage base color
    private Color _currentStageBaseColor;

    private void Awake()
    {
        _movementBase = GetComponent<MovementBase>();
        _basicAttack = GetComponent<SumakaBasicAttack>();
        _chargeAttack = GetComponent<SumakaChargeAttack>();
        _leapAttack = GetComponent<SumakaLeapAttack>();
        _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
        _camera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();

        // Ensure we have an AudioSource to play clips
        if (_audioSource == null)
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f; // 2D by default
            }
        }

        if (_movementBase != null)
        {
            _originalSpeed = _movementBase.GetSpeed();
        }

        if (_camera != null)
        {
            _cameraIsOrtho = _camera.orthographic;
            if (_cameraIsOrtho) _originalOrthoSize = _camera.orthographicSize; else _originalFov = _camera.fieldOfView;
            _originalCamZRot = _camera.transform.eulerAngles.z;
        }

        if (_leftFistRenderer != null)
        {
            _leftOriginalColor = _leftFistRenderer.color;
        }
        if (_rightFistRenderer != null)
        {
            _rightOriginalColor = _rightFistRenderer.color;
        }
        if (_leftFist != null)
        {
            _leftOriginalScale = _leftFist.localScale;
        }
        if (_rightFist != null)
        {
            _rightOriginalScale = _rightFist.localScale;
        }

        // Choose which fist to use for the ultimate
        _punchFist = _useRightFistForUltimate ? _rightFist : _leftFist;
        _punchFistRenderer = _useRightFistForUltimate ? _rightFistRenderer : _leftFistRenderer;
        if (_punchFist != null)
        {
            _punchFistOriginalScale = _punchFist.localScale;
            _punchFistOriginalLocalPos = _punchFist.localPosition;
            _punchFistOriginalLocalRot = _punchFist.localRotation;
        }

        // Hide the other hand during charging
        HideNonPunchFistForCharge(true);

        if (_stageEase == null)
        {
            _stageEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        }

    }

    private void Update()
    {
        if (_isUltimateActive)
        {
            UpdateChargingEffects();
        }
    }

    // Input hook aligned with other ultimates
    private void OnUltimate()
    {
        if (_isUltimateActive) return;
        if (_ultimateCharge == null || !_ultimateCharge.IsUltimateReady()) return;

        StartCoroutine(ActivateUltimate());
    }

    private IEnumerator ActivateUltimate()
    {
        _isUltimateActive = true;

        // Play activation sound
        if (_audioSource != null && _activationClip != null)
        {
            _audioSource.PlayOneShot(_activationClip);
        }

        // Disable other attacks
        SetOtherAttacksEnabled(false);

        // Slow movement
        if (_movementBase != null)
        {
            _movementBase.SetSpeed(_originalSpeed * _movementSlowdown);
        }

        // Start charging visuals
        if (_chargeParticles != null) _chargeParticles.Play();
        _chargeElapsed = 0f;
        // Ensure we have up-to-date originals
        if (_punchFist != null)
        {
            _punchFistOriginalScale = _punchFist.localScale;
            _punchFistOriginalLocalPos = _punchFist.localPosition;
            _punchFistOriginalLocalRot = _punchFist.localRotation;
        }

        // Stage-based dramatic buildup
        int stages = Mathf.Max(1, _chargeStages);
        float stageDuration = _chargeTime / Mathf.Max(1f, stages);
        float sizeStart = _cameraIsOrtho ? _originalOrthoSize : _originalFov;
        float tiltStart = _originalCamZRot;
        for (int s = 1; s <= stages; s++)
        {
            // Play a subtle zoom/tension sound at the start of each stage
            if (_audioSource != null && _zoomStageClip != null)
            {
                _audioSource.PlayOneShot(_zoomStageClip);
            }

            // Set the base red color for this stage (deepens each stage; last is pure red)
            _currentStageBaseColor = GetStageRedColor(s, stages);
            if (_punchFistRenderer != null)
            {
                _punchFistRenderer.color = _currentStageBaseColor;
            }
            // Targets for this stage
            float stageScaleMul = Mathf.Lerp(1f, _maxChargeScale, s / (float)stages);
            Vector3 fistFrom = _punchFist != null ? _punchFist.localScale : Vector3.one;
            Vector3 fistTo = _punchFist != null ? _punchFistOriginalScale * stageScaleMul : Vector3.one * stageScaleMul;

            float sizeTo = sizeStart * Mathf.Pow(_stageZoomFactor, 1f); // relative one step per stage
            float tiltDir = _useRightFistForUltimate ? 1f : -1f;
            float tiltTo = Mathf.Lerp(_originalCamZRot, _originalCamZRot + tiltDir * _maxTiltDegrees, s / (float)stages);

            float t = 0f;
            while (t < stageDuration)
            {
                float p = _stageEase.Evaluate(t / stageDuration);
                _chargeElapsed += Time.deltaTime;

                if (_punchFist != null)
                {
                    _punchFist.localScale = Vector3.LerpUnclamped(fistFrom, fistTo, p);
                    _punchFist.localRotation = Quaternion.Slerp(_punchFistOriginalLocalRot, Quaternion.Euler(0f, 0f, (tiltTo - _originalCamZRot) * 0.5f), p);
                }

                // Camera step
                ApplyCamera(sizeStart, Mathf.Lerp(sizeStart, sizeTo, p), Mathf.Lerp(tiltStart, tiltTo, p));

                t += Time.deltaTime;
                yield return null;
            }

            // Snap to stage end
            if (_punchFist != null)
            {
                _punchFist.localScale = fistTo;
                _punchFist.localRotation = Quaternion.Euler(0f, 0f, (tiltTo - _originalCamZRot) * 0.5f);
            }
            ApplyCamera(sizeStart, sizeTo, tiltTo);

            // Prepare next stage start values
            sizeStart = sizeTo;
            tiltStart = tiltTo;
        }

        // Pick target: the enemy closest to the cursor at the end of charge (within range)
        Transform selectedTarget = FindEnemyClosestToCursorInRange();

        // Execute devastating punch toward selected target (or cursor fallback)
        // Play release sound and trigger flash
        if (_audioSource != null && _releaseClip != null)
        {
            _audioSource.PlayOneShot(_releaseClip);
        }
    if (_enableFlash) StartCoroutine(ScreenFlashRoutine());
        yield return PunchAndApplyEffects(selectedTarget);

        // Restore state
        if (_movementBase != null) _movementBase.SetSpeed(_originalSpeed);
        SetOtherAttacksEnabled(true);
    ResetFistVisuals();
    // Show the other hand again after the ultimate ends
    HideNonPunchFistForCharge(false);
        if (_chargeParticles != null && _chargeParticles.isPlaying) _chargeParticles.Stop();

        // Reset the shared ultimate charge (consumes it)
        if (_ultimateCharge != null) _ultimateCharge.ResetCharge();

        // Restore camera
        RestoreCamera();

        _isUltimateActive = false;
    }

    private void SetOtherAttacksEnabled(bool enabled)
    {
        if (_basicAttack != null) _basicAttack.enabled = enabled;
        if (_chargeAttack != null) _chargeAttack.enabled = enabled;
        if (_leapAttack != null) _leapAttack.enabled = enabled;
    }

    private void UpdateChargingEffects()
    {
    // Pulse around the current stage's base red color while charging
    float t = 0.5f + 0.5f * Mathf.Sin(Time.time * _chargeFlashSpeed);
    var baseCol = _currentStageBaseColor == default ? _chargeColor : _currentStageBaseColor;
    Color pulse = Color.Lerp(baseCol, Color.white, 0.15f * t);
    if (_punchFistRenderer != null) _punchFistRenderer.color = pulse;
    }

    private void ScaleFists(float scaleMultiplier)
    {
        if (_leftFist != null) _leftFist.localScale = _leftOriginalScale * scaleMultiplier;
        if (_rightFist != null) _rightFist.localScale = _rightOriginalScale * scaleMultiplier;
    }

    private void ResetFistVisuals()
    {
        if (_punchFist != null) _punchFist.localScale = _punchFistOriginalScale;
        if (_punchFist != null) _punchFist.localRotation = _punchFistOriginalLocalRot;
        if (_punchFistRenderer != null)
        {
            // Restore to the correct original color of the punch fist
            if (_useRightFistForUltimate && _rightFistRenderer != null)
                _rightFistRenderer.color = _rightOriginalColor;
            if (!_useRightFistForUltimate && _leftFistRenderer != null)
                _leftFistRenderer.color = _leftOriginalColor;
        }
        // Also ensure both fists return to their original colors
        if (_leftFistRenderer != null) _leftFistRenderer.color = _leftOriginalColor;
        if (_rightFistRenderer != null) _rightFistRenderer.color = _rightOriginalColor;
    }

    // Camera helpers
    private void ApplyCamera(float sizeFrom, float sizeTo, float tilt)
    {
        if (_camera == null) return;
        float size = sizeTo;
        if (_cameraIsOrtho) _camera.orthographicSize = size; else _camera.fieldOfView = size;
        var e = _camera.transform.eulerAngles; e.z = tilt; _camera.transform.eulerAngles = e;
    }

    private void RestoreCamera()
    {
        if (_camera == null) return;
        if (_cameraIsOrtho) _camera.orthographicSize = _originalOrthoSize; else _camera.fieldOfView = _originalFov;
        var e = _camera.transform.eulerAngles; e.z = _originalCamZRot; _camera.transform.eulerAngles = e;
    }

    // Fullscreen white flash
    private void EnsureFXCanvas()
    {
        if (_fxCanvas != null && _flashImage != null) return;
        var canvasObj = new GameObject("UltimateFXCanvas");
        _fxCanvas = canvasObj.AddComponent<Canvas>();
        _fxCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();
        var imgObj = new GameObject("ScreenFlash");
        imgObj.transform.SetParent(canvasObj.transform, false);
        var rt = imgObj.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        _flashImage = imgObj.AddComponent<Image>();
        var c = _flashColor; c.a = 0f; _flashImage.color = c;
    }

    private IEnumerator ScreenFlashRoutine()
    {
        EnsureFXCanvas();
        if (_flashImage == null) yield break;
        var c = _flashColor; c.a = 1f; _flashImage.color = c;
        float t = 0f;
        while (t < _flashHoldSeconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        float f = 0f;
        while (f < _flashFadeSeconds)
        {
            float p = Mathf.Clamp01(f / _flashFadeSeconds);
            c.a = 1f - p; _flashImage.color = c;
            f += Time.unscaledDeltaTime;
            yield return null;
        }
        c.a = 0f; _flashImage.color = c;
    }

    private IEnumerator PunchAndApplyEffects(Transform target)
    {
        // Compute punch direction and end based on target if present
        Vector3 startWorld = _punchFist != null ? _punchFist.position : transform.position;
        Vector3 punchDir;
        Vector3 endWorld;
        if (target != null)
        {
            punchDir = (target.position - startWorld).normalized;
            float dist = Vector3.Distance(startWorld, target.position);
            float reach = Mathf.Min(_punchDistance, dist);
            endWorld = startWorld + punchDir * reach;
        }
        else
        {
            Vector3 cursor = GetCursorWorldPosition();
            punchDir = (cursor - startWorld).normalized;
            if (punchDir.sqrMagnitude < 0.0001f) punchDir = Vector3.right;
            endWorld = startWorld + punchDir * _punchDistance;
        }

        float duration = 0.3f;
        float t = 0f;
        while (t < duration)
        {
            float k = EaseOutBack(t / duration);
            if (_punchFist != null)
            {
                // Animate in world space to aim precisely at the target
                _punchFist.position = Vector3.Lerp(startWorld, endWorld, k);
            }
            t += Time.deltaTime;
            yield return null;
        }

        // Impact
        if (target != null)
        {
            var health = target.GetComponent<HealthController>();
            if (health != null)
            {
                health.TakeDamage(_damage);
            }
        }

        if (_impactParticles != null) _impactParticles.Play();
        if (_audioSource != null && _impactClip != null) _audioSource.PlayOneShot(_impactClip);

        // Destroy projectiles
        DestroyAllProjectiles();

        // Return fist quickly to its original local position
        float back = duration * 0.5f;
        t = 0f;
        // Capture current world at end to interpolate back to original local position
        Vector3 curWorld = _punchFist != null ? _punchFist.position : transform.position;
        Vector3 origWorld = _punchFist != null ? (_punchFist.parent != null ? _punchFist.parent.TransformPoint(_punchFistOriginalLocalPos) : _punchFistOriginalLocalPos) : transform.position;
        while (t < back)
        {
            float k = t / back;
            if (_punchFist != null)
            {
                _punchFist.position = Vector3.Lerp(curWorld, origWorld, k);
            }
            t += Time.deltaTime;
            yield return null;
        }

        if (_punchFist != null) _punchFist.localPosition = _punchFistOriginalLocalPos;
    }

    // (Highlight overlay removed)

    private Transform FindEnemyClosestToCursorInRange()
    {
        Vector3 cursor = GetCursorWorldPosition();
        var enemies = Physics2D.OverlapCircleAll(transform.position, _attackRange, _enemyLayers);
        Transform best = null;
        float bestSqr = float.MaxValue;
        foreach (var e in enemies)
        {
            float sq = (e.transform.position - cursor).sqrMagnitude;
            if (sq < bestSqr)
            {
                bestSqr = sq;
                best = e.transform;
            }
        }
        return best;
    }

    private void DestroyAllProjectiles()
    {
        var hits = Physics2D.OverlapCircleAll(transform.position, _projectileDestroyRadius, _projectileLayers);
        foreach (var h in hits)
        {
            if (h && h.transform != transform)
            {
                Destroy(h.gameObject);
            }
        }
    }

    private Transform FindClosestEnemyInDirection(Vector3 direction)
    {
        var enemies = Physics2D.OverlapCircleAll(transform.position, _attackRange, _enemyLayers);
        Transform closest = null;
        float closestDist = float.MaxValue;
        foreach (var e in enemies)
        {
            Vector3 to = (e.transform.position - transform.position);
            float dot = Vector3.Dot(direction, to.normalized);
            if (dot <= 0.3f) continue; // ~70 degree cone forward
            float d = to.sqrMagnitude;
            if (d < closestDist)
            {
                closestDist = d;
                closest = e.transform;
            }
        }
        return closest;
    }

    private Vector3 GetCursorWorldPosition()
    {
        if (_camera == null) return transform.position + Vector3.right;
        Vector3 mp = Input.mousePosition;
        Vector3 wp = _camera.ScreenToWorldPoint(new Vector3(mp.x, mp.y, _camera.nearClipPlane));
        wp.z = 0f;
        return wp;
    }

    private float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    private void HideNonPunchFistForCharge(bool hide)
    {
        SpriteRenderer other = _useRightFistForUltimate ? _leftFistRenderer : _rightFistRenderer;
        if (other == null) return;
        var c = other.color;
        c.a = hide ? 0f : 1f;
        other.color = c;
    }

    private Color GetStageRedColor(int stageIndex1Based, int totalStages)
    {
        // Progress from a lighter red to full red by the final stage
        float p = Mathf.Clamp01(stageIndex1Based / Mathf.Max(1f, (float)totalStages));
        Color start = new Color(1f, 0.6f, 0.6f); // light red
        Color end = Color.red;                   // full red
        return Color.Lerp(start, end, p);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, _attackRange);
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, _projectileDestroyRadius);
        if (_camera != null)
        {
            Vector3 dir = (GetCursorWorldPosition() - transform.position).normalized;
            Gizmos.color = Color.cyan; Gizmos.DrawLine(transform.position, transform.position + dir * _attackRange);
        }
    }

    // Public status for gating other abilities
    public bool IsUltimateActive => _isUltimateActive;
}