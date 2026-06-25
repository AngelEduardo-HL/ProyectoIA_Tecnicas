using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CapturableEnemy))]
public class EnemyTacticalRiskPrey : MonoBehaviour
{
    private enum TacticalState
    {
        Patrol,
        MoveToSafePosition,
        HoldPosition,
        EmergencyFlee
    }

    [Header("Referencias")]
    public Transform player;
    public Transform[] patrolPoints;
    public TacticalRiskPoint[] tacticalPoints;

    [Header("Percepción")]
    public float viewDistance = 11f;
    public float dangerDistance = 5f;
    public float criticalDistance = 2f;
    public float memoryDuration = 3f;
    public LayerMask visionMask = ~0;

    [Header("Movimiento")]
    public float patrolSpeed = 2.4f;
    public float tacticalSpeed = 4.5f;
    public float fleeSpeed = 5.8f;
    public float emergencyEscapeDistance = 8f;

    [Header("Evaluación táctica")]
    public float evaluationInterval = 0.3f;
    public float reselectThreshold = 0.15f;
    public float minSafeDistance = 3f;
    public float maxSafeDistance = 14f;
    public float maxTravelDistance = 18f;

    [Header("Cobertura")]
    public float holdPositionTime = 2.5f;

    [Header("Debug")]
    [Range(0f, 1f)] public float currentThreatLevel;
    [Range(0f, 1f)] public float selectedPointScore;
    [Range(0f, 1f)] public float selectedPointRisk;
    public string currentStateName;
    public string selectedPointName;
    public bool playerVisible;

    private NavMeshAgent agent;
    private CapturableEnemy capturableEnemy;

    private TacticalState currentState;
    private TacticalRiskPoint selectedPoint;

    private int patrolIndex;
    private float evaluationTimer;
    private float holdTimer;
    private float lastSeenPlayerTime = -999f;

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

