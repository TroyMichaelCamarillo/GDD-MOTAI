using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BossMovement : MonoBehaviour
{
    private Transform player;
    private bool facingRight = true;
    
    [Header("Movement Settings")]
    [SerializeField] private Transform weapon;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float minWaitTime = 1f;
    [SerializeField] private float maxWaitTime = 3f;
    [SerializeField] private string controlBoxTag = "EnemyControl";
    [SerializeField] private LayerMask obstacleLayer = 1 << 8; // Default to layer 8 (PlayerCollisionWall)
    
    [Header("Pathfinding Settings")]
    [SerializeField] private int maxPathfindingAttempts = 20;
    [SerializeField] private float raycastDistance = 5f;
    [SerializeField] private int raycastDirections = 8;
    [SerializeField] private float minimumMoveDistance = 1f;
    
    private Bounds currentControlBoxBounds;
    private bool isInControlBox = false;
    private Vector2 targetPosition;
    private bool isMoving = false;
    private float moveTimer = 0f;
    private float waitDuration = 0f;
    public bool canWalk = true;
    private Rigidbody2D rb;
    private Collider2D controlBoxCollider;
    private Collider2D bossCollider;
    
    // Reference to BossEntrance to check if phase has started
    private BossEntrance bossEntrance;

    void Start()
    {
        // Get reference to BossEntrance
        bossEntrance = GetComponent<BossEntrance>();
        if (bossEntrance == null)
        {
            Debug.LogWarning("BossEntrance component not found on " + gameObject.name);
        }
        
        // Get boss collider for size reference
        bossCollider = GetComponent<Collider2D>();
        if (bossCollider == null)
        {
            Debug.LogWarning("No Collider2D found on boss for obstacle detection");
        }
        
        FindPlayer();
        
        // Auto-find weapon if not assigned
        if (weapon == null && transform.childCount > 0)
        {
            weapon = transform.GetChild(0);
            Debug.Log("Weapon auto-assigned to: " + weapon.name);
        }
        
        // Get Rigidbody2D component
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            Debug.LogError("No Rigidbody2D found on " + gameObject.name);
            rb = gameObject.AddComponent<Rigidbody2D>();
        }
        
        // Ensure proper settings for movement
        rb.isKinematic = true;
        rb.gravityScale = 0;
        rb.freezeRotation = true;
        
        // Check if we're already inside a control box at start
        CheckForControlBoxAtStart();
    }

    void CheckForControlBoxAtStart()
    {
        Collider2D[] colliders = Physics2D.OverlapPointAll(transform.position);
        foreach (Collider2D collider in colliders)
        {
            if (collider.CompareTag(controlBoxTag))
            {
                OnTriggerEnter2D(collider);
                break;
            }
        }
    }

    void Update()
    {
        // Wait for boss entrance to finish before allowing movement
        if (bossEntrance != null && !bossEntrance.phaseStart)
        {
            return;
        }

        // If we don't have a player reference, try to find it
        if (player == null)
        {
            FindPlayer();
            return;
        }

        // Handle flipping based on player position
        HandleFlipping();
        
        // Rotate weapon to point at player
        if (weapon != null)
        {
            RotateWeaponTowardsPlayer();
        }
        
        // Handle movement in control box
        HandleControlBoxMovement();
    }

    void FindPlayer()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            Debug.Log("Player found: " + player.name);
        }
        else
        {
            Debug.LogWarning("Player not found!");
        }
    }

    void HandleFlipping()
    {
        bool playerIsLeft = player.position.x < transform.position.x;

        if (playerIsLeft && facingRight)
        {
            Flip();
        }
        else if (!playerIsLeft && !facingRight)
        {
            Flip();
        }
    }

    void Flip()
    {
        facingRight = !facingRight;
        Vector3 scaler = transform.localScale;
        scaler.x *= -1;
        transform.localScale = scaler;
    }
    
    void RotateWeaponTowardsPlayer()
    {
        Vector2 direction = player.position - weapon.position;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        
        if (player.position.x < transform.position.x)
        {
            angle += 180f;
        }
        
        weapon.rotation = Quaternion.Euler(0, 0, angle);
    }
    
    void HandleControlBoxMovement()
    {
        // Don't move if boss entrance hasn't finished
        if (bossEntrance != null && !bossEntrance.phaseStart)
        {
            isMoving = false;
            return;
        }
        
        if (!isInControlBox || !canWalk || rb == null)
        {
            isMoving = false;
            return;
        }
        
        moveTimer += Time.deltaTime;
        
        if (isMoving)
        {
            // Check if path to target is blocked
            if (IsPathBlocked(targetPosition))
            {
                Debug.Log("Path to target is blocked, finding new target");
                SetNewRandomTarget();
                moveTimer = 0f;
                return;
            }
            
            // Move towards the target position
            Vector2 newPosition = Vector2.MoveTowards(rb.position, targetPosition, moveSpeed * Time.deltaTime);
            rb.MovePosition(newPosition);
            
            // Check if we've reached the target or if time is up
            float distanceToTarget = Vector2.Distance(rb.position, targetPosition);
            
            if (distanceToTarget < 0.1f)
            {
                // Reached target, wait for duration
                if (moveTimer >= waitDuration)
                {
                    isMoving = false;
                    moveTimer = 0f;
                    waitDuration = Random.Range(minWaitTime, maxWaitTime);
                    Debug.Log("Reached target, waiting for " + waitDuration + " seconds");
                }
            }
            else if (moveTimer >= waitDuration * 2f) // Give extra time if path is long
            {
                // Time is up but haven't reached target, set new target immediately
                SetNewRandomTarget();
                moveTimer = 0f;
                Debug.Log("Time up, setting new target");
            }
        }
        else
        {
            // Wait before choosing a new destination
            if (moveTimer >= waitDuration)
            {
                SetNewRandomTarget();
                moveTimer = 0f;
                isMoving = true;
                Debug.Log("Starting movement to new target");
            }
        }
    }
    
    void SetNewRandomTarget()
    {
        if (!isInControlBox || controlBoxCollider == null) return;
        
        // Update bounds in case the control box has moved
        currentControlBoxBounds = controlBoxCollider.bounds;
        
        // Try to find a valid position that's reachable
        Vector2 potentialTarget;
        int attempts = 0;
        bool foundValidTarget = false;
        
        do
        {
            // First try: random position in control box
            potentialTarget = new Vector2(
                Random.Range(currentControlBoxBounds.min.x, currentControlBoxBounds.max.x),
                Random.Range(currentControlBoxBounds.min.y, currentControlBoxBounds.max.y)
            );
            
            // Check if position is valid and reachable
            if (!IsPositionInsideObstacle(potentialTarget) && !IsPathBlocked(potentialTarget))
            {
                // Check if the distance is reasonable (not too close)
                float distanceToTarget = Vector2.Distance(transform.position, potentialTarget);
                if (distanceToTarget >= minimumMoveDistance)
                {
                    foundValidTarget = true;
                    break;
                }
            }
            
            attempts++;
            
            // If random positions aren't working, try strategic positions
            if (attempts > maxPathfindingAttempts / 2)
            {
                potentialTarget = FindStrategicPosition();
                if (!IsPositionInsideObstacle(potentialTarget) && !IsPathBlocked(potentialTarget))
                {
                    foundValidTarget = true;
                    break;
                }
            }
        }
        while (attempts < maxPathfindingAttempts);
        
        // If we still don't have a valid target, try positions around the player
        if (!foundValidTarget)
        {
            potentialTarget = FindValidPositionNearPlayer();
        }
        
        targetPosition = potentialTarget;
        Debug.Log("New target position: " + targetPosition);
    }
    
    bool IsPositionInsideObstacle(Vector2 position)
    {
        Collider2D obstacle = Physics2D.OverlapPoint(position, obstacleLayer);
        return obstacle != null;
    }
    
    bool IsPathBlocked(Vector2 targetPos)
    {
        Vector2 direction = targetPos - (Vector2)transform.position;
        float distance = direction.magnitude;
        
        if (distance < 0.1f) return false; // Too close to matter
        
        // Raycast to check if path is clear
        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction.normalized, distance, obstacleLayer);
        
        // Debug visualization
        Debug.DrawLine(transform.position, targetPos, hit.collider != null ? Color.red : Color.green, 1f);
        
        return hit.collider != null;
    }
    
    Vector2 FindStrategicPosition()
    {
        // Try positions in different directions from current position
        float[] angles = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
        
        foreach (float angle in angles)
        {
            Vector2 direction = Quaternion.Euler(0, 0, angle) * Vector2.right;
            Vector2 potentialTarget = (Vector2)transform.position + direction * raycastDistance;
            
            // Clamp to control box bounds
            potentialTarget.x = Mathf.Clamp(potentialTarget.x, currentControlBoxBounds.min.x, currentControlBoxBounds.max.x);
            potentialTarget.y = Mathf.Clamp(potentialTarget.y, currentControlBoxBounds.min.y, currentControlBoxBounds.max.y);
            
            if (!IsPositionInsideObstacle(potentialTarget) && !IsPathBlocked(potentialTarget))
            {
                return potentialTarget;
            }
        }
        
        // If no strategic position found, return current position (won't move)
        return transform.position;
    }
    
    Vector2 FindValidPositionNearPlayer()
    {
        if (player == null) return transform.position;
        
        Vector2 playerPos = player.position;
        Vector2 validPosition = playerPos;
        int attempts = 0;
        float searchRadius = 3f;
        
        // Try to find a valid position around the player
        do
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float distance = Random.Range(minimumMoveDistance, searchRadius);
            
            validPosition = playerPos + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            
            // Clamp to control box bounds
            validPosition.x = Mathf.Clamp(validPosition.x, currentControlBoxBounds.min.x, currentControlBoxBounds.max.x);
            validPosition.y = Mathf.Clamp(validPosition.y, currentControlBoxBounds.min.y, currentControlBoxBounds.max.y);
            
            attempts++;
        }
        while ((IsPositionInsideObstacle(validPosition) || IsPathBlocked(validPosition)) && 
               attempts < maxPathfindingAttempts);
        
        // If still not valid, just use current position (won't move)
        if (attempts >= maxPathfindingAttempts || IsPositionInsideObstacle(validPosition) || IsPathBlocked(validPosition))
        {
            Debug.LogWarning("Could not find valid position near player, staying put");
            return transform.position;
        }
        
        return validPosition;
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(controlBoxTag))
        {
            isInControlBox = true;
            controlBoxCollider = other;
            currentControlBoxBounds = other.bounds;
            
            Debug.Log("Entered control box: " + other.gameObject.name + ", bounds: " + currentControlBoxBounds);
            
            if (canWalk && (bossEntrance == null || bossEntrance.phaseStart))
            {
                SetNewRandomTarget();
                waitDuration = Random.Range(minWaitTime, maxWaitTime);
                isMoving = true;
                moveTimer = 0f;
            }
        }
    }
    
    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag(controlBoxTag))
        {
            isInControlBox = false;
            isMoving = false;
            controlBoxCollider = null;
            Debug.Log("Exited control box: " + other.gameObject.name);
        }
    }
    
    // Public method to toggle canWalk
    public void SetCanWalk(bool walkState)
    {
        bool wasWalking = canWalk;
        canWalk = walkState;
        
        if (canWalk && !wasWalking && isInControlBox && (bossEntrance == null || bossEntrance.phaseStart))
        {
            SetNewRandomTarget();
            waitDuration = Random.Range(minWaitTime, maxWaitTime);
            isMoving = true;
            moveTimer = 0f;
        }
        else if (!canWalk)
        {
            isMoving = false;
        }
    }
    
    // Debug visualization
    void OnDrawGizmosSelected()
    {
        if (isInControlBox)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(currentControlBoxBounds.center, currentControlBoxBounds.size);
            
            if (isMoving)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, targetPosition);
                Gizmos.DrawSphere(targetPosition, 0.2f);
            }
        }
        
        // Draw obstacle layer visualization
        Gizmos.color = Color.yellow;
        Collider2D[] obstacles = Physics2D.OverlapAreaAll(
            currentControlBoxBounds.min, 
            currentControlBoxBounds.max, 
            obstacleLayer
        );
        
        foreach (Collider2D obstacle in obstacles)
        {
            if (obstacle.bounds.Intersects(currentControlBoxBounds))
            {
                Gizmos.DrawWireCube(obstacle.bounds.center, obstacle.bounds.size);
            }
        }
    }
}