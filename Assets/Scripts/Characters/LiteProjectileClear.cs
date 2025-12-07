using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Skill: Destroy all projectiles around this unit (spawns a stationary purge zone). 10s cooldown.
/// The zone does not follow the player; it stays where activated.
/// </summary>
[DisallowMultipleComponent]
public class LiteProjectileClear : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference _clearAction;
    [SerializeField] private string _clearActionName = "ProjectileClear";
    private InputAction _runtimeAction;

    [Header("Skill Settings")]
    [SerializeField, Min(0f)] private float _cooldown = 10f;
    [Tooltip("Prefab for the purge zone; should include a 2D trigger collider.")]
    [SerializeField] private GameObject _purgeZonePrefab;
    [Tooltip("Lifetime of the purge zone in seconds.")]
    [SerializeField, Min(0.05f)] private float _zoneLifetime = 1.0f;
    [Tooltip("Optional offset from the activator position.")]
    [SerializeField] private Vector2 _spawnOffset = Vector2.zero;

    private float _nextReadyTime = 0f;

    private void OnEnable()
    {
        TryBindAction();
    }

    private void OnDisable()
    {
        UnbindAction();
    }

    // PlayerInput Send Messages support
    private void OnProjectileClear(InputValue value)
    {
        if (!value.isPressed) return;
        TryActivate();
    }

    private void TryBindAction()
    {
        if (_clearAction != null && _clearAction.action != null)
        {
            _runtimeAction = _clearAction.action;
        }
        else
        {
            var pi = GetComponent<PlayerInput>() ?? GetComponentInParent<PlayerInput>();
            if (pi != null && pi.actions != null)
            {
                _runtimeAction = FindAction(pi.actions, _clearActionName);
            }
        }
        if (_runtimeAction != null)
        {
            try { _runtimeAction.started += OnClearStarted; _runtimeAction.Enable(); } catch { }
        }
    }

    private void UnbindAction()
    {
        if (_runtimeAction != null)
        {
            try { _runtimeAction.started -= OnClearStarted; _runtimeAction.Disable(); } catch { }
            _runtimeAction = null;
        }
    }

    private void OnClearStarted(InputAction.CallbackContext ctx)
    {
        TryActivate();
    }

    private void TryActivate()
    {
        if (Time.time < _nextReadyTime) return;
        if (_purgeZonePrefab == null) return;
        Vector2 pos = (Vector2)transform.position + (Vector2)transform.TransformVector(_spawnOffset);
        var zoneObj = Instantiate(_purgeZonePrefab, pos, Quaternion.identity);
        var zone = zoneObj.GetComponent<ProjectilePurgeZone>();
        if (zone != null)
        {
            zone.SetOriginOverride(transform);
            zone.Activate(_zoneLifetime);
        }
        else
        {
            // If no script found, destroy after lifetime
            Destroy(zoneObj, _zoneLifetime);
        }
        _nextReadyTime = Time.time + _cooldown;
    }

    private static InputAction FindAction(InputActionAsset asset, string preferredName)
    {
        if (asset == null) return null;
        string[] variants = new[] { preferredName, "Projectile Clear", "ProjectileClear", "ClearProjectiles", "Clear Projectiles" };
        foreach (var map in asset.actionMaps)
        {
            foreach (var act in map.actions)
            {
                for (int i = 0; i < variants.Length; i++)
                {
                    var name = variants[i];
                    if (!string.IsNullOrEmpty(name) && string.Equals(act.name, name, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return act;
                    }
                }
            }
        }
        return null;
    }
}
