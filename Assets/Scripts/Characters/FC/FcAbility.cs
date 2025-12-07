using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// FC Ability:
/// - On use (5s CD), triggers a small explosion centered on the player:
///   - Deals 1 damage to self.
///   - Deals 10 damage to enemies in a small radius.
/// - Then launches the player into the air with projectile-like motion from their current movement direction.
/// - Grants temporary immunity to projectiles while airborne (implemented via layer swap).
/// Optional: spawns a small indicator VFX at the explosion point.
/// </summary>
[DisallowMultipleComponent]
public class FcAbility : MonoBehaviour
{
    [Header("Cooldown")]
    [SerializeField, Min(0f)] private float _cooldown = 5f;
    private float _cooldownEnd = 0f;

    [Header("Explosion")]
    [SerializeField, Min(0f)] private float _radius = 1.2f;
    [SerializeField, Min(0f)] private float _damageToEnemies = 10f;
    [SerializeField, Min(0f)] private float _damageToSelf = 1f;
    [SerializeField] private LayerMask _enemyMask;
    [SerializeField] private GameObject _indicatorPrefab; // optional, uses AoeIndicatorSpawner if present
    [SerializeField, Min(0f)] private float _indicatorDuration = 0.25f;
    [SerializeField] private Color _indicatorColor = new Color(1f, 0.6f, 0.1f, 0.9f);
    [SerializeField] private int _indicatorSortingOrder = 5;

    [Header("Launch (Airborne)")]
    [SerializeField, Min(0f)] private float _verticalSpeed = 12f; // initial upward speed
    [SerializeField, Min(0f)] private float _horizontalBoost = 6f; // added horizontal speed in current move direction
    [SerializeField, Min(0f)] private float _airborneDuration = 0.9f; // immunity duration / estimated hang time
    [SerializeField] private string _projectileImmuneLayerName = "UtilsOfPlayer"; // change to a layer that projectiles ignore
    [SerializeField] private bool _useImpulse = true; // use AddForce impulse instead of directly setting velocity
    [SerializeField, Min(0f)] private float _upwardImpulse = 12f;
    [SerializeField, Min(0f)] private float _horizontalImpulse = 6f;
    [SerializeField] private bool _disableMovementDuringAirborne = true; // prevent movement scripts from overriding motion
    [SerializeField, Min(0f)] private float _bumpUpOffset = 0.08f; // tiny lift before applying impulse to avoid ground stick

    [Header("Cursor Aimed Jump")]
    [SerializeField] private bool _aimTowardsCursor = true; // if true, jump direction will bias towards cursor
    [SerializeField, Min(0f)] private float _maxCursorDistance = 6f; // clamp target within this distance
    [SerializeField] private bool _clampTargetToMaxDistance = true; // if true, clamp; otherwise allow full distance

    [Header("Ballistic Jump")]
    [Tooltip("Use time-of-flight solver to reach cursor with a ballistic arc.")]
    [SerializeField] private bool _useTimeOfFlight = true;
    [SerializeField, Min(0.05f)] private float _flightTime = 0.6f;
    [SerializeField, Min(0.05f)] private float _maxFlightTime = 1.25f;
    [SerializeField] private bool _autoAdjustTimeForSpeedLimit = true;
    [SerializeField, Min(0.1f)] private float _maxLaunchSpeed = 18f;
    [Tooltip("If true, the airborne/immunity window matches the computed flight time.")]
    [SerializeField] private bool _matchAirborneToFlightTime = true;
    [Tooltip("When using ballistic launch, zero out existing velocity before applying the new launch.")]
    [SerializeField] private bool _zeroVelocityBeforeLaunch = true;
    [Tooltip("When using ballistic launch, set velocity directly instead of impulse for precision.")]
    [SerializeField] private bool _ballisticUseDirectVelocity = true;
    [Tooltip("Continuously enforce the computed ballistic velocity during flight to prevent drift/overextension.")]
    [SerializeField] private bool _enforceBallisticDuringFlight = true;
    [Header("Landing Control")]
    [Tooltip("At the end of airborne window, snap to predicted landing and zero velocity to prevent overextension.")]
    [SerializeField] private bool _snapToLandingAtEnd = true;
    [SerializeField, Min(0f)] private float _maxSnapDistance = 1.5f;
    [SerializeField] private bool _zeroVelocityOnLand = true;

