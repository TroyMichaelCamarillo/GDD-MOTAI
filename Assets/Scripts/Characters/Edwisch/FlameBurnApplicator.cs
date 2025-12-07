using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to Edwisch flame/bullet prefab. While the owner's ultimate is active,
/// this applies a burn DoT to enemies the flame overlaps.
/// </summary>
public class FlameBurnApplicator : MonoBehaviour
{
    [Header("Owner & Gating")]
    [Tooltip("Owning ultimate. If null, will try to find in parents.")]
    [SerializeField] private EdwischUltimate _ownerUltimate;

    [Header("Detection")]
    [SerializeField] private LayerMask _enemyLayers = 1 << 7; // default Enemy
    [SerializeField, Min(0f)] private float _applyRadius = 0.35f;
    [SerializeField, Min(0.01f)] private float _checkInterval = 0.1f;

    [Header("Burn Settings")] 
    [SerializeField, Min(0f)] private float _burnDps = 2f;
    [SerializeField, Min(0.1f)] private float _burnDuration = 4f;

    private float _timer;
    private readonly HashSet<HealthController> _appliedThisFlame = new();

    private void Awake()
    {
        if (_ownerUltimate == null)
        {
            _ownerUltimate = GetComponentInParent<EdwischUltimate>();
            if (_ownerUltimate == null)
            {
                _ownerUltimate = FindFirstObjectByType<EdwischUltimate>();
            }
        }
    }

    public void SetOwnerUltimate(EdwischUltimate ult)
    {
        _ownerUltimate = ult;
    }

    private void Update()
    {
        if (_ownerUltimate == null || !_ownerUltimate.IsActive) return;
        _timer += Time.deltaTime;
        if (_timer < _checkInterval) return;
        _timer = 0f;

        var pos = (Vector2)transform.position;
        var hits = Physics2D.OverlapCircleAll(pos, _applyRadius, _enemyLayers);
        foreach (var col in hits)
        {
            if (!col) continue;
            var hc = col.GetComponentInParent<HealthController>();
            if (hc == null) continue;
            if (_appliedThisFlame.Contains(hc)) continue; // avoid spamming from the same flame

            var burn = hc.GetComponent<global::BurnDoT>();
            if (burn == null)
            {
                burn = hc.gameObject.AddComponent<global::BurnDoT>();
            }

            // Use either local settings or owner's exposed settings
            float dps = _burnDps;
            float dur = _burnDuration;
            if (_ownerUltimate != null)
            {
                dps = _ownerUltimate.BurnDps;
                dur = _ownerUltimate.BurnDuration;
            }
            burn.Apply(dps, dur);
            _appliedThisFlame.Add(hc);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, _applyRadius);
    }
}
