using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CapturableEnemy))]
public class EnemyFuzzyPrey : MonoBehaviour
{
    private enum FuzzyState
    {
        Patrol,
        EvasiveMovement,
        Flee,
        Hide
    }

    [Header("Referencias")]
    public Transform player;
    public Transform[] patrolPoints;
    public Transform[] hidePoints;

    [Header("Percepción")]
    public float viewDistance = 10f;
    public float dangerDistance = 2.5f;
    public float memoryDuration = 3f;
    public LayerMask visionMask = ~0;

    [Header("Movimiento")]
    public float patrolSpeed = 2.5f;
    public float evasiveSpeed = 4f;
    public float fleeSpeed = 5.5f;
    public float escapeDistance = 7f;
    public float maxHideSearchDistance = 12f;

    [Header("Decisión difusa")]
    public float decisionInterval = 0.25f;

    [Header("Ocultamiento")]
    public float hideDuration = 2f;

    [Header("Debug")]
    [Range(0f, 1f)] public float currentDanger;
    public string currentStateName;
    public float distanceFactor;
    public float visibilityFactor;
    public float memoryFactor;
    public float approachFactor;

    private NavMeshAgent agent;
    private CapturableEnemy capturableEnemy;

    private FuzzyState currentState;
    private int patrolIndex;
    private float decisionTimer;
    private float lastSeenPlayerTime = -999f;
    private float hideTimer;
    private bool isHiding;

