using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public interface IInvisibility
{
    bool IsInvisible { get; }
}

public class ColdShotStealth : MonoBehaviour, IInvisibility
{
    [Header("Stealth Core")]
    [SerializeField, Min(0f)] private float _duration = 3f;
    [SerializeField, Min(0f)] private float _cooldown = 6f;
    [SerializeField, Min(1f)] private float _speedMultiplier = 1.25f;

    [Header("Visual")]
    [SerializeField, Range(0f,1f)] private float _invisibleOpacity = 0.35f;
    [SerializeField] private Sprite _invisibleSprite; // optional
    [SerializeField] private bool _restoreOriginalSprite = true;

    [Header("Enemy Ignore")]
    [Tooltip("Method for hiding from enemy targeting.")]
    [SerializeField] private StealthHideMode _hideMode = StealthHideMode.SwapWholeObjectLayer;
    [SerializeField] private string _stealthLayerName = "UtilsOfPlayer"; // used for layer/proxy modes
    [Tooltip("Optional existing child to act as proxy. If null, one will be created at runtime.")]
    [SerializeField] private Transform _proxyRoot;
    [Tooltip("Name assigned to auto-created proxy child.")]
    [SerializeField] private string _autoProxyName = "StealthProxy";

    [Tooltip("Disable colliders used for detection instead of (or in addition to) layer swap.")]
    [SerializeField] private bool _disableDetectionColliders = false;
    [SerializeField] private List<Collider2D> _detectionColliders = new();

    [Header("Input")] 
    [SerializeField] private string _inputMethod = "OnStealth"; // documentation only
    [Tooltip("If true, will also listen for direct keyboard E key (fallback) if an action isn't wired.")]
    [SerializeField] private bool _listenForEKey = true;

    [Header("Debug")]
    [SerializeField] private bool _allowEarlyCancel = false;
    [SerializeField] private bool _debug = false;

    [Header("Auto Cancel Triggers")] 
    [Tooltip("Cancel stealth automatically when the player performs an attack (primary fire / sniper).")]
    [SerializeField] private bool _cancelOnPrimaryFire = true;
    [Tooltip("Cancel stealth automatically when placing or throwing a mine.")]
    [SerializeField] private bool _cancelOnMine = true;
    [Tooltip("Cancel stealth automatically when starting the beam ultimate charge.")]
    [SerializeField] private bool _cancelOnBeamUltimateStart = true;
    [Tooltip("Cancel stealth automatically when firing / releasing the beam ultimate.")]
    [SerializeField] private bool _cancelOnBeamUltimateFire = true;

    public bool IsInvisible { get; private set; }
    public static int ActiveInvisibleCount { get; private set; }
    public static bool AnyInvisible => ActiveInvisibleCount > 0;

    private float _cooldownTimer;
    private SpriteRenderer _sr;
    private Sprite _originalSprite;
    private Color _originalColor = Color.white;
    private int _originalLayer;
    private int _stealthLayerIndex = -1;
    private bool _proxyCreated = false;
    private MovementBase _movement;
    private float _originalSpeed = 0f;
    private Coroutine _routine;

    private void Awake()
    {
        _sr = GetComponentInChildren<SpriteRenderer>();
        if (_sr != null)
        {
            _originalSprite = _sr.sprite;
            _originalColor = _sr.color;
        }
        _originalLayer = gameObject.layer;
        _stealthLayerIndex = LayerMask.NameToLayer(_stealthLayerName);

        if (_hideMode == StealthHideMode.ProxyChild && _stealthLayerIndex >= 0)
        {
            EnsureProxy();
        }
        _movement = GetComponent<MovementBase>();

        if (_disableDetectionColliders && _detectionColliders.Count == 0)
        {
            var found = GetComponentsInChildren<Collider2D>(true);
            foreach (var c in found)
            {
                if (c.enabled) _detectionColliders.Add(c);
            }
        }
    }

    private void Update()
    {
        if (_cooldownTimer > 0f)
        {
            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer < 0f) _cooldownTimer = 0f;
        }

#if ENABLE_INPUT_SYSTEM
        if (_listenForEKey && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            TryActivate();
        }
#else
        if (_listenForEKey && Input.GetKeyDown(KeyCode.E))
        {
            TryActivate();
        }
#endif
    }

    public void OnSkill(InputValue value)
    {
        if (!value.isPressed) return;
        TryActivate();
    }

    public void TryActivate()
    {
        if (IsInvisible || _cooldownTimer > 0f) return;
        _routine = StartCoroutine(StealthRoutine());
    }

    public void CancelStealthEarly()
    {
        if (!IsInvisible) return;
        if (_debug) Debug.Log("[ColdShotStealth] Early cancel invoked");
        EndStealth();
    }

    // External hooks for other abilities to request cancellation without needing a direct reference everywhere.
    public void NotifyPrimaryFire()
    {
        if (_cancelOnPrimaryFire) CancelStealthEarly();
    }
    public void NotifyMinePlaced()
    {
        if (_cancelOnMine) CancelStealthEarly();
    }
    public void NotifyBeamUltimateStart()
    {
        if (_cancelOnBeamUltimateStart) CancelStealthEarly();
    }
    public void NotifyBeamUltimateFire()
    {
        if (_cancelOnBeamUltimateFire) CancelStealthEarly();
    }

    private IEnumerator StealthRoutine()
    {
        BeginStealth();
        float t = 0f;
        while (t < _duration)
        {
            t += Time.deltaTime;
            yield return null;
            if (_allowEarlyCancel == false) continue;
            // external systems can call CancelStealthEarly(); no polling here.
        }
        EndStealth();
    }

    private void BeginStealth()
    {
        IsInvisible = true;
        ActiveInvisibleCount++;
        if (_movement != null)
        {
            _originalSpeed = _movement.GetSpeed();
            _movement.SetSpeed(_originalSpeed * _speedMultiplier);
        }
        if (_sr != null)
        {
            if (_invisibleSprite != null) _sr.sprite = _invisibleSprite;
            var c = _sr.color; c.a = _invisibleOpacity; _sr.color = c;
        }
        ApplyHideMode(true);
        if (_disableDetectionColliders)
        {
            foreach (var col in _detectionColliders) if (col) col.enabled = false;
        }
        if (_debug) Debug.Log("[ColdShotStealth] Enter stealth");
    }

    private void EndStealth()
    {
        if (!IsInvisible) return;
        IsInvisible = false;
        ActiveInvisibleCount = Mathf.Max(0, ActiveInvisibleCount - 1);
        if (_movement != null)
        {
            _movement.SetSpeed(_originalSpeed);
        }
        if (_sr != null)
        {
            if (_restoreOriginalSprite && _originalSprite != null) _sr.sprite = _originalSprite;
            var c = _sr.color; c.a = _originalColor.a; _sr.color = c;
        }
        ApplyHideMode(false);
        if (_disableDetectionColliders)
        {
            foreach (var col in _detectionColliders) if (col) col.enabled = true;
        }
        if (_routine != null)
        {
            StopCoroutine(_routine); _routine = null;
        }
        _cooldownTimer = _cooldown;
        if (_debug) Debug.Log("[ColdShotStealth] Exit stealth");
    }

    private void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    private void ApplyHideMode(bool entering)
    {
        switch (_hideMode)
        {
            case StealthHideMode.None:
                return;
            case StealthHideMode.SwapWholeObjectLayer:
                if (_stealthLayerIndex < 0) return;
                if (entering) SetLayerRecursively(transform, _stealthLayerIndex);
                else SetLayerRecursively(transform, _originalLayer);
                break;
            case StealthHideMode.ProxyChild:
                if (_stealthLayerIndex < 0) return;
                EnsureProxy();
                if (_proxyRoot == null) return;
                // Enable proxy (on stealth layer) while turning main renderers transparent, keep main physics layer unchanged.
                if (entering)
                {
                    _proxyRoot.gameObject.SetActive(true);
                }
                else
                {
                    _proxyRoot.gameObject.SetActive(false);
                }
                break;
        }
    }

    private void EnsureProxy()
    {
        if (_proxyRoot != null) return;
        // Create a lightweight proxy empty with only layer assignment for enemy detection (no colliders so physics unaffected)
        GameObject proxy = new GameObject(_autoProxyName);
        proxy.layer = _stealthLayerIndex;
        proxy.transform.SetParent(transform, false);
        // Optionally add a small trigger collider if enemy AI relies on overlap detection instead of raycasts (commented):
        // var circ = proxy.AddComponent<CircleCollider2D>(); circ.isTrigger = true; circ.radius = 0.1f;
        _proxyRoot = proxy.transform;
        _proxyCreated = true;
        proxy.SetActive(false);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_duration < 0f) _duration = 0f;
        if (_cooldown < 0f) _cooldown = 0f;
        if (_speedMultiplier < 1f) _speedMultiplier = 1f; // keep >= 1
        _stealthLayerIndex = LayerMask.NameToLayer(_stealthLayerName);
    }
﻿#endif
}

public enum StealthHideMode
{
    None,
    SwapWholeObjectLayer,
    ProxyChild
}
