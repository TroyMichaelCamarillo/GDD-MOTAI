using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lite Alt Fire: ColdShot-style charged laser
/// - Toggle to start charging (ghost preview line, width grows with charge curve)
/// - Toggle again (or click primary) to fire a single beam flash that damages along its width
/// - Beam length clamps against walls; optional projectile sweep; optional stun
/// - Cooldown applies after fire; overcharge (auto-cancel) can use a shorter cooldown
/// Note: This script intentionally avoids ColdShot-specific dependencies; all fields are self-contained.
/// </summary>
[DisallowMultipleComponent]
public class LiteAltFire : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Input System action to trigger Alt Fire. Optional if PlayerInput is set to Send Messages.")]
    [SerializeField] private InputActionReference _altFireAction;
    [Tooltip("Action name to auto-bind if no InputActionReference is provided.")]
    [SerializeField] private string _altFireActionName = "AltFire";
    private InputAction _runtimeAltFire;

    [Header("Core")]
    [SerializeField, Min(0.01f)] private float _windUpDelay = 0.2f;
    [SerializeField, Min(0f)] private float _cooldown = 6f;
    [SerializeField, Min(0f)] private float _damage = 5f;
    [SerializeField, Min(0f)] private float _stunDuration = 3f;
    [Tooltip("Prefab to display on stunned enemies (optional)")]
    [SerializeField] private GameObject _stunVfxPrefab;
    [Tooltip("Vertical offset (Y) applied when spawning the stun VFX on enemies.")]
    [SerializeField] private float _stunVfxYOffset = 0f;
    [SerializeField, Min(0f)] private float _range = 20f;
    [SerializeField, Min(0.05f)] private float _beamWidth = 0.35f;

    [Header("Masks & Origin")]
    [SerializeField] private LayerMask _hitMask;      // enemies
    [SerializeField] private LayerMask _wallMask;     // walls/environment
    [SerializeField] private Transform _muzzle;       // optional
    [SerializeField] private Vector2 _localOriginOffset = Vector2.zero;

    [Header("Visuals")]
    [SerializeField] private LineRenderer _beamFlash; // optional; created at runtime if null
    [SerializeField] private Material _lineMaterial;
    [SerializeField] private Color _beamColorStart = new Color(1f, 0.95f, 0.7f, 0.95f);
    [SerializeField] private Color _beamColorEnd = new Color(1f, 0.4f, 0.1f, 0.6f);
    [SerializeField, Min(0.02f)] private float _beamFlashDuration = 0.12f;
    [Header("Wind-up Indicator")]
    [SerializeField] private bool _showIndicator = true;
    [SerializeField] private Color _indicatorColor = new Color(1f, 0.9f, 0.2f, 0.9f);
    [SerializeField, Min(0.01f)] private float _indicatorWidth = 0.05f;
    private LineRenderer _ghostLine;

    // state
    private bool _isFiring = false;
    private float _nextReadyTime = 0f;
    private bool _inputProcessedThisFrame = false;
    // cached last shot
    private Vector2 _beamOrigin;
    private Vector2 _beamDir;
    private float _beamLength;

    private void Awake()
    {
        // defaults for masks
        if (_hitMask.value == 0) { int m = LayerMask.GetMask("Enemies"); _hitMask = m == 0 ? ~0 : m; }
        if (_wallMask.value == 0) { int m = LayerMask.GetMask("CollisionWall", "Default"); _wallMask = m == 0 ? Physics2D.GetLayerCollisionMask(gameObject.layer) : m; }

        // Create beam line if not set
        if (_beamFlash == null)
        {
            GameObject lr = new GameObject("AltBeamFlash");
            lr.transform.SetParent(transform, false);
            _beamFlash = lr.AddComponent<LineRenderer>();
            _beamFlash.enabled = false;
            _beamFlash.useWorldSpace = true;
            _beamFlash.positionCount = 2;
            _beamFlash.material = _lineMaterial ? _lineMaterial : new Material(Shader.Find("Sprites/Default"));
            _beamFlash.startColor = _beamColorStart;
            _beamFlash.endColor = _beamColorEnd;
        }
        // no ghost line in simplified logic
        if (_ghostLine == null)
        {
            GameObject gl = new GameObject("AltBeamGhost");
            gl.transform.SetParent(transform, false);
            _ghostLine = gl.AddComponent<LineRenderer>();
            _ghostLine.enabled = false;
            _ghostLine.useWorldSpace = true;
            _ghostLine.positionCount = 2;
            _ghostLine.material = _lineMaterial ? _lineMaterial : new Material(Shader.Find("Sprites/Default"));
            _ghostLine.startColor = _indicatorColor;
            _ghostLine.endColor = _indicatorColor;
            _ghostLine.startWidth = _indicatorWidth;
            _ghostLine.endWidth = _indicatorWidth;
        }
    }

    private void OnEnable()
    {
        TryBindAltFireAction();
    }

    private void OnDisable()
    {
        UnbindAltFireAction();
    }

    private void Update()
    {
        _inputProcessedThisFrame = false;

        // no continuous update needed in simplified mode
    }

    // Input System callback: bind this to your Alt Fire action (Send Messages mode)
    private void OnAltFire(InputValue value)
    {
        if (!value.isPressed) return;
        TryStartFire();
    }

    // Input System callback when using an InputActionReference
    private void OnAltFireStarted(InputAction.CallbackContext ctx)
    {
        TryStartFire();
    }

    private void TryStartFire()
    {
        if (_isFiring) return;
        if (Time.time < _nextReadyTime) return;
        StartCoroutine(FireRoutine());
    }

    private IEnumerator FireRoutine()
    {
        _isFiring = true;

        // compute aim and length upfront
        ComputeBeamAim(out _beamOrigin, out _beamDir, out _beamLength);

        // ColdShot-style ghost beam: update preview every frame during wind-up
        if (_showIndicator && _ghostLine != null)
        {
            _ghostLine.enabled = true;
        }
        float endTime = Time.time + Mathf.Max(0f, _windUpDelay);
        while (Time.time < endTime)
        {
            ComputeBeamAim(out _beamOrigin, out _beamDir, out _beamLength);
            if (_showIndicator && _ghostLine != null)
            {
                _ghostLine.startWidth = _indicatorWidth;
                _ghostLine.endWidth = _indicatorWidth;
                _ghostLine.SetPosition(0, _beamOrigin);
                _ghostLine.SetPosition(1, _beamOrigin + _beamDir * _beamLength);
            }
            yield return null;
        }
        if (_ghostLine != null) _ghostLine.enabled = false;

        // re-evaluate aim at time of fire for accuracy
        ComputeBeamAim(out _beamOrigin, out _beamDir, out _beamLength);

        // apply damage + stun in a box along the beam
        ApplyBeamEffects(_beamOrigin, _beamDir, _beamLength);

        // flash the beam briefly
        ShowBeamFlash(_beamOrigin, _beamDir, _beamLength);

        // cooldown
        _nextReadyTime = Time.time + _cooldown;
        _isFiring = false;
    }

    private void TryBindAltFireAction()
    {
        // Prefer explicit reference
        if (_altFireAction != null && _altFireAction.action != null)
        {
            _runtimeAltFire = _altFireAction.action;
        }
        else
        {
            // Auto-bind from PlayerInput
            var pi = GetComponent<PlayerInput>() ?? GetComponentInParent<PlayerInput>();
            if (pi != null && pi.actions != null)
            {
                _runtimeAltFire = FindActionByCommonNames(pi.actions, _altFireActionName);
            }
        }

        if (_runtimeAltFire != null)
        {
            try
            {
                _runtimeAltFire.started += OnAltFireStarted; // respond immediately on press
                _runtimeAltFire.Enable();
            }
            catch { /* ignore if enabling fails */ }
        }
    }

    private void UnbindAltFireAction()
    {
        if (_runtimeAltFire != null)
        {
            try { _runtimeAltFire.started -= OnAltFireStarted; } catch {}
            try { _runtimeAltFire.Disable(); } catch {}
            _runtimeAltFire = null;
        }
    }

    private static readonly string[] AltNameVariants = new[] { "AltFire", "Alt Fire", "Alt-Fire", "Alt_Fire", "altfire", "AltFireAction" };
    private InputAction FindActionByCommonNames(InputActionAsset asset, string primaryName)
    {
        // Search case-insensitive across maps
        var candidates = new List<string> { primaryName };
        foreach (var v in AltNameVariants) if (!candidates.Contains(v)) candidates.Add(v);
        foreach (var map in asset.actionMaps)
        {
            foreach (var act in map.actions)
            {
                foreach (var name in candidates)
                {
                    if (!string.IsNullOrEmpty(name) && string.Equals(act.name, name, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return act;
                    }
                }
            }
        }
        return null;
    }

    private void ComputeBeamAim(out Vector2 origin, out Vector2 dir, out float effectiveLength)
    {
        if (_muzzle != null) origin = _muzzle.position; else origin = transform.position;
        if (_localOriginOffset != Vector2.zero)
            origin += (Vector2)transform.TransformVector(_localOriginOffset);

        dir = transform.right;
        var cam = Camera.main;
        if (cam != null && Mouse.current != null)
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector3 mw = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -cam.transform.position.z));
            Vector2 diff = (Vector2)mw - origin;
            if (diff.sqrMagnitude > 0.0004f) dir = diff.normalized;
        }

        float maxLen = _range;
        if (_wallMask.value != 0)
        {
            RaycastHit2D hit = Physics2D.Raycast(origin, dir, _range, _wallMask);
            if (hit.collider != null) maxLen = hit.distance;
        }
        effectiveLength = Mathf.Max(0f, maxLen);
    }
    private void ApplyBeamEffects(Vector2 origin, Vector2 dir, float length)
    {
        // Oriented box along the beam
        float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 center = origin + dir * (length * 0.5f);
        Vector2 size = new Vector2(length, Mathf.Max(0.1f, _beamWidth));
        var cols = Physics2D.OverlapBoxAll(center, size, ang, _hitMask);
        if (cols == null || cols.Length == 0) return;
        var unique = new HashSet<HealthController>();
        foreach (var c in cols)
        {
            if (c == null) continue;
            var hc = c.GetComponent<HealthController>() ?? c.GetComponentInParent<HealthController>();
            if (hc != null) unique.Add(hc);
        }
        foreach (var hc in unique)
        {
            hc.TakeDamage(_damage);
            if (_stunDuration > 0f)
            {
                // Apply stun without VFX, then we spawn VFX here with our offset
                StunStatus.Apply(hc.gameObject, _stunDuration);
                if (_stunVfxPrefab != null)
                {
                    var vfx = Instantiate(_stunVfxPrefab, hc.transform);
                    if (vfx != null)
                    {
                        var lp = vfx.transform.localPosition;
                        vfx.transform.localPosition = new Vector3(lp.x, _stunVfxYOffset, lp.z);
                        Destroy(vfx, _stunDuration + 0.05f);
                    }
                }
            }
        }
    }

    private void ShowBeamFlash(Vector2 origin, Vector2 dir, float length)
    {
        if (_beamFlash == null)
        {
            var lrObj = new GameObject("AltBeamFlash");
            lrObj.transform.SetParent(transform, false);
            _beamFlash = lrObj.AddComponent<LineRenderer>();
            _beamFlash.useWorldSpace = true; _beamFlash.positionCount = 2;
            _beamFlash.material = _lineMaterial ? _lineMaterial : new Material(Shader.Find("Sprites/Default"));
            _beamFlash.startColor = _beamColorStart; _beamFlash.endColor = _beamColorEnd;
        }
        _beamFlash.enabled = true;
        _beamFlash.startWidth = _beamWidth;
        _beamFlash.endWidth = _beamWidth;
        _beamFlash.SetPosition(0, origin);
        _beamFlash.SetPosition(1, origin + dir * length);
        StartCoroutine(HideBeamFlash());
    }

    private IEnumerator HideBeamFlash()
    {
        yield return new WaitForSeconds(_beamFlashDuration);
        if (_beamFlash != null) _beamFlash.enabled = false;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector2 origin = _muzzle ? (Vector2)_muzzle.position : (Vector2)transform.position;
        if (_localOriginOffset != Vector2.zero) origin += (Vector2)transform.TransformVector(_localOriginOffset);
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.3f);
        Gizmos.DrawLine(origin, origin + (Vector2)transform.right * _range);
    }
#endif
}
