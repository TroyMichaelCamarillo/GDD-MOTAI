using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ThreeDIllusionAttack : MonoBehaviour
{
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private int numberOfProjectiles = 30;
    [SerializeField] private float minLaunchSpeed = 5f;
    [SerializeField] private float maxLaunchSpeed = 10f;
    [SerializeField] private float initialLaunchTime = 2f;

    [SerializeField] private float freezeTime = 1f;
    [SerializeField] private float minZDepth = -3f;
    [SerializeField] private float maxZDepth = 3f;

    [SerializeField] private float guideObjectSpeed = 8f;
    [SerializeField] private float guideObjectAccelerationTime = 1.5f;
    [SerializeField] private float maxRotationSpeed = 180f;
    [SerializeField] private float accelerationTime = 0.8f;
    [SerializeField] private float directionChangeInterval = 2f;

    [SerializeField] private Transform firePoint;
    
    private List<Transform> activeProjectiles = new List<Transform>();
    private List<Vector3> projectileLocalPositions = new List<Vector3>();
    private GameObject guideObject;
    private Transform player;
    private bool isAttackActive = false;
    
    private Vector3 currentRotationAxis = Vector3.up;
    private Vector3 targetRotationAxis = Vector3.up;
    private float currentRotationSpeed = 0f;
    private float targetRotationSpeed = 0f;
    private float axisChangeTimer = 0f;

    private Rigidbody2D guideRb;
    private Vector2 guideTargetDirection;
    private float guideCurrentSpeed = 0f;
    private bool isGuideAccelerating = false;

    private void Awake()
    {
        if (firePoint == null)
            firePoint = transform;
        
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            player = playerObj.transform;
    }

    public void ExecuteAttack()
    {
        if (isAttackActive) return;
        
        StartCoroutine(AttackSequence());
    }

    private IEnumerator AttackSequence()
    {
        isAttackActive = true;
        activeProjectiles.Clear();
        projectileLocalPositions.Clear();

        Debug.Log("Phase 1: Launching projectiles randomly");
        yield return StartCoroutine(LaunchProjectiles());

        Debug.Log("Phase 2: Freezing projectiles");
        yield return new WaitForSeconds(initialLaunchTime);
        yield return StartCoroutine(FreezeProjectiles());

        Debug.Log("Phase 3: Starting 3D sphere movement");
        yield return StartCoroutine(Start3DSphereMovement());

        isAttackActive = false;
        Debug.Log("3D Sphere Attack completed");
    }

    private IEnumerator LaunchProjectiles()
    {
        for (int i = 0; i < numberOfProjectiles; i++)
        {
            if (projectilePrefab == null) yield break;

            GameObject projectile = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
            activeProjectiles.Add(projectile.transform);
            
            Vector2 randomDir = Random.insideUnitCircle.normalized;
            float speed = Random.Range(minLaunchSpeed, maxLaunchSpeed);
            
            Rigidbody2D rb = projectile.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = randomDir * speed;
            }

            yield return new WaitForSeconds(0.05f);
        }
    }

    private IEnumerator FreezeProjectiles()
    {
        foreach (Transform projectile in activeProjectiles)
        {
            if (projectile != null)
            {
                Rigidbody2D rb = projectile.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.isKinematic = true;
                }
            }
        }

        yield return new WaitForSeconds(freezeTime);

        guideObject = new GameObject("3DSphereGuide");
        Vector3 averagePosition = GetAverageProjectilePosition();
        guideObject.transform.position = averagePosition;

        guideRb = guideObject.AddComponent<Rigidbody2D>();
        guideRb.gravityScale = 0;
        guideRb.linearVelocity = Vector2.zero;
        
        if (player != null)
        {
            guideTargetDirection = ((Vector2)player.position - (Vector2)averagePosition).normalized;
        }
        else
        {
            guideTargetDirection = Vector2.right;
        }

        isGuideAccelerating = true;
        StartCoroutine(AccelerateGuideObject());

        foreach (Transform projectile in activeProjectiles)
        {
            if (projectile != null)
            {
                Vector3 localPos = projectile.position - guideObject.transform.position;
                localPos.z = Random.Range(minZDepth, maxZDepth);
                projectileLocalPositions.Add(localPos);
            }
        }
    }

    private IEnumerator AccelerateGuideObject()
    {
        float accelerationTimer = 0f;
        guideCurrentSpeed = 0f;

        while (isGuideAccelerating && guideRb != null && accelerationTimer < guideObjectAccelerationTime)
        {
            accelerationTimer += Time.deltaTime;
            float t = accelerationTimer / guideObjectAccelerationTime;
            
            guideCurrentSpeed = Mathf.SmoothStep(0f, guideObjectSpeed, t);
            
            guideRb.linearVelocity = guideTargetDirection * guideCurrentSpeed;
            
            yield return null;
        }

        if (guideRb != null)
        {
            guideRb.linearVelocity = guideTargetDirection * guideObjectSpeed;
        }
        
        isGuideAccelerating = false;
    }

    private IEnumerator Start3DSphereMovement()
    {
        currentRotationAxis = Random.onUnitSphere.normalized;
        targetRotationAxis = Random.onUnitSphere.normalized;
        currentRotationSpeed = 0f;
        targetRotationSpeed = Random.Range(maxRotationSpeed * 0.3f, maxRotationSpeed);

        StartCoroutine(UpdateRotationParameters());
        StartCoroutine(SphereOrbitalMovement());

        yield return new WaitForSeconds(8f);

        CleanupAttack();
    }

    private IEnumerator UpdateRotationParameters()
    {
        while (guideObject != null)
        {
            axisChangeTimer += Time.deltaTime;

            if (axisChangeTimer >= directionChangeInterval)
            {
                targetRotationAxis = Random.onUnitSphere.normalized;
                targetRotationSpeed = Random.Range(maxRotationSpeed * 0.3f, maxRotationSpeed);
                axisChangeTimer = 0f;
            }

            currentRotationAxis = Vector3.Slerp(currentRotationAxis, targetRotationAxis, Time.deltaTime * 1.5f);
            currentRotationSpeed = Mathf.Lerp(currentRotationSpeed, targetRotationSpeed, Time.deltaTime * 1.5f);

            yield return null;
        }
    }

    private IEnumerator SphereOrbitalMovement()
    {
        while (guideObject != null && activeProjectiles.Count > 0)
        {
            for (int i = activeProjectiles.Count - 1; i >= 0; i--)
            {
                if (activeProjectiles[i] == null)
                {
                    activeProjectiles.RemoveAt(i);
                    if (i < projectileLocalPositions.Count)
                    {
                        projectileLocalPositions.RemoveAt(i);
                    }
                }
            }

            Vector3 center = guideObject.transform.position;

            for (int i = 0; i < activeProjectiles.Count; i++)
            {
                if (i >= projectileLocalPositions.Count || activeProjectiles[i] == null)
                    continue;

                Quaternion rotation = Quaternion.AngleAxis(currentRotationSpeed * Time.deltaTime, currentRotationAxis);
                projectileLocalPositions[i] = rotation * projectileLocalPositions[i];

                Vector3 worldPos = center + projectileLocalPositions[i];
                activeProjectiles[i].position = new Vector3(worldPos.x, worldPos.y, activeProjectiles[i].position.z);

                activeProjectiles[i].Rotate(0, 0, currentRotationSpeed * Time.deltaTime * 0.2f);
            }

            yield return null;
        }
    }

    private Vector3 GetAverageProjectilePosition()
    {
        if (activeProjectiles.Count == 0) return transform.position;

        Vector3 sum = Vector3.zero;
        int count = 0;

        foreach (Transform projectile in activeProjectiles)
        {
            if (projectile != null)
            {
                sum += projectile.position;
                count++;
            }
        }

        return count > 0 ? sum / count : transform.position;
    }

    private void CleanupAttack()
    {
        StopAllCoroutines();
        isGuideAccelerating = false;
        
        foreach (Transform projectile in activeProjectiles)
        {
            if (projectile != null)
                Destroy(projectile.gameObject);
        }
        activeProjectiles.Clear();
        projectileLocalPositions.Clear();

        if (guideObject != null)
            Destroy(guideObject);

        isAttackActive = false;
    }

    public void StopAttack()
    {
        CleanupAttack();
    }

    private void OnDestroy()
    {
        StopAttack();
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || guideObject == null) return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(guideObject.transform.position, 0.5f);

        Gizmos.color = Color.blue;
        float axisLength = 3f;
        Vector3 axisStart = guideObject.transform.position - currentRotationAxis * axisLength;
        Vector3 axisEnd = guideObject.transform.position + currentRotationAxis * axisLength;
        Gizmos.DrawLine(axisStart, axisEnd);

        if (guideRb != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawRay(guideObject.transform.position, guideRb.linearVelocity.normalized * 2f);
        }
    }

    public void SetProjectilePrefab(GameObject prefab) => projectilePrefab = prefab;
    public void SetProjectileCount(int count) => numberOfProjectiles = count;
    public void SetLaunchSpeed(float min, float max) { minLaunchSpeed = min; maxLaunchSpeed = max; }
    public void SetOrbitalSpeed(float speed) => maxRotationSpeed = speed;
    public void SetZDepthRange(float min, float max) { minZDepth = min; maxZDepth = max; }
    public void SetGuideAccelerationTime(float time) => guideObjectAccelerationTime = time;
}