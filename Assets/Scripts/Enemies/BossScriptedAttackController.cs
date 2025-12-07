using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[System.Serializable]
public class BossScriptedAttackMethod
{
    [Header("Method Settings")]
    public string methodName;
    public UnityEvent attackMethod;
    
    [Header("Attack Pattern Settings")]
    public int totalCalls = 1;
    public float intervalBetweenCalls = 0.2f;
}

[RequireComponent(typeof(Collider2D))]
public class BossScriptedAttackController : MonoBehaviour
{
    [Header("Attack Methods")]
    [SerializeField] private BossScriptedAttackMethod[] attackMethods;
    
    [Header("Attack Cooldown")]
    [SerializeField] private float cooldownBetweenAttacks = 2f;
    
    [Header("Stealth Handling")]
    [SerializeField] private bool _freezeAimWhenInvisible = true;

    // Runtime variables
    private bool _isAttacking = false;
    private bool _isOnCooldown = false;
    private Transform _player;
    private IInvisibility _playerInvisibility;
    private Vector2 _lastVisibleDir = Vector2.right;
    
    // Reference to BossEntrance to check if phase has started
    private BossEntrance bossEntrance;

    private void Awake()
    {
        // Get reference to BossEntrance
        bossEntrance = GetComponent<BossEntrance>();
        if (bossEntrance == null)
        {
            Debug.LogWarning("BossEntrance component not found on " + gameObject.name);
        }

        // Find player
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p)
        {
            _player = p.transform;
            _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
        }
    }

    private void Update()
    {
        // Wait for boss entrance to finish before allowing attacks
        if (bossEntrance != null && !bossEntrance.phaseStart)
        {
            return;
        }

        // Find player if not cached
        if (_player == null)
        {
            var pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null)
            {
                _player = pgo.transform;
                _playerInvisibility = _player.GetComponent<IInvisibility>() ?? _player.GetComponentInChildren<IInvisibility>();
            }
            else return;
        }

        // Don't attack if player is invisible
        if (IsPlayerInvisible()) return;

        // Don't attack if already attacking or on cooldown
        if (_isAttacking || _isOnCooldown) return;

        // Start a random attack method
        StartCoroutine(ExecuteRandomAttackMethod());
    }

    private IEnumerator ExecuteRandomAttackMethod()
    {
        if (attackMethods == null || attackMethods.Length == 0)
        {
            Debug.LogWarning("No attack methods defined for boss!");
            yield break;
        }

        _isAttacking = true;

        // Select a random attack method
        int methodIndex = Random.Range(0, attackMethods.Length);
        BossScriptedAttackMethod method = attackMethods[methodIndex];
        
        Debug.Log($"Executing attack method: {method.methodName}");

        // Execute the attack method
        for (int call = 0; call < method.totalCalls; call++)
        {
            // Invoke the attack method
            method.attackMethod.Invoke();

            // Wait for the interval between calls
            if (call < method.totalCalls - 1) // Don't wait after the last call
            {
                yield return new WaitForSeconds(method.intervalBetweenCalls);
            }
        }

        _isAttacking = false;

        // Start cooldown
        StartCoroutine(AttackCooldown());
    }

    private IEnumerator AttackCooldown()
    {
        _isOnCooldown = true;
        yield return new WaitForSeconds(cooldownBetweenAttacks);
        _isOnCooldown = false;
    }

    private bool IsPlayerInvisible()
    {
        if (_playerInvisibility != null)
        {
            return _playerInvisibility.IsInvisible;
        }
        else
        {
            if (typeof(ColdShotStealth) != null && ColdShotStealth.AnyInvisible)
            {
                var cs = _player.GetComponent<ColdShotStealth>() ?? _player.GetComponentInChildren<ColdShotStealth>();
                if (cs != null && cs.IsInvisible) return true;
            }
        }
        return false;
    }

    // Public method to force a specific attack method
    public void ForceAttackMethod(int methodIndex)
    {
        if (!_isAttacking && !_isOnCooldown && methodIndex >= 0 && methodIndex < attackMethods.Length && 
            (bossEntrance == null || bossEntrance.phaseStart))
        {
            StartCoroutine(ExecuteSpecificAttackMethod(methodIndex));
        }
    }

    private IEnumerator ExecuteSpecificAttackMethod(int methodIndex)
    {
        _isAttacking = true;
        BossScriptedAttackMethod method = attackMethods[methodIndex];
        
        for (int call = 0; call < method.totalCalls; call++)
        {
            method.attackMethod.Invoke();

            if (call < method.totalCalls - 1)
            {
                yield return new WaitForSeconds(method.intervalBetweenCalls);
            }
        }

        _isAttacking = false;
        StartCoroutine(AttackCooldown());
    }

    // Public methods to control attack state
    public void StopAllAttacks()
    {
        StopAllCoroutines();
        _isAttacking = false;
        _isOnCooldown = false;
    }

    public void SetAttackCooldown(float newCooldown)
    {
        cooldownBetweenAttacks = newCooldown;
    }

    // Helper method to add attack methods programmatically
    public void AddAttackMethod(string name, UnityAction method, int totalCalls = 1, float interval = 0.2f)
    {
        if (attackMethods == null)
            attackMethods = new BossScriptedAttackMethod[0];

        var newMethod = new BossScriptedAttackMethod
        {
            methodName = name,
            totalCalls = totalCalls,
            intervalBetweenCalls = interval
        };
        newMethod.attackMethod = new UnityEvent();
        newMethod.attackMethod.AddListener(method);

        // Resize array and add new method
        var newArray = new BossScriptedAttackMethod[attackMethods.Length + 1];
        attackMethods.CopyTo(newArray, 0);
        newArray[attackMethods.Length] = newMethod;
        attackMethods = newArray;
    }
}