        ChangeState(TacticalState.Patrol);
        SetNextPatrolDestination();
    }

    private void Update()
    {
        if (capturableEnemy != null && capturableEnemy.IsCaptured)
            return;

        if (GameManagerHiddenMambo.Instance != null && GameManagerHiddenMambo.Instance.GameFinished)
            return;

        UpdateThreatInformation();

        evaluationTimer -= Time.deltaTime;

        if (IsThreatActive() && evaluationTimer <= 0f)
        {
            evaluationTimer = evaluationInterval;
            EvaluateBestTacticalPosition();
        }

        switch (currentState)
        {
            case TacticalState.Patrol:
                UpdatePatrol();
                break;

            case TacticalState.MoveToSafePosition:
                UpdateMoveToSafePosition();
                break;

            case TacticalState.HoldPosition:
                UpdateHoldPosition();
                break;

            case TacticalState.EmergencyFlee:
                UpdateEmergencyFlee();
                break;
        }
    }

    private void UpdateThreatInformation()
    {
        playerVisible = CanSeePlayer();

        if (playerVisible)
            lastSeenPlayerTime = Time.time;

        currentThreatLevel = CalculateThreatLevel();
    }

    private bool IsThreatActive()
    {
        if (player == null)
            return false;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        bool recentlySawPlayer = Time.time - lastSeenPlayerTime <= memoryDuration;

        return distanceToPlayer <= dangerDistance || playerVisible || recentlySawPlayer;
    }

    private float CalculateThreatLevel()
    {
        if (player == null)
            return 0f;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        float distanceRisk = Mathf.InverseLerp(viewDistance, criticalDistance, distanceToPlayer);
        float visibilityRisk = playerVisible ? 1f : 0f;

        float timeSinceSeen = Time.time - lastSeenPlayerTime;
        float memoryRisk = Mathf.Clamp01(1f - (timeSinceSeen / memoryDuration));

        float threat =
            distanceRisk * 0.55f +
            visibilityRisk * 0.30f +
            memoryRisk * 0.15f;

        return Mathf.Clamp01(threat);
    }

    private void EvaluateBestTacticalPosition()
    {
        TacticalRiskPoint bestPoint = null;
        float bestScore = -1f;
        float bestRisk = 1f;

        if (tacticalPoints != null)
        {
            foreach (TacticalRiskPoint point in tacticalPoints)
            {
                if (point == null)
                    continue;

                if (!NavMesh.SamplePosition(point.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                    continue;

                float score = EvaluatePointScore(point, hit.position);
                float risk = 1f - score;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestRisk = risk;
                    bestPoint = point;
                }
            }
        }

        if (bestPoint == null)
        {
            SetEmergencyFleeDestination();
            return;
        }

        bool shouldChangePoint =
            selectedPoint == null ||
            bestPoint != selectedPoint && bestScore > selectedPointScore + reselectThreshold ||
            currentState == TacticalState.Patrol ||
            currentState == TacticalState.EmergencyFlee;

        if (shouldChangePoint)
        {
            selectedPoint = bestPoint;
            selectedPointScore = bestScore;
            selectedPointRisk = bestRisk;
            selectedPointName = selectedPoint.name;

            MoveToSelectedTacticalPoint();
        }
    }

    private float EvaluatePointScore(TacticalRiskPoint point, Vector3 navMeshPosition)
    {
        if (player == null)
            return 0f;

        float distanceToPlayer = Vector3.Distance(navMeshPosition, player.position);
        float distanceSafety = Mathf.InverseLerp(minSafeDistance, maxSafeDistance, distanceToPlayer);

        bool visibleFromPlayer = HasLineOfSightToPlayer(navMeshPosition);
        float visibilitySafety = visibleFromPlayer ? 0f : 1f;

        float travelDistance = Vector3.Distance(transform.position, navMeshPosition);
        float travelSafety = 1f - Mathf.InverseLerp(0f, maxTravelDistance, travelDistance);

        float coverSafety = point.isCoverPoint ? point.coverValue : point.coverValue * 0.5f;

        float score =
            distanceSafety * 0.35f +
            visibilitySafety * 0.30f +
            coverSafety * 0.25f +
            travelSafety * 0.10f;

        if (distanceToPlayer <= criticalDistance)
            score *= 0.25f;

        return Mathf.Clamp01(score);
    }

    private void MoveToSelectedTacticalPoint()
    {
        if (selectedPoint == null)
        {
            SetEmergencyFleeDestination();
            return;
        }

        agent.isStopped = false;
        agent.speed = tacticalSpeed;
        agent.SetDestination(selectedPoint.transform.position);

        ChangeState(TacticalState.MoveToSafePosition);
    }

    private void UpdatePatrol()
    {
        if (IsThreatActive())
            return;

        if (HasReachedDestination())
            SetNextPatrolDestination();
    }

    private void UpdateMoveToSafePosition()
    {
        if (player != null)
        {
            float distanceToPlayer = Vector3.Distance(transform.position, player.position);

            if (distanceToPlayer <= criticalDistance && selectedPointRisk > 0.6f)
            {
                SetEmergencyFleeDestination();
                return;
            }
        }

        if (HasReachedDestination())
        {
            StartHoldingPosition();
        }
    }

    private void StartHoldingPosition()
    {
        agent.isStopped = true;
        holdTimer = holdPositionTime;
        ChangeState(TacticalState.HoldPosition);
    }

    private void UpdateHoldPosition()
    {
        holdTimer -= Time.deltaTime;

        if (IsThreatActive() && evaluationTimer <= 0f)
        {
            evaluationTimer = evaluationInterval;
            EvaluateBestTacticalPosition();
            return;
        }

        if (holdTimer <= 0f)
        {
            selectedPoint = null;
            selectedPointName = "None";
            selectedPointScore = 0f;
            selectedPointRisk = 0f;

            agent.isStopped = false;
            ChangeState(TacticalState.Patrol);
            SetNextPatrolDestination();
        }
    }

    private void SetEmergencyFleeDestination()
    {
        if (player == null)
            return;

        Vector3 awayFromPlayer = (transform.position - player.position).normalized;
        Vector3 desiredPosition = transform.position + awayFromPlayer * emergencyEscapeDistance;

        if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, emergencyEscapeDistance, NavMesh.AllAreas))
        {
            agent.isStopped = false;
            agent.speed = fleeSpeed;
            agent.SetDestination(hit.position);

            selectedPoint = null;
            selectedPointName = "Emergency Flee";
            selectedPointScore = 0f;
            selectedPointRisk = 1f;

            ChangeState(TacticalState.EmergencyFlee);
        }
    }

    private void UpdateEmergencyFlee()
    {
        if (HasReachedDestination())
        {
            if (IsThreatActive())
            {
                EvaluateBestTacticalPosition();
            }
            else
            {
                ChangeState(TacticalState.Patrol);
                SetNextPatrolDestination();
            }
        }
    }

    private void SetNextPatrolDestination()
    {
        agent.isStopped = false;
        agent.speed = patrolSpeed;

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            Transform patrolPoint = patrolPoints[patrolIndex];

            if (patrolPoint != null)
            {
                agent.SetDestination(patrolPoint.position);
            }

            patrolIndex++;

            if (patrolIndex >= patrolPoints.Length)
                patrolIndex = 0;

            return;
        }

        if (tacticalPoints != null && tacticalPoints.Length > 0)
        {
            int randomIndex = Random.Range(0, tacticalPoints.Length);

            if (tacticalPoints[randomIndex] != null)
                agent.SetDestination(tacticalPoints[randomIndex].transform.position);
        }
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

        origin += direction * 0.3f;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, viewDistance, visionMask))
        {
            if (hit.transform == player || hit.transform.IsChildOf(player))
                return true;
        }

        return false;
    }

    private bool HasLineOfSightToPlayer(Vector3 pointPosition)
    {
        if (player == null)
            return false;

        Vector3 origin = pointPosition + Vector3.up * 0.7f;
        Vector3 target = player.position + Vector3.up * 0.7f;
        Vector3 direction = target - origin;

        float distance = direction.magnitude;

        if (distance <= 0.1f)
            return true;

        direction.Normalize();

        if (Physics.Raycast(origin, direction, out RaycastHit hit, distance + 0.2f, visionMask))
        {
            if (hit.transform == player || hit.transform.IsChildOf(player))
                return true;

            return false;
        }

        return false;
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

    private void ChangeState(TacticalState newState)
    {
        currentState = newState;
        currentStateName = currentState.ToString();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, viewDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dangerDistance);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, criticalDistance);

        if (selectedPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, selectedPoint.transform.position);
            Gizmos.DrawWireSphere(selectedPoint.transform.position, 0.6f);
        }
    }
}