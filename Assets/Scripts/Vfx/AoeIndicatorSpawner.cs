using UnityEngine;

/// <summary>
/// Spawns a simple AOE circle indicator at this object's position, scales it to a radius,
/// applies optional color/sorting, and adds SpriteFadeAndDestroy for fade-out.
/// Attach this to your explosion VFX prefab or any object that marks the explosion point.
/// </summary>
[DisallowMultipleComponent]
public class AoeIndicatorSpawner : MonoBehaviour
{
    [Header("AOE Indicator Settings")]
    [Tooltip("Sprite used to visualize the AOE circle.")]
    public Sprite circleSprite;

    [Tooltip("World radius of the AOE (in units). The circle's diameter will be 2x this value.")]
    [Min(0f)] public float radius = 1.5f;

    [Tooltip("How long the indicator stays visible and fades out.")]
    [Min(0f)] public float duration = 0.5f;

    [Tooltip("Render order of the circle sprite.")]
    public int sortingOrder = -1;

    [Tooltip("Tint color for the circle sprite.")]
    public Color color = new Color(1f, 1f, 1f, 0.35f);

    [Header("Fade Easing")] 
    [Tooltip("Easing curve for fade alpha over time (1->0). Overrides default of SpriteFadeAndDestroy.")]
    public AnimationCurve fadeEase = AnimationCurve.Linear(0f, 1f, 1f, 0f);

    [Tooltip("If true, spawn on Start. You can also call Spawn() from code.")]
    public bool spawnOnStart = true;

    private GameObject _spawned;

    private void Start()
    {
        if (spawnOnStart)
        {
            Spawn();
        }
    }

    public void Spawn()
    {
        if (circleSprite == null || radius <= 0f)
        {
            return;
        }

        _spawned = new GameObject("AOE Circle (Spawner)");
        var sr = _spawned.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        _spawned.transform.position = transform.position;

        // Scale sprite to match requested radius
        float diameter = radius * 2f;
        float spriteWidth = circleSprite.bounds.size.x; // world units at scale 1
        if (spriteWidth > 0.0001f)
        {
            float scale = diameter / spriteWidth;
            _spawned.transform.localScale = new Vector3(scale, scale, 1f);
        }

        // Add fade
        var fade = _spawned.AddComponent<SpriteFadeAndDestroy>();
        fade.duration = duration;
        if (fadeEase != null)
        {
            fade.ease = fadeEase;
        }
    }
}