    private Vector3 previousPlayerPosition;
    private Vector3 estimatedPlayerVelocity;
    private Transform selectedHidePoint;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        capturableEnemy = GetComponent<CapturableEnemy>();
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                player = playerObject.transform;
        }

        if (player != null)
            previousPlayerPosition = player.position;

        currentState = FuzzyState.Patrol;
        currentStateName = currentState.ToString();

        SetNextPatrolDestination();
    }

    private void Update()
    {
        if (capturableEnemy != null && capturableEnemy.IsCaptured)
            return;

        if (GameManagerHiddenMambo.Instance != null && GameManagerHiddenMambo.Instance.GameFinished)
            return;

        UpdatePlayerVelocity();

        if (isHiding)
        {
            HandleHiding();
            return;
        }

        decisionTimer -= Time.deltaTime;

        if (decisionTimer <= 0f)
        {
            decisionTimer = decisionInterval;
            EvaluateFuzzyDecision();
        }

        if (HasReachedDestination())
        {
            if (currentState == FuzzyState.Patrol)
            {
                SetNextPatrolDestination();
            }
            else if (currentState == FuzzyState.EvasiveMovement)
            {
                SetEvasiveDestination();
            }
            else if (currentState == FuzzyState.Flee)
            {
                SetFleeDestination();
            }
            else if (currentState == FuzzyState.Hide)
            {
                StartHiding();
            }
        }
    }

    private void UpdatePlayerVelocity()
    {
        if (player == null)
            return;

        estimatedPlayerVelocity = (player.position - previousPlayerPosition) / Mathf.Max(Time.deltaTime, 0.001f);
        previousPlayerPosition = player.position;
    }

    private void EvaluateFuzzyDecision()
    {
        currentDanger = CalculateDangerLevel();

        Transform nearestHidePoint = GetNearestHidePoint(out float nearestHideDistance);

        float hideCloseness = 0f;

        if (nearestHidePoint != null)
        {
            hideCloseness = Mathf.InverseLerp(maxHideSearchDistance, 0f, nearestHideDistance);
        }

        float dangerLow = DescendingMembership(currentDanger, 0.25f, 0.55f);
        float dangerMedium = TriangleMembership(currentDanger, 0.25f, 0.5f, 0.75f);
        float dangerHigh = AscendingMembership(currentDanger, 0.5f, 0.8f);
        float dangerCritical = AscendingMembership(currentDanger, 0.75f, 0.95f);

        float patrolScore = dangerLow;
        float evasiveScore = dangerMedium + dangerHigh * 0.25f;
        float fleeScore = dangerHigh * (1f - hideCloseness) + dangerCritical * 0.5f;
        float hideScore = (dangerHigh * 0.5f + dangerCritical) * hideCloseness;

        if (nearestHidePoint == null)
        {
            hideScore = 0f;
            fleeScore += dangerCritical;
        }

        if (hideScore >= fleeScore && hideScore >= evasiveScore && hideScore >= patrolScore)
        {
            selectedHidePoint = nearestHidePoint;
            ChangeState(FuzzyState.Hide);
        }
        else if (fleeScore >= evasiveScore && fleeScore >= patrolScore)
        {
            ChangeState(FuzzyState.Flee);
        }
        else if (evasiveScore >= patrolScore)
        {
            ChangeState(FuzzyState.EvasiveMovement);
        }
        else
        {
            ChangeState(FuzzyState.Patrol);
        }
    }

    private float CalculateDangerLevel()
    {
        if (player == null)
            return 0f;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        distanceFactor = Mathf.InverseLerp(viewDistance, dangerDistance, distanceToPlayer);

        bool canSeePlayer = CanSeePlayer();
        visibilityFactor = canSeePlayer ? 1f : 0f;

        if (canSeePlayer)
            lastSeenPlayerTime = Time.time;

        float timeSinceSeen = Time.time - lastSeenPlayerTime;
        memoryFactor = Mathf.Clamp01(1f - (timeSinceSeen / memoryDuration));

        approachFactor = CalculateApproachFactor();

        float danger =
            distanceFactor * 0.45f +
            visibilityFactor * 0.25f +
            memoryFactor * 0.20f +
            approachFactor * 0.10f;

        return Mathf.Clamp01(danger);
    }

    private float CalculateApproachFactor()
    {
        if (player == null)
            return 0f;

        Vector3 playerVelocity = estimatedPlayerVelocity;
        playerVelocity.y = 0f;

        if (playerVelocity.magnitude < 0.1f)
            return 0f;

        Vector3 directionFromPlayerToEnemy = transform.position - player.position;
        directionFromPlayerToEnemy.y = 0f;

        if (directionFromPlayerToEnemy.magnitude < 0.1f)
            return 0f;

        float dot = Vector3.Dot(playerVelocity.normalized, directionFromPlayerToEnemy.normalized);

        return Mathf.Clamp01(dot);
    }

    private bool CanSeePlayer()
    {
        if (player == null)
            return false;

        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > viewDistance)
            return false;

        Vector3 origin = transform.position + Vector3.up * 0.7f;
        Vector3 target = player.position + Vector3.up * 0.7f;
        Vector3 direction = (target - origin).normalized;

        origin += direction * 0.4f;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, viewDistance, visionMask))
        {
            if (hit.transform == player || hit.transform.IsChildOf(player))
                return true;
        }

        return false;
    }

    private void ChangeState(FuzzyState newState)
    {
        currentState = newState;
        currentStateName = currentState.ToString();

        if (newState == FuzzyState.Patrol)
        {
            agent.speed = patrolSpeed;

            if (!agent.hasPath || HasReachedDestination())
                SetNextPatrolDestination();
        }
        else if (newState == FuzzyState.EvasiveMovement)
        {
            agent.speed = evasiveSpeed;
            SetEvasiveDestination();
        }
        else if (newState == FuzzyState.Flee)
        {
            agent.speed = fleeSpeed;
            SetFleeDestination();
        }
        else if (newState == FuzzyState.Hide)
        {
            agent.speed = fleeSpeed;
            SetHideDestination();
        }
    }

    private void SetNextPatrolDestination()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        Transform patrolPoint = patrolPoints[patrolIndex];

        if (patrolPoint == null)
            return;

        agent.isStopped = false;
        agent.speed = patrolSpeed;
        agent.SetDestination(patrolPoint.position);

        patrolIndex++;

        if (patrolIndex >= patrolPoints.Length)
            patrolIndex = 0;
    }

    private void SetEvasiveDestination()
    {
        if (player == null)
            return;

        Vector3 awayFromPlayer = (transform.position - player.position).normalized;
        Vector3 sideDirection = Vector3.Cross(Vector3.up, awayFromPlayer).normalized;

        float sideSign = Random.value > 0.5f ? 1f : -1f;

        Vector3 desiredPosition =
            transform.position +
            awayFromPlayer * (escapeDistance * 0.5f) +
            sideDirection * sideSign * 3f;

        TrySetDestinationOnNavMesh(desiredPosition, 4f);
    }

    private void SetFleeDestination()
    {
        if (player == null)
            return;

        Vector3 awayFromPlayer = (transform.position - player.position).normalized;
        Vector3 randomOffset = Random.insideUnitSphere * 2f;
        randomOffset.y = 0f;

        Vector3 desiredPosition = transform.position + awayFromPlayer * escapeDistance + randomOffset;

        TrySetDestinationOnNavMesh(desiredPosition, escapeDistance);
    }

    private void SetHideDestination()
    {
        if (selectedHidePoint == null)
            selectedHidePoint = GetNearestHidePoint(out _);

        if (selectedHidePoint == null)
        {
            SetFleeDestination();
            return;
        }

        agent.isStopped = false;
        agent.SetDestination(selectedHidePoint.position);
    }

    private Transform GetNearestHidePoint(out float nearestDistance)
    {
        nearestDistance = Mathf.Infinity;

        if (hidePoints == null || hidePoints.Length == 0)
            return null;

        Transform nearest = null;

        foreach (Transform hidePoint in hidePoints)
        {
            if (hidePoint == null)
                continue;

            float distance = Vector3.Distance(transform.position, hidePoint.position);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = hidePoint;
            }
        }

        return nearest;
    }

    private bool TrySetDestinationOnNavMesh(Vector3 desiredPosition, float sampleRadius)
    {
        if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, sampleRadius, NavMesh.AllAreas))
        {
            agent.isStopped = false;
            agent.SetDestination(hit.position);
            return true;
        }

        return false;
    }

    private void StartHiding()
    {
        isHiding = true;
        hideTimer = hideDuration;
        agent.isStopped = true;
    }

    private void HandleHiding()
    {
        hideTimer -= Time.deltaTime;

        if (hideTimer <= 0f)
        {
            isHiding = false;
            agent.isStopped = false;
            selectedHidePoint = null;

            EvaluateFuzzyDecision();
        }
    }

    private bool HasReachedDestination()
    {
        if (agent == null || !agent.enabled)
            return false;

        if (agent.pathPending)
            return false;

        if (agent.remainingDistance > agent.stoppingDistance + 0.2f)
            return false;

        if (agent.hasPath && agent.velocity.sqrMagnitude > 0.01f)
            return false;

        return true;
    }

    private float AscendingMembership(float value, float min, float max)
    {
        return Mathf.Clamp01((value - min) / (max - min));
    }

    private float DescendingMembership(float value, float min, float max)
    {
        return Mathf.Clamp01((max - value) / (max - min));
    }

    private float TriangleMembership(float value, float min, float peak, float max)
    {
        if (value <= min || value >= max)
            return 0f;

        if (Mathf.Approximately(value, peak))
            return 1f;

        if (value < peak)
            return Mathf.Clamp01((value - min) / (peak - min));

        return Mathf.Clamp01((max - value) / (max - peak));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, viewDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dangerDistance);
    }
}