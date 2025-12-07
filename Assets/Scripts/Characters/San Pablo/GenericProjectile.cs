using UnityEngine;

public class GenericProjectile : MonoBehaviour
{
    [SerializeField] private float _damage = 1f;
    [Header("Visual Override")]
    [SerializeField] private Sprite _overrideSprite;
    [SerializeField, Range(0f, 30f)] private float _overrideSpriteDuration = 0f; // 0 = lifetime
    private Sprite _originalSprite;
    private float _overrideTimer;

    public void SetDamage(float d) => _damage = d;

    private void Awake()
    {
        if (_overrideSprite != null)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                _originalSprite = sr.sprite;
                sr.sprite = _overrideSprite;
                _overrideTimer = _overrideSpriteDuration;
            }
        }
    }

    private void Update()
    {
        if (_overrideSprite != null && _overrideSpriteDuration > 0f && _overrideTimer > 0f)
        {
            _overrideTimer -= Time.deltaTime;
            if (_overrideTimer <= 0f)
            {
                var sr = GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.sprite = _originalSprite;
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HealthController hc = other.GetComponent<HealthController>();
        if (hc != null)
        {
            hc.TakeDamage(_damage);
            Destroy(gameObject);
        }
    }
}
