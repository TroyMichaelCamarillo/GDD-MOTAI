using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CameraMovement : MonoBehaviour
{
    public GameObject[] characterPrefabs;

    [SerializeField] private Transform playerTransform;
    [SerializeField] private float smoothTime = 0.3f;

    private Vector3 _velocity = Vector3.zero;

    // Public property to allow changing the target at runtime
    public Transform PlayerTransform 
    { 
        get => playerTransform; 
        set => playerTransform = value; 
    }

    private void Start()
    {
        // If player transform is not set, try to find it automatically
        if (playerTransform == null)
        {
            FindPlayer();
        }
    }

    private void FindPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
        }
        else
        {
            Debug.LogWarning("CameraMovement: Player transform not assigned and no GameObject with 'Player' tag found.");
        }
    }

    private void LateUpdate()
    {
        if (playerTransform == null)
        {
            // Try to find player again if it becomes null
            FindPlayer();
            return;
        }

        // Calculate target position (same as player position but with camera's z)
        Vector3 targetPosition = playerTransform.position;
        targetPosition.z = transform.position.z; // Keep the camera's original z position

        // Smoothly move the camera towards the target position
        transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref _velocity, smoothTime);
    }
}