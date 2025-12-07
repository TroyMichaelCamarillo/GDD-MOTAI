using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class LancevilleUltimate : MonoBehaviour
{
    [Header("Projectile")]
    [SerializeField] private GameObject _ProjectilePrefab;
    [SerializeField] private GameObject _launcherPrefab;

    [SerializeField] private Transform _UltimatePoint1;
    [SerializeField] private Transform _UltimatePoint2;
    [SerializeField] private int _damage;
    [SerializeField] private float _UltDuration = 8f;

    [Header("Weapon Stats During Ultimate")]
    [SerializeField] private int _maxMagazineSize = 10;
    [SerializeField] private float _fireRate = 5f;
    [SerializeField] private float _bulletSpeed = 10f;

    [Header("Weapon Sprite During Ultimate")]
    [SerializeField] private SpriteRenderer _weaponSpriteRenderer; // Reference to the weapon's sprite renderer
    [SerializeField] private Sprite _ultimateWeaponSprite; // New sprite during ultimate

    [Header("Audio During Ultimate")]
    [SerializeField] private AudioSource _audioSource; // Reference to the audio source
    [SerializeField] private AudioClip _ultimateActivationClip; // New serialized audio clip for ultimate activation
    [SerializeField] private float _ultimatePitch = 1.2f; // Pitch during ultimate

    private PlayerShoot _playerShoot;
    private UltimateCharge _ultimateCharge;
    private bool _isUltimateActive = false;

    // Store original values to revert later
    private int _originalDamage;
    private int _originalMaxMagazineSize;
    private float _originalFireRate;
    private float _originalBulletSpeed;
    private GameObject _currentLauncherInstance1;
    private GameObject _currentLauncherInstance2;
    private GameObject _originalProjectilePrefab;
    private Sprite _originalWeaponSprite; // Store original weapon sprite
    private float _originalAudioPitch; // Store original audio pitch

    private void Awake()
    {
    _playerShoot = GetComponent<PlayerShoot>();
    _ultimateCharge = FindFirstObjectByType<UltimateCharge>();

        if (_playerShoot == null)
        {
            Debug.LogError("PlayerShoot component not found on the same GameObject.");
        }

        if (_ultimateCharge == null)
        {
            Debug.LogError("UltimateCharge component not found in scene.");
        }

        // Store original sprite if sprite renderer is assigned
        if (_weaponSpriteRenderer != null)
        {
            _originalWeaponSprite = _weaponSpriteRenderer.sprite;
        }
        else
        {
            Debug.LogWarning("Weapon Sprite Renderer not assigned in LancevilleUltimate component.");
        }

        // Store original audio pitch if audio source is assigned
        if (_audioSource != null)
        {
            _originalAudioPitch = _audioSource.pitch;
        }
        else
        {
            Debug.LogWarning("Audio Source not assigned in LancevilleUltimate component.");
        }
    }

    private void OnUltimate()
    {
        if (!_isUltimateActive && _ultimateCharge != null && _ultimateCharge.IsUltimateReady())
        {
            StartCoroutine(ActivateUltimate());
        }
    }

    private IEnumerator ActivateUltimate()
    {
        _isUltimateActive = true;
        LaunchMissile();

        // Play ultimate activation sound if assigned
        if (_audioSource != null && _ultimateActivationClip != null)
        {
            _audioSource.PlayOneShot(_ultimateActivationClip);
        }

        // Store original values
        _originalDamage = _playerShoot.GetDamage();
        _originalMaxMagazineSize = _playerShoot.GetMaxMagazineSize();
        _originalFireRate = _playerShoot.GetFireRate();
        _originalBulletSpeed = _playerShoot.GetBulletSpeed();
        _originalProjectilePrefab = _playerShoot.GetProjectilePrefab();

        // Apply ultimate values
        _playerShoot.SetDamage(_damage);
        _playerShoot.SetMaxMagazineSize(_maxMagazineSize);
        _playerShoot.SetFireRate(_fireRate);
        _playerShoot.SetBulletSpeed(_bulletSpeed);
        _playerShoot.SetProjectilePrefab(_ProjectilePrefab);

        // Change weapon sprite if assigned
        if (_weaponSpriteRenderer != null && _ultimateWeaponSprite != null)
        {
            _weaponSpriteRenderer.sprite = _ultimateWeaponSprite;
        }

        // Change audio pitch if assigned
        if (_audioSource != null)
        {
            _audioSource.pitch = _ultimatePitch;
        }

        // Refill magazine when ultimate activates
        _playerShoot.RefillMagazine();

        // Wait for ultimate duration
        yield return new WaitForSeconds(_UltDuration);

        // Revert to original values
        _playerShoot.SetDamage(_originalDamage);
        _playerShoot.SetMaxMagazineSize(_originalMaxMagazineSize);
        _playerShoot.SetCurrentMagazineSize(_originalMaxMagazineSize);
        _playerShoot.SetFireRate(_originalFireRate);
        _playerShoot.SetBulletSpeed(_originalBulletSpeed);
        _playerShoot.SetProjectilePrefab(_originalProjectilePrefab);

        // Revert weapon sprite if assigned
        if (_weaponSpriteRenderer != null && _originalWeaponSprite != null)
        {
            _weaponSpriteRenderer.sprite = _originalWeaponSprite;
        }

        // Revert audio pitch if assigned
        if (_audioSource != null)
        {
            _audioSource.pitch = _originalAudioPitch;
        }
        EndMissile();

        // Reset charge
        _ultimateCharge.ResetCharge();

        _isUltimateActive = false;
    }
    private void LaunchMissile()
{
    _currentLauncherInstance1 = Instantiate(_launcherPrefab, _UltimatePoint1.position, _UltimatePoint1.rotation, _UltimatePoint1);
    _currentLauncherInstance2 = Instantiate(_launcherPrefab, _UltimatePoint2.position, _UltimatePoint2.rotation, _UltimatePoint2);

    // Set sorting order for the first launcher instance
    SpriteRenderer sr1 = _currentLauncherInstance1.GetComponent<SpriteRenderer>();
    if (sr1 != null)
    {
        sr1.sortingOrder = -2;
    }
    else
    {
        Debug.LogWarning("No SpriteRenderer found on launcher prefab");
    }
}
    private void EndMissile()
    {
        Destroy(_currentLauncherInstance1);
        Destroy(_currentLauncherInstance2);
        _currentLauncherInstance1 = null;
        _currentLauncherInstance2 = null;
    }
}