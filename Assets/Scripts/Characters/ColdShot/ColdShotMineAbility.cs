using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class ColdShotMineAbility : MonoBehaviour
{
    [Header("Mine Ability (Charge Based)")]
    [SerializeField] private ColdShotMineInstance _minePrefab;
    [Tooltip("Maximum stored mines (charges). Fixed at 3 for design but exposed if future balancing is needed.")]
    [SerializeField, Min(1)] private int _maxStoredMines = 3;
    [Tooltip("Seconds to restore ONE mine charge. When all 3 are spent timings will be at 5s, 10s, 15s for each restored charge.")]
    [SerializeField, Min(0.1f)] private float _singleRechargeTime = 5f;
    [Header("Mine Behavior Overrides")]
    [Tooltip("Optional per-ability override: delay after enemy touches trigger before explosion (seconds). -1 = use prefab value.")]
    [SerializeField, Min(-1f)] private float _contactFuseDelayOverride = -1f;
    [Tooltip("Optional per-ability override for explosion radius. <=0 = use prefab value.")]
    [SerializeField, Min(-1f)] private float _explosionRadiusOverride = -1f;
    [SerializeField] private Transform _spawnPoint; // optional point to throw from
    [SerializeField, Min(0.5f)] private float _throwSpeed = 12f; // units per second
    [SerializeField, Min(0.5f)] private float _maxThrowDistance = 8f; // clamp distance from spawn
    [Header("Mine Visual (Holstered)")]
    [SerializeField] private GameObject _mineHolsterVisual; // assign child "Cold Shot Mine" to hide until use
    [SerializeField, Min(0f)] private float _holsterShowTime = 0.15f; // brief flash when placing (set 0 to never show)
    [Header("Debug")]
    [SerializeField] private bool _debug = false;

    // Runtime state
    private int _currentStored;
    private float _rechargeTimer; // counts up to _singleRechargeTime repeatedly while below max
    private bool _rechargeActive = false;

    // We still track active spawned mines to optionally limit or manage them (if design later requires). Not strictly needed for charge logic.
    private readonly Queue<ColdShotMineInstance> _spawnedMines = new();

    private void Awake()
    {
        if (_spawnPoint == null)
        {
            _spawnPoint = transform; // fallback
        }
        // Hide holstered mine at start
        if (_mineHolsterVisual != null)
        {
            _mineHolsterVisual.SetActive(false);
        }
        // Initialize stored mines to full at level start.
        _currentStored = Mathf.Clamp(_maxStoredMines, 1, 99);
        RaiseChargesChanged();
    }

    #region Charges API
    public int CurrentStored => _currentStored;
    public int MaxStored => _maxStoredMines;
    public float NextRechargeProgress => (_currentStored >= _maxStoredMines || _singleRechargeTime <= 0f) ? 1f : Mathf.Clamp01(_rechargeTimer / _singleRechargeTime);

    public event System.Action<int,int,float> ChargesChanged; // current, max, progress toward next
    private void RaiseChargesChanged()
    {
        ChargesChanged?.Invoke(_currentStored, _maxStoredMines, NextRechargeProgress);
    }
    public void ForceNotifyCharges() => RaiseChargesChanged();
    #endregion

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_minePrefab != null)
        {
            // Ensure reference points to a prefab asset (not a scene object / child)
            var prefabType = UnityEditor.PrefabUtility.GetPrefabAssetType(_minePrefab.gameObject);
            if (prefabType == UnityEditor.PrefabAssetType.NotAPrefab)
            {
                Debug.LogWarning("[ColdShotMineAbility] _minePrefab reference is not a prefab asset. Drag the prefab from Project window, not a scene instance.", this);
            }
        }
    }
