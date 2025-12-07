using UnityEngine;
using System.Collections;

public class CheckpointZoom : MonoBehaviour
{
    [Header("Zoom Settings")]
    [SerializeField] private float targetOrthographicSize = 5f;
    [SerializeField] private float zoomDuration = 2f;
    
    [Header("Player Detection")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool requirePlayerTag = true;
    
    private Camera mainCamera;
    private Coroutine zoomCoroutine;

    private void Start()
    {
        FindMainCamera();
        
        if (mainCamera == null)
        {
            Debug.LogError("CheckpointZoom: No main camera found in the scene!");
        }
    }

    private void FindMainCamera()
    {
        mainCamera = Camera.main;
        
        if (mainCamera == null)
        {
            Camera[] cameras = FindObjectsOfType<Camera>();
            if (cameras.Length > 0)
            {
                mainCamera = cameras[0];
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (mainCamera == null)
        {
            FindMainCamera();
            if (mainCamera == null) return;
        }
        
        // Check if we need to validate the tag
        if (requirePlayerTag && !other.CompareTag(playerTag)) return;
        
        // Stop any existing zoom coroutine
        if (zoomCoroutine != null)
        {
            StopCoroutine(zoomCoroutine);
        }

        // Start a new zoom coroutine
        zoomCoroutine = StartCoroutine(ZoomCamera());
    }

    private IEnumerator ZoomCamera()
    {
        float initialSize = mainCamera.orthographicSize;
        float elapsedTime = 0f;
        
        // Smoothly zoom to the target size over the specified duration
        while (elapsedTime < zoomDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsedTime / zoomDuration);
            mainCamera.orthographicSize = Mathf.Lerp(initialSize, targetOrthographicSize, t);
            yield return null;
        }
        
        // Ensure we reach the exact target size
        mainCamera.orthographicSize = targetOrthographicSize;
    }

    // Visualize the checkpoint in Scene view
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            if (collider is BoxCollider2D)
            {
                BoxCollider2D boxCollider = (BoxCollider2D)collider;
                Gizmos.DrawWireCube(transform.position + (Vector3)boxCollider.offset, boxCollider.size);
            }
            else if (collider is CircleCollider2D)
            {
                CircleCollider2D circleCollider = (CircleCollider2D)collider;
                Gizmos.DrawWireSphere(transform.position + (Vector3)circleCollider.offset, circleCollider.radius);
            }
        }
        else
        {
            Gizmos.DrawWireCube(transform.position, Vector3.one);
        }
        
        // Draw an arrow pointing up to indicate this is a checkpoint
        Gizmos.color = Color.yellow;
        Vector3 arrowStart = transform.position;
        Vector3 arrowEnd = arrowStart + Vector3.up * 0.5f;
        Gizmos.DrawLine(arrowStart, arrowEnd);
        Gizmos.DrawLine(arrowEnd, arrowEnd + Vector3.down * 0.2f + Vector3.left * 0.2f);
        Gizmos.DrawLine(arrowEnd, arrowEnd + Vector3.down * 0.2f + Vector3.right * 0.2f);
    }
}