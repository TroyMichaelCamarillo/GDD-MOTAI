using UnityEngine;
using System.Collections;

public class EnemyMovement : MonoBehaviour
{
    private Transform player;
    private bool facingRight = true;
    
    [SerializeField] private Transform weapon;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float minWaitTime = 1f;
    [SerializeField] private float maxWaitTime = 3f;
    [SerializeField] private string controlBoxTag = "EnemyControl";
    
    private Bounds currentControlBoxBounds;
    private bool isInControlBox = false;
    private Vector2 targetPosition;
    private bool isMoving = false;
    private float moveTimer = 0f;
    private float waitDuration = 0f;
    public bool canWalk = true;
    private Rigidbody2D rb;
    private Collider2D controlBoxCollider;

    void Start()
    {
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
            // Add Rigidbody2D if missing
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
        if (!isInControlBox || !canWalk || rb == null)
        {
            isMoving = false;
            return;
        }
        
        moveTimer += Time.deltaTime;
        
        if (isMoving)
        {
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
            else if (moveTimer >= waitDuration)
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
        
        targetPosition = new Vector2(
            Random.Range(currentControlBoxBounds.min.x, currentControlBoxBounds.max.x),
            Random.Range(currentControlBoxBounds.min.y, currentControlBoxBounds.max.y)
        );
        
        Debug.Log("New target position: " + targetPosition);
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(controlBoxTag))
        {
            isInControlBox = true;
            controlBoxCollider = other;
            currentControlBoxBounds = other.bounds;
            
            Debug.Log("Entered control box: " + other.gameObject.name + ", bounds: " + currentControlBoxBounds);
            
            if (canWalk)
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
        
        if (canWalk && !wasWalking && isInControlBox)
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
    }
}