#endif

    public void OnMine(InputValue value)
    {
        if (!value.isPressed) return;
        TryPlaceMine();
    }

    // Alternate fire mapping (e.g., right mouse). Bind your Input Action to call this.
    public void OnAltFire(InputValue value)
    {
        if (!value.isPressed) return;
        TryPlaceMine();
    }

    private void TryPlaceMine()
    {
        if (_currentStored <= 0)
        {
            if (_debug) Debug.Log("[MineAbility] No stored mines available.");
            return;
        }
        if (_minePrefab == null)
        {
            Debug.LogWarning("[MineAbility] _minePrefab not assigned.");
            return;
        }

        // Spend a charge immediately
        _currentStored--;
        if (_debug) Debug.Log($"[MineAbility] Mine used. Remaining stored = {_currentStored}");
    RaiseChargesChanged();

        // Start (or continue) recharge loop if not already at max
        if (_currentStored < _maxStoredMines && !_rechargeActive)
        {
            StartCoroutine(RechargeRoutine());
        }

        // Stealth cancel hook
        var stealth = GetComponent<ColdShotStealth>() ?? GetComponentInParent<ColdShotStealth>();
        if (stealth != null)
        {
            stealth.NotifyMinePlaced();
        }

        // Validate prefab safety
        var prefabGo = _minePrefab.gameObject;
        if (prefabGo.GetComponent<MovementBase>() != null || prefabGo.GetComponent<PlayerInput>() != null)
        {
            Debug.LogError("[ColdShotMineAbility] Assigned _minePrefab appears to be the player (has MovementBase/PlayerInput). Create a separate Mine prefab with only ColdShotMineInstance.");
            return;
        }

        // Determine target position from mouse
        Vector3 startPos = _spawnPoint.position;
        Vector3 targetWorld = startPos;
        var cam = Camera.main;
        if (cam != null)
        {
            Vector2 mouseScreen = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -cam.transform.position.z));
            mouseWorld.z = startPos.z;
            Vector3 delta = mouseWorld - startPos;
            float dist = delta.magnitude;
            if (dist > _maxThrowDistance)
            {
                delta = delta.normalized * _maxThrowDistance;
            }
            if (delta.magnitude < 0.1f) delta = delta.normalized * 0.1f; // avoid tiny throws
            targetWorld = startPos + delta;
        }

        if (_debug) Debug.Log($"[MineAbility] Spawning mine at {startPos}, target {targetWorld}, speed {_throwSpeed}");
        var inst = Instantiate(_minePrefab, startPos, Quaternion.identity);
        inst.transform.SetParent(null, true);
        // Apply overrides if provided
        if (_contactFuseDelayOverride >= 0f)
        {
            inst.SetContactFuseDelay(_contactFuseDelayOverride);
        }
        if (_explosionRadiusOverride > 0f)
        {
            inst.SetExplosionRadius(_explosionRadiusOverride);
        }
        if (_debug)
        {
            var sr = inst.GetComponent<SpriteRenderer>();
            if (sr)
            {
                Debug.Log($"[MineAbility] Spawned mine SR sprite={(sr.sprite ? sr.sprite.name : "NULL")} color={sr.color} order={sr.sortingOrder} layer={LayerMask.LayerToName(inst.gameObject.layer)} scale={inst.transform.localScale}");
            }
            else
            {
                Debug.Log("[MineAbility] Spawned mine has NO SpriteRenderer");
            }
        }
        inst.LaunchTo(targetWorld, _throwSpeed);
        _spawnedMines.Enqueue(inst);
        if (_debug) Debug.Log($"[MineAbility] Spawned mines tracked={_spawnedMines.Count}");

        if (_mineHolsterVisual != null && _holsterShowTime > 0f)
        {
            StartCoroutine(FlashHolster());
        }
    }

    private System.Collections.IEnumerator FlashHolster()
    {
        _mineHolsterVisual.SetActive(true);
        yield return new WaitForSeconds(_holsterShowTime);
        if (_mineHolsterVisual != null)
            _mineHolsterVisual.SetActive(false);
    }

    private System.Collections.IEnumerator RechargeRoutine()
    {
        _rechargeActive = true;
        _rechargeTimer = 0f;
        while (_currentStored < _maxStoredMines)
        {
            // Accumulate time until one charge restored
            while (_rechargeTimer < _singleRechargeTime)
            {
                _rechargeTimer += Time.deltaTime;
                RaiseChargesChanged(); // update progress bar/UI each frame while recharging
                yield return null;
            }
            _rechargeTimer -= _singleRechargeTime; // carry over any excess
            _currentStored++;
            if (_debug) Debug.Log($"[MineAbility] Recharged one mine. Stored={_currentStored}/{_maxStoredMines}");
            RaiseChargesChanged();
        }
        _rechargeActive = false;
        _rechargeTimer = 0f;
        if (_debug) Debug.Log("[MineAbility] All mines fully recharged.");
        RaiseChargesChanged();
    }
}
