using UnityEngine;
using UnityEngine.AI;
using Panda;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(CapturableEnemy))]
public class EnemyBTPrey : MonoBehaviour
{
    [Header("Referencias")]
    public Transform player;
    public Transform[] patrolPoints;
    public Transform[] hidePoints;

    [Header("Percepción")]
    public float viewDistance = 8f;
    public float veryCloseDistance = 3f;
    public LayerMask visionMask = ~0;

    [Header("Movimiento")]
    public float patrolSpeed = 2.5f;
    public float runSpeed = 5f;
    public float escapeDistance = 6f;

    [Header("Ocultamiento")]
    public float hideDuration = 2.5f;

    private NavMeshAgent agent;
    private CapturableEnemy capturableEnemy;

    private int patrolIndex;
    private Transform currentHidePoint;
    private Vector3 currentDestination;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        capturableEnemy = GetComponent<CapturableEnemy>();
    }

    private void Start()
    {
        patrolIndex = 0;

        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                player = playerObject.transform;
        }
    }

    [Task]
    public bool IsCaptured()
    {
        return capturableEnemy != null && capturableEnemy.IsCaptured;
    }

    [Task]
    public bool IsPlayerVeryClose()
    {
        if (player == null)
            return false;

        float distance = Vector3.Distance(transform.position, player.position);
        return distance <= veryCloseDistance;
    }

    [Task]
    public bool CanSeePlayer()
    {
        if (player == null)
            return false;

        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > viewDistance)
            return false;

        Vector3 origin = transform.position + Vector3.up * 0.7f;
        Vector3 target = player.position + Vector3.up * 0.7f;
        Vector3 direction = (target - origin).normalized;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, viewDistance, visionMask))
        {
            if (hit.transform == player || hit.transform.IsChildOf(player))
                return true;
        }

        return false;
    }

    [Task]
    public bool FindNearestHidePoint()
    {
        if (hidePoints == null || hidePoints.Length == 0)
            return false;

        Transform nearestPoint = null;
        float nearestDistance = Mathf.Infinity;

        foreach (Transform hidePoint in hidePoints)
        {
            if (hidePoint == null)
                continue;

            float distance = Vector3.Distance(transform.position, hidePoint.position);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestPoint = hidePoint;
            }
        }

        currentHidePoint = nearestPoint;
        return currentHidePoint != null;
    }

    [Task]
    public void MoveToHidePoint()
    {
        if (currentHidePoint == null)
        {
            ThisTask.Fail();
            return;
        }

        if (ThisTask.isStarting)
        {
            agent.isStopped = false;
            agent.speed = runSpeed;
            agent.SetDestination(currentHidePoint.position);
        }

        if (HasReachedDestination())
        {
            ThisTask.Succeed();
        }
    }

    [Task]
    public void Hide(float seconds)
    {
        if (ThisTask.isStarting)
        {
            agent.isStopped = true;
            ThisTask.data = Time.time;
        }

        float startTime = (float)ThisTask.data;
        float elapsedTime = Time.time - startTime;

        if (elapsedTime >= seconds)
        {
            agent.isStopped = false;
            ThisTask.Succeed();
        }
    }

    [Task]
    public bool SetEscapeDestination()
    {
        if (player == null)
            return false;

        agent.speed = runSpeed;

        Vector3 directionAwayFromPlayer = (transform.position - player.position).normalized;
        Vector3 desiredPosition = transform.position + directionAwayFromPlayer * escapeDistance;

        if (NavMesh.SamplePosition(desiredPosition, out NavMeshHit hit, escapeDistance, NavMesh.AllAreas))
        {
            currentDestination = hit.position;
            agent.isStopped = false;
            agent.SetDestination(currentDestination);
            return true;
        }

        return false;
    }

    [Task]
    public bool SetNextPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
            return false;

        Transform patrolPoint = patrolPoints[patrolIndex];

        if (patrolPoint == null)
            return false;

        agent.speed = patrolSpeed;
        agent.isStopped = false;

        currentDestination = patrolPoint.position;
        agent.SetDestination(currentDestination);

        patrolIndex++;

        if (patrolIndex >= patrolPoints.Length)
            patrolIndex = 0;

        return true;
    }

    [Task]
    public void MoveToDestination()
    {
        if (IsPlayerVeryClose())
        {
            if (agent != null && agent.enabled)
            {
                agent.ResetPath();
            }

            ThisTask.Fail();
            return;
        }

        if (HasReachedDestination())
        {
            ThisTask.Succeed();
        }
    }

    [Task]
    public bool StopMovement()
    {
        if (agent != null && agent.enabled)
        {
            agent.isStopped = true;
        }

        return true;
    }

    private bool HasReachedDestination()
    {
        if (agent.pathPending)
            return false;

        if (agent.remainingDistance > agent.stoppingDistance)
            return false;

        if (agent.hasPath && agent.velocity.sqrMagnitude > 0.01f)
            return false;

        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, viewDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, veryCloseDistance);
    }
}