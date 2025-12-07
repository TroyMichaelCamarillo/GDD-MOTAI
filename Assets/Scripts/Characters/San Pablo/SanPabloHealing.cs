using UnityEngine;
using UnityEngine.InputSystem;

public class SanPabloHealing : MonoBehaviour
{
    [SerializeField] private float _cooldownTime = 8f;

    [SerializeField] private float _initialDelay = 0.3f;
    [SerializeField] private int _hotTicks = 5;
    [SerializeField] private int _hotPerTick = 1; // heal per second
    [Header("Heal Visual")]
    [SerializeField] private Sprite _healSprite;
    [SerializeField, Range(0f, 10f)] private float _healSpriteDuration = 1.5f;
    [SerializeField] private Vector2 _healSpriteOffset = new Vector2(0f, 1f);
    [SerializeField, Range(0.1f, 8f)] private float _healSpriteScale = 1f;
    [SerializeField] private bool _destroySpriteOnComplete = true;

    private bool isOnCooldown = false;
    private GameObject _activeHealSprite;

    private void OnSkill(InputValue inputValue)
    {
        // Only trigger on button press and if not on cooldown
        if (inputValue.isPressed && !isOnCooldown)
        {
            StartCoroutine(ActivateHeal());
        }
    }

    private System.Collections.IEnumerator ActivateHeal()
    {
        isOnCooldown = true;

        // Optional brief delay before heal
        yield return new WaitForSeconds(_initialDelay);

        // Spawn heal visual
        if (_healSprite != null)
        {
            _activeHealSprite = new GameObject("HealSprite");
            _activeHealSprite.transform.SetParent(transform, false);
            _activeHealSprite.transform.localPosition = (Vector3)_healSpriteOffset;
            var sr = _activeHealSprite.AddComponent<SpriteRenderer>();
            sr.sprite = _healSprite;
            sr.sortingOrder = 250;
            _activeHealSprite.transform.localScale = Vector3.one * _healSpriteScale;
            if (_healSpriteDuration > 0f)
            {
                Destroy(_activeHealSprite, _healSpriteDuration);
            }
        }

        HealthController healthController = GetComponent<HealthController>();
        if (healthController != null)
        {
            // Immediate heal
            healthController.AddHealth(5);

            // Heal-over-time: _hotPerTick per second for _hotTicks seconds
            for (int i = 0; i < _hotTicks; i++)
            {
                yield return new WaitForSeconds(1f);
                healthController.AddHealth(_hotPerTick);
            }
        }

        // Start cooldown
        yield return new WaitForSeconds(_cooldownTime - _initialDelay - _hotTicks);
        // Ensure cooldown timer doesn't go negative
        isOnCooldown = false;

        if (_destroySpriteOnComplete && _activeHealSprite != null)
        {
            Destroy(_activeHealSprite);
            _activeHealSprite = null;
        }
    }
}
