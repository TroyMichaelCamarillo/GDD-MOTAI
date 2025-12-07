using UnityEngine;

/// <summary>
/// Attach to a grenade projectile to spawn an AOE indicator sprite at the first impact point.
/// Requires a Collider2D and either Rigidbody2D physics or another collider to trigger OnCollisionEnter2D/OnTriggerEnter2D.
/// </summary>
[DisallowMultipleComponent]
public class LancevilleAoeIndicatorOnImpact : MonoBehaviour
{
    private Sprite _sprite;
    private float _radius;
    private float _duration;
    private int _sortingOrder;
    private Color _color = new Color(1f,1f,1f,0.35f);
    private bool _spawned;

    public void Configure(Sprite sprite, float radius, float duration, int sortingOrder, Color color)
    {
        _sprite = sprite;
        _radius = Mathf.Max(0f, radius);
        _duration = Mathf.Max(0f, duration);
        _sortingOrder = sortingOrder;
        _color = color;
    }

    private void Spawn(Vector3 position)
    {
        if (_spawned || _sprite == null) return;
        _spawned = true;
        GameObject circle = new GameObject("AOE Circle (Impact)");
        var sr = circle.AddComponent<SpriteRenderer>();
        sr.sprite = _sprite;
        sr.color = _color;
        sr.sortingOrder = _sortingOrder;
        circle.transform.position = position;

        float diameter = _radius * 2f;
        float spriteWidth = _sprite.bounds.size.x;
        if (spriteWidth > 0.0001f)
        {
            float scale = diameter / spriteWidth;
            circle.transform.localScale = new Vector3(scale, scale, 1f);
        }

        if (_duration > 0f)
        {
            Object.Destroy(circle, _duration);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // Use the first contact point for more accurate placement
        Vector3 pos = transform.position;
        if (collision != null && collision.contactCount > 0)
        {
            pos = collision.GetContact(0).point;
        }
        Spawn(pos);
        // After spawning, we no longer need this component
        Destroy(this);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Fallback if using trigger-based grenades
        Spawn(transform.position);
        Destroy(this);
    }
}
