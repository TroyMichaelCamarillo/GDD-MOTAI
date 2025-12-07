using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tracks the player's ammo and mirrors the behaviour of the Healthbar script.
/// Supports both PlayerShoot (magazine based) and PlayerAoe (drain based) weapons.
/// </summary>
public class AmmoBar : MonoBehaviour
{
    [SerializeField]
    private Image _ammoBarForeground;
    [SerializeField, Range(0f, 1f)]
    private float _minFill = 0.066f; // Matches the health bar's padding
    [SerializeField, Range(0f, 1f)]
    private float _maxFill = 0.934f;

    private Func<float> _ammoPercentProvider;
    private bool _playerFound;

    private void Update()
    {
        if (!_playerFound)
        {
            TryBindToPlayerAmmo();
        }

        if (_ammoBarForeground != null && _ammoPercentProvider != null)
        {
            float normalized = Mathf.Clamp01(_ammoPercentProvider.Invoke());
            _ammoBarForeground.fillAmount = Mathf.Lerp(_minFill, _maxFill, normalized);
        }
    }

    private void TryBindToPlayerAmmo()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            return;
        }

        if (player.TryGetComponent<PlayerShoot>(out var playerShoot))
        {
            _ammoPercentProvider = () =>
            {
                int max = Mathf.Max(1, playerShoot.GetMaxMagazineSize());
                int current = Mathf.Clamp(playerShoot.GetCurrentMagazineSize(), 0, max);
                return (float)current / max;
            };
            _playerFound = true;
            return;
        }

        if (player.TryGetComponent<PlayerAoe>(out var playerAoe))
        {
            _ammoPercentProvider = () =>
            {
                int max = Mathf.Max(1, playerAoe.MaxAmmo);
                int current = Mathf.Clamp(playerAoe.CurrentAmmo, 0, max);
                return (float)current / max;
            };
            _playerFound = true;
        }
    }
}
