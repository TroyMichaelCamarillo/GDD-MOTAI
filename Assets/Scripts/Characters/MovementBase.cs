using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class MovementBase : MonoBehaviour
{
    [SerializeField]
    private float _speed;
    private float _examplevar;

    private Rigidbody2D _rigidbody;
    private Vector2 _movementInput;
    private Vector2 _smoothedMovementInput;
    private Vector2 _movementInputSmoothVelocity;
    private SpriteRenderer _childSpriteRenderer;

    // rifle-specific caches
    private Transform _rifleTransform;
    private SpriteRenderer _rifleSpriteRenderer;

    // --- New serialized overrides (optional) ---
    // Assign these in the Inspector to explicitly tell the component
    // which child is the main body sprite and which is the rifle.
    [SerializeField] private SpriteRenderer _childSpriteRendererSerialized;
    [SerializeField] private Transform _rifleTransformSerialized;
    
    // Shooting control
    private bool _canShoot = true;
    // ------------------------------------------------

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody2D>();
        if (GetComponent<Collider2D>() == null)
        {
            gameObject.AddComponent<BoxCollider2D>();
        }
    }

    private void FixedUpdate()
    {
        SetPlayerVelocity();
        FlipInDirectionOfInput();
        RotateInDirectionOfInput();
    }


    private void FlipInDirectionOfInput()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 mouseScreenPos;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null)
            mouseScreenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        else
            mouseScreenPos = Input.mousePosition;
#else
        mouseScreenPos = Input.mousePosition;
#endif

        Vector3 mouseWorldPos = cam.ScreenToWorldPoint(mouseScreenPos);
        float deltaX = mouseWorldPos.x - transform.position.x;

        if (Mathf.Abs(deltaX) < 0.01f) return;

        // Lazy-cache main visual SpriteRenderer (Lanceville (1))
        if (_childSpriteRenderer == null)
        {
            // Use serialized override if assigned
            if (_childSpriteRendererSerialized != null)
            {
                _childSpriteRenderer = _childSpriteRendererSerialized;
            }
            else
            {
                Transform childByName = transform.Find("Lanceville (1)");
                if (childByName != null)
                    _childSpriteRenderer = childByName.GetComponent<SpriteRenderer>() ?? childByName.GetComponentInChildren<SpriteRenderer>();

                if (_childSpriteRenderer == null)
                    _childSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        bool shouldFlip = deltaX < 0f;

        if (_childSpriteRenderer != null)
        {
            // Body flips horizontally
            _childSpriteRenderer.flipX = shouldFlip;

            // Rifle: only flip Y (vertical) to mirror along with body direction
            if (_rifleSpriteRenderer != null)
            {
                _rifleSpriteRenderer.flipY = shouldFlip;
            }
            else if (_rifleTransform != null)
            {
                Vector3 rScale = _rifleTransform.localScale;
                bool rifleYFlipped = rScale.y < 0f;
                if (shouldFlip != rifleYFlipped)
                {
                    rScale.y = -rScale.y;
                    _rifleTransform.localScale = rScale;
                }
            }

            return;
        }

        // fallback: flip whole object by scale if no child sprite found
        Vector3 scale = transform.localScale;
        bool shouldBeFlipped = deltaX < 0f;
        bool isCurrentlyFlipped = scale.x < 0f;
        if (shouldBeFlipped != isCurrentlyFlipped)
        {
            scale.x = -scale.x;
            transform.localScale = scale;
        }
    }


    private void RotateInDirectionOfInput()
    {
        // Ensure rifle references are cached
        if (_rifleTransform == null || _rifleSpriteRenderer == null)
            CacheRifleReferences();

        if (_rifleTransform == null) return; // nothing to rotate

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 mouseScreenPos;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null)
            mouseScreenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        else
            mouseScreenPos = Input.mousePosition;
#else
        mouseScreenPos = Input.mousePosition;
#endif

        Vector3 mouseWorldPos = cam.ScreenToWorldPoint(mouseScreenPos);

        // Direction from rifle to mouse (world space)
        Vector2 dir = (Vector2)(mouseWorldPos - _rifleTransform.position);
        if (dir.sqrMagnitude < 0.0001f) return;

        // sprite art faces RIGHT (+X) -> angle relative to +X
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        // Apply rotation so the sprite's local +X points at the cursor
        _rifleTransform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Keep rifle's vertical flip matched to the body's horizontal flip (only Y)
        if (_childSpriteRenderer != null && _rifleSpriteRenderer != null)
        {
            _rifleSpriteRenderer.flipY = _childSpriteRenderer.flipX;
        }
        else if (_childSpriteRenderer != null && _rifleTransform != null && _rifleSpriteRenderer == null)
        {
            // fallback: match transform.localScale.y sign to the body flip state
            bool shouldFlip = _childSpriteRenderer.flipX;
            Vector3 rScale = _rifleTransform.localScale;
            bool rifleYFlipped = rScale.y < 0f;
            if (shouldFlip != rifleYFlipped)
            {
                rScale.y = -rScale.y;
                _rifleTransform.localScale = rScale;
            }
        }
    }

    private void CacheRifleReferences()
    {
        // Use serialized override if assigned
        if (_rifleTransformSerialized != null)
        {
            _rifleTransform = _rifleTransformSerialized;
            _rifleSpriteRenderer = _rifleTransformSerialized.GetComponent<SpriteRenderer>() ?? _rifleTransformSerialized.GetComponentInChildren<SpriteRenderer>();
            return;
        }

        // Try find child by name "Lanceville Rifle"
        Transform rifleChild = transform.Find("Lanceville Rifle");
        if (rifleChild != null)
        {
            _rifleTransform = rifleChild;
            _rifleSpriteRenderer = rifleChild.GetComponent<SpriteRenderer>() ?? rifleChild.GetComponentInChildren<SpriteRenderer>();
            return;
        }

        // fallback: find any child named containing "Rifle" or any SpriteRenderer in children that isn't the main one
        foreach (Transform t in transform)
        {
            if (t.name.ToLower().Contains("rifle"))
            {
                _rifleTransform = t;
                _rifleSpriteRenderer = t.GetComponent<SpriteRenderer>() ?? t.GetComponentInChildren<SpriteRenderer>();
                return;
            }
        }

        // last resort: any child sprite renderer that is not the main one
        SpriteRenderer[] childRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var sr in childRenderers)
        {
            if (sr == _childSpriteRenderer) continue;
            _rifleSpriteRenderer = sr;
            _rifleTransform = sr.transform;
            return;
        }
    }

    private void SetPlayerVelocity()
    {
        _smoothedMovementInput = Vector2.SmoothDamp(
            _smoothedMovementInput,
            _movementInput,
            ref _movementInputSmoothVelocity,
            0.1f);
        _rigidbody.linearVelocity = _smoothedMovementInput * _speed;
    }

    private void OnMove(InputValue inputValue)
    {
        _movementInput = inputValue.Get<Vector2>();
    }

    // Expose speed getter/setter for ultimates and buffs
    public float GetSpeed() => _speed;
    public void SetSpeed(float s) => _speed = s;

    // Add these methods for external control
    public void SetCanShoot(bool canShoot)
    {
        _canShoot = canShoot;
    }

    public bool CanShoot()
    {
        return _canShoot;
    }

    // Optional: Add movement control methods
    public void SetCanMove(bool canMove)
    {
        if (!canMove)
        {
            _movementInput = Vector2.zero;
            _smoothedMovementInput = Vector2.zero;
        }
        // You could add a _canMove flag if you need more complex control
    }
}