    [Header("Audio")]
    [SerializeField] private AudioClip _explodeClip;
    [SerializeField, Range(0f,1f)] private float _explodeVolume = 1f;
    private AudioSource _audio;

    private Rigidbody2D _rb;
    private HealthController _health;
    private int _originalLayer;
    private Camera _cam;
    private MovementBase _movement;
    private SpriteArcAnimator _spriteArc;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _health = GetComponent<HealthController>();
    _movement = GetComponent<MovementBase>();
        _audio = GetComponent<AudioSource>();
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }
        _cam = Camera.main;
    _spriteArc = GetComponent<SpriteArcAnimator>();
    }

    // Default Input System hooks — any of these will work with PlayerInput "Send Messages"
    public void OnAbility(InputValue value) { if (value.isPressed) TryActivate(); }
    public void OnAbility() { TryActivate(); }
    public void OnAbility(UnityEngine.InputSystem.InputAction.CallbackContext ctx) { if (ctx.performed) TryActivate(); }

    // Some input maps use "Skill" for abilities
    public void OnSkill(InputValue value) { if (value.isPressed) TryActivate(); }
    public void OnSkill() { TryActivate(); }
    public void OnSkill(UnityEngine.InputSystem.InputAction.CallbackContext ctx) { if (ctx.performed) TryActivate(); }

    private void TryActivate()
    {
        if (Time.time < _cooldownEnd) return;
        StartCoroutine(ExecuteAbility());
    }

    private IEnumerator ExecuteAbility()
    {
    _cooldownEnd = Time.time + _cooldown;

        Vector3 center = transform.position;
        // Track the airborne/immunity window consistently across physics restore and layer immunity
        float airborneWindow = _airborneDuration;

        // Determine target and apply max distance clamping before any effects
        Vector3 mouseWorld = center;
        Vector2 toCursor = Vector2.right;
        float cursorDist = float.PositiveInfinity;
        bool haveCursor = false;
        if (_aimTowardsCursor && _cam != null && Mouse.current != null)
        {
            mouseWorld = _cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            mouseWorld.z = center.z;
            toCursor = (mouseWorld - center);
            cursorDist = toCursor.magnitude;
            haveCursor = true;
            if (_clampTargetToMaxDistance && _maxCursorDistance > 0f && cursorDist > _maxCursorDistance)
            {
                mouseWorld = center + (Vector3)(toCursor.normalized * _maxCursorDistance);
                toCursor = (mouseWorld - center);
                cursorDist = _maxCursorDistance;
            }
        }

    // Spawn quick indicator VFX
        if (_indicatorPrefab != null)
        {
            var go = Instantiate(_indicatorPrefab, center, Quaternion.identity);
            var spawner = go.GetComponent<AoeIndicatorSpawner>();
            if (spawner != null)
            {
                spawner.radius = _radius;
                spawner.duration = _indicatorDuration;
                spawner.sortingOrder = _indicatorSortingOrder;
                spawner.color = _indicatorColor;
                spawner.spawnOnStart = true;
            }
            else
            {
                var sr = go.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    var c = sr.color; c.r = _indicatorColor.r; c.g = _indicatorColor.g; c.b = _indicatorColor.b; c.a = _indicatorColor.a; sr.color = c;
                    sr.sortingOrder = _indicatorSortingOrder;
                    float diameter = _radius * 2f;
                    float spriteWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
                    float targetScale = spriteWidth > 0.0001f ? (diameter / spriteWidth) : 1f;
                    go.transform.localScale = Vector3.one * targetScale;
                    var fade = go.GetComponent<SpriteFadeAndDestroy>();
                    if (fade == null) fade = go.AddComponent<SpriteFadeAndDestroy>();
                    fade.duration = _indicatorDuration;
                }
            }
        }

        // Damage self (1 dmg) regardless of overlaps
        if (_health != null && _damageToSelf > 0f)
        {
            _health.TakeDamage(_damageToSelf);
        }

        // Damage enemies in radius (10 dmg)
        Collider2D[] hits = _enemyMask.value != 0 ? Physics2D.OverlapCircleAll(center, _radius, _enemyMask) : Physics2D.OverlapCircleAll(center, _radius);
        if (hits != null && hits.Length > 0)
        {
            foreach (var h in hits)
            {
                if (h == null) continue;
                if (_enemyMask.value == 0 && !h.CompareTag("Enemy")) continue;
                var hc = h.GetComponent<HealthController>();
                if (hc != null)
                {
                    hc.TakeDamage(_damageToEnemies);
                }
            }
        }

        // Play explosion SFX
        if (_explodeClip != null && _audio != null)
        {
            _audio.PlayOneShot(_explodeClip, _explodeVolume);
        }

        // Launch player toward cursor using ballistic arc (or fallback)
        if (_rb != null)
        {
            // Temporarily relax constraints that might prevent vertical motion
            var originalConstraints = _rb.constraints;
            if ((originalConstraints & RigidbodyConstraints2D.FreezePositionY) != 0)
            {
                _rb.constraints = originalConstraints & ~RigidbodyConstraints2D.FreezePositionY;
            }

            var originalBodyType = _rb.bodyType;
            if (originalBodyType != RigidbodyType2D.Dynamic)
            {
                _rb.bodyType = RigidbodyType2D.Dynamic;
            }

            // Optionally disable movement scripts that might overwrite velocity each frame
            bool movementWasEnabled = false;
            if (_disableMovementDuringAirborne && _movement != null && _movement.enabled)
            {
                movementWasEnabled = true;
                _movement.enabled = false;
            }

            // Nudge upward slightly to avoid immediate ground re-collision
            if (_bumpUpOffset > 0f)
            {
                transform.position += Vector3.up * _bumpUpOffset;
            }

            Vector2 currentVel = _rb.linearVelocity;

            if (_useTimeOfFlight && haveCursor)
            {
                // Solve initial velocity to reach mouseWorld after flight time under gravity
                float g = Physics2D.gravity.y * _rb.gravityScale; // negative in Unity default
                float T = Mathf.Max(0.05f, _flightTime);
                Vector2 delta = (Vector2)(mouseWorld - center);

                // Optionally adjust T to respect max speed
                if (_autoAdjustTimeForSpeedLimit && _maxLaunchSpeed > 0.1f)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float vxTry = delta.x / T;
                        float vyTry = (delta.y - 0.5f * g * T * T) / T;
                        float speedTry = Mathf.Sqrt(vxTry * vxTry + vyTry * vyTry);
                        if (speedTry <= _maxLaunchSpeed || T >= _maxFlightTime - 0.0001f)
                            break;
                        T = Mathf.Min(_maxFlightTime, T * 1.25f);
                    }
                }

                float vx = delta.x / T;
                float vy = (delta.y - 0.5f * g * T * T) / T;
                Vector2 v0 = new Vector2(vx, vy);

                if (_bumpUpOffset > 0f)
                {
                    transform.position += Vector3.up * _bumpUpOffset;
                }

                if (_zeroVelocityBeforeLaunch) _rb.linearVelocity = Vector2.zero;

                if (_ballisticUseDirectVelocity)
                {
                    _rb.linearVelocity = v0;
                }
                else
                {
                    if (_useImpulse)
                    {
                        // Impulse to change current velocity to desired v0
                        Vector2 deltaV = v0 - _rb.linearVelocity;
                        _rb.AddForce(deltaV * _rb.mass, ForceMode2D.Impulse);
                    }
                    else
                    {
                        _rb.linearVelocity = v0;
                    }
                }

                if (_enforceBallisticDuringFlight)
                {
                    StartCoroutine(EnforceBallisticFlight(airborneWindow, v0, g));
                }

                // Predict landing and optionally snap at end
                Vector2 predictedLanding = (Vector2)center + v0 * T + new Vector2(0f, 0.5f * g * T * T);
                if (_snapToLandingAtEnd || _zeroVelocityOnLand)
                {
                    StartCoroutine(LandAtEnd(airborneWindow, predictedLanding));
                }

                if (_matchAirborneToFlightTime) airborneWindow = T; else airborneWindow = _airborneDuration;
            }
            else
            {
                // Fallback: legacy boost/impulse in facing/velocity direction
                Vector2 horizDir = currentVel.sqrMagnitude > 0.01f ? currentVel.normalized : (Vector2)transform.right;
                if (_bumpUpOffset > 0f) transform.position += Vector3.up * _bumpUpOffset;
                if (_useImpulse)
                {
                    Vector2 impulse = horizDir.normalized * _horizontalImpulse + Vector2.up * _upwardImpulse;
                    _rb.AddForce(impulse, ForceMode2D.Impulse);
                }
                else
                {
                    Vector2 launchVel = horizDir.normalized * _horizontalBoost + Vector2.up * _verticalSpeed;
                    _rb.linearVelocity = launchVel;
                }
                airborneWindow = _airborneDuration;
            }

            // Maintain airborne window with immunity, then restore states (layer restore occurs below)
            // Wait handled by immunity section to avoid double waits

            // Restore movement and constraints after airborne duration via helper coroutine
            // Keep physics states in sync with perceived flight
            StartCoroutine(RestoreAfterAirborne(airborneWindow, originalConstraints, originalBodyType, movementWasEnabled));

            // Optional: visual-only sprite arc (does not affect physics), match duration to airborneWindow and return to base at end
            if (_spriteArc != null)
            {
                // Visual arc should be vertical-only to avoid horizontal desync with physics
                Vector2 localOffset = Vector2.zero; // no horizontal offset
                _spriteArc.PlayArc(localOffset, Mathf.Max(0.1f, airborneWindow), SpriteArcAnimator.ArcMode.Projectile, 1.1f, null, null, true, 0.08f);
            }
        }

        // Temporary projectile immunity via layer swap
        // Robust projectile immunity: always restore layer, even if airborne window interrupted
        int immuneLayer = LayerMask.NameToLayer(_projectileImmuneLayerName);
        bool layerSwapped = false;
        if (immuneLayer >= 0 && gameObject.layer != immuneLayer)
        {
            _originalLayer = gameObject.layer;
            gameObject.layer = immuneLayer;
            layerSwapped = true;
        }
        // Use the same airborne time used by physics state restoration
        float waitTime = Mathf.Max(0f, airborneWindow);
        yield return new WaitForSeconds(waitTime);
        // Restore layer after airborne window
        if (layerSwapped)
        {
            gameObject.layer = _originalLayer;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
    private IEnumerator RestoreAfterAirborne(float wait, RigidbodyConstraints2D originalConstraints, RigidbodyType2D originalBodyType, bool movementWasEnabled)
    {
        yield return new WaitForSeconds(wait);
        if (_rb != null)
        {
            _rb.constraints = originalConstraints;
            _rb.bodyType = originalBodyType;
        }
        if (_disableMovementDuringAirborne && _movement != null && movementWasEnabled)
        {
            _movement.enabled = true;
        }
    }

    private IEnumerator EnforceBallisticFlight(float duration, Vector2 initialVelocity, float gravityY)
    {
        // Apply v(t) = v0 + g t over the flight to limit external drift
        float t = 0f;
        WaitForFixedUpdate wait = new WaitForFixedUpdate();
        while (t < duration)
        {
            if (_rb == null) yield break;
            float vy = initialVelocity.y + gravityY * t;
            Vector2 v = new Vector2(initialVelocity.x, vy);
            _rb.linearVelocity = v;
            yield return wait;
            t += Time.fixedDeltaTime;
        }
    }

    private IEnumerator LandAtEnd(float wait, Vector2 predictedLanding)
    {
        yield return new WaitForSeconds(wait);
        if (_rb == null) yield break;
        // Optionally snap if close enough to predicted landing to remove small drift
        if (_snapToLandingAtEnd)
        {
            Vector2 current = _rb.position;
            float dist = Vector2.Distance(current, predictedLanding);
            if (dist <= _maxSnapDistance)
            {
                _rb.position = predictedLanding;
            }
        }
        if (_zeroVelocityOnLand)
        {
            _rb.linearVelocity = Vector2.zero;
        }
    }
}
