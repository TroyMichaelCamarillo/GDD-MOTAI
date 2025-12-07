using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lite's Tesla Ultimate: spawns a circle zone that zaps any projectile that touches it
/// with 6 lightning visuals, destroying projectiles and damaging enemies for a fixed amount.
/// Uses UltimateCharge gating like other ultimates, lasts for a fixed duration.
/// </summary>
[DisallowMultipleComponent]
public class LiteUltimateTesla : MonoBehaviour
{
    [Header("Gating")] 
    [SerializeField] private UltimateCharge _ultimateCharge;
    [SerializeField] private bool _useCooldown = true;
    [SerializeField, Min(0f)] private float _cooldown = 8f;
    [Tooltip("If true, temporarily disables basic fire components while the ultimate is active so ammo isn't consumed.")]
    [SerializeField] private bool _suspendBasicWhileActive = true;

    [Header("Zone")] 
    [Tooltip("Circle zone prefab with a trigger Collider2D and TeslaZapZone component.")]
    [SerializeField] private GameObject _zonePrefab;
    [SerializeField, Min(0f)] private float _duration = 8f;
    [Tooltip("If true, zone spawns at player position; otherwise at cursor world position.")]
    [SerializeField] private bool _spawnAtPlayer = true;
    [Tooltip("If true, parent the zone to the player so it follows movement during its lifetime.")]
    [SerializeField] private bool _followPlayer = true;
    [SerializeField, Min(0f)] private float _cursorSpawnOffsetZ = 0f;

    private float _cooldownEnd;
    private bool _running;
    private Camera _cam;

    private void Awake()
    {
        _cam = Camera.main;
        if (_ultimateCharge == null)
        {
            // Prefer the global UltimateController object so we match the UI indicator's source
            var ucGo = GameObject.Find("UltimateController");
            if (ucGo != null)
            {
                _ultimateCharge = ucGo.GetComponent<UltimateCharge>();
            }
            // Fallbacks
            if (_ultimateCharge == null)
                _ultimateCharge = FindFirstObjectByType<UltimateCharge>();
            if (_ultimateCharge == null)
                _ultimateCharge = GetComponent<UltimateCharge>();
        }
    }

    public void OnUltimate(InputValue value)
    {
        if (!value.isPressed) return;
        TryActivate();
    }

    private void TryActivate()
    {
        if (_running) return;
        if (_ultimateCharge != null && !_ultimateCharge.IsUltimateReady()) return;
        if (_useCooldown && Time.time < _cooldownEnd) return;
        if (_zonePrefab == null)
        {
            Debug.LogWarning("LiteUltimateTesla: Zone prefab not assigned.");
            return;
        }
        StartCoroutine(RunUltimate());
    }

    private IEnumerator RunUltimate()
    {
        _running = true;
        if (_useCooldown) _cooldownEnd = Time.time + _cooldown;

        // Optionally suspend basic attacks to keep ammo separate during the ultimate
    PlayerShootBasic basic = null;
    TeslaBasicAttack teslaBasic = null;
        PlayerAoe aoe = null;
        if (_suspendBasicWhileActive)
        {
            basic = GetComponent<PlayerShootBasic>();
            if (basic == null) basic = GetComponentInChildren<PlayerShootBasic>();
            teslaBasic = GetComponent<TeslaBasicAttack>();
            if (teslaBasic == null) teslaBasic = GetComponentInChildren<TeslaBasicAttack>();
            aoe = GetComponent<PlayerAoe>();
            if (aoe == null) aoe = GetComponentInChildren<PlayerAoe>();

            if (basic != null) basic.SetCanShoot(false);
            if (teslaBasic != null) teslaBasic.SetCanFire(false);
            if (aoe != null) aoe.SetCanShoot(false);
        }

        Vector3 pos;
        // If following the player, always spawn at the player's current position to avoid large offsets.
        if (_followPlayer || _spawnAtPlayer || _cam == null)
        {
            pos = transform.position;
        }
        else
        {
            Vector2 mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            var wp = _cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, _cam.nearClipPlane + _cursorSpawnOffsetZ));
            wp.z = 0f;
            pos = wp;
        }

        var go = Instantiate(_zonePrefab, pos, Quaternion.identity);
        var zone = go.GetComponent<TeslaZapZone>();
        if (zone == null) zone = go.AddComponent<TeslaZapZone>();

        zone.Activate(_duration);
        // Make lightning originate from the player
        zone.SetOriginOverride(transform);

        if (_followPlayer)
        {
            // Parent to player so zone follows movement while preserving world position and scale.
            go.transform.SetParent(transform, true);
        }

        // wait for ultimate duration (visuals may linger due to fade/expand handled internally)
        yield return new WaitForSeconds(_duration);

        // Reset charge AFTER using ultimate, per UltimateCharge.ResetCharge contract
        _ultimateCharge?.ResetCharge();

        // Re-enable suspended basics
        if (_suspendBasicWhileActive)
        {
            if (basic != null) basic.SetCanShoot(true);
            if (teslaBasic != null) teslaBasic.SetCanFire(true);
            if (aoe != null) aoe.SetCanShoot(true);
        }
        _running = false;
    }
}
