using UnityEngine;
using UnityEngine.InputSystem;

public class exclusiveFlipMechanicForShieldPutanginaAyokoNaMagCode : MonoBehaviour
{
    [SerializeField] private float xOffset = 1f;
    private Vector3 originalLocalPosition;
    private Transform parent;

    private void Start()
    {
        // Store the original local position and parent reference
        originalLocalPosition = transform.localPosition;
        parent = transform.parent;
        
        if (parent == null)
        {
            Debug.LogError("This script must be attached to a child object!");
            enabled = false;
        }
    }

    private void Update()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        // Get mouse position
        Vector3 mouseScreenPos;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            mouseScreenPos = Mouse.current.position.ReadValue();
        else
            mouseScreenPos = Input.mousePosition;
#else
        mouseScreenPos = Input.mousePosition;
#endif

        Vector3 mouseWorldPos = cam.ScreenToWorldPoint(mouseScreenPos);
        
        // Compare mouse position with parent's position
        if (mouseWorldPos.x < parent.position.x)
        {
            // Mouse is left of parent - apply offset
            transform.localPosition = originalLocalPosition + new Vector3(xOffset, 0, 0);
        }
        else
        {
            // Mouse is right of parent - revert to original position
            transform.localPosition = originalLocalPosition;
        }
    }
}