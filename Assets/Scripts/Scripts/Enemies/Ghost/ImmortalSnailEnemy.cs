
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;

public class ImmortalSnailEnemy : EnemyBase
{
    private enum State
    {
        Patrol,
        Chase,
        Investigate,
        AlertInvestigate
    }

    [Header("Patrol")]
    [SerializeField] private float patrolRadius = 15f;
    [SerializeField] private float patrolSpeed = 0.4f;
    [SerializeField] private float patrolWaitTime = 2f;
    [SerializeField] private float patrolSampleRadius = 3f;

    [Header("Movement")]
    [SerializeField] private float repathInterval = 0.5f;
    [SerializeField] private float destinationSampleRadius = 3f;
    [SerializeField] private float chaseSpeed = 0.6f;
    [SerializeField] private float investigateSpeed = 0.5f;

    [Header("Recovery")]
    [SerializeField] private float recoveryDistance = 3f;

    [Header("Gizmos")]
    [SerializeField] private bool showGizmos = true;

    private ImmortalSnailDataSO settings;
    private NavMeshAgent agent;

    private State state = State.Patrol;

    private Vector3 homePosition;
    private Vector3 alertPosition;
    private Vector3 lastSeenPosition;
    private Vector3 currentDestination;
    private Vector3 patrolPoint;

    private float lastSeenTime = -999f;
    private float nextAttack;
    private float nextRepath;
    private float waitUntil;

    private bool hasDestination;

    // ---------------- Settings ----------------

    private float DetectionRange =>
        settings != null
            ? settings.ghostDetectionRange
            : 100f;

    private float GhostSpeed => chaseSpeed;

    private float StoppingDistance =>
        settings != null
            ? settings.stoppingDistance
            : 1f;

    private float AttackCooldown =>
        settings != null
            ? settings.attackCooldown
            : 3f;

    private float LoseSightSeconds =>
        settings != null
            ? settings.loseSightSeconds
            : 5f;

    // ---------------- Initialization ----------------

    protected override void OnInit()
    {
        settings = Data as ImmortalSnailDataSO;
        agent = GetComponent<NavMeshAgent>();

        homePosition = transform.position;

        if (settings == null)
        {
            Debug.LogWarning(
                "ImmortalSnail requires ImmortalSnailDataSO.",
                this
            );
        }

        if (agent == null)
        {
            Debug.LogError(
                "ImmortalSnail requires a NavMeshAgent.",
                this
            );
            return;
        }

        agent.enabled = true;

        agent.obstacleAvoidanceType =
            ObstacleAvoidanceType.NoObstacleAvoidance;

        agent.autoBraking = true;
        agent.updateRotation = true;
        agent.acceleration = 4f;
        agent.angularSpeed = 180f;

        agent.speed = patrolSpeed;
        agent.stoppingDistance = StoppingDistance;

        if (!agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(
                transform.position,
                out NavMeshHit hit,
                5f,
                agent.areaMask))
            {
                agent.Warp(hit.position);
            }
        }

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
            FindPatrolPoint();
        }
    }

    // ---------------- Main Behaviour ----------------

    protected override void Tick()
    {
        if (PhotonNetwork.InRoom &&
            !PhotonNetwork.IsMasterClient)
            return;

        if (!IsHostile ||
            agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
            return;

        // Stuck detection.
        if (CheckStuck(agent))
        {
            agent.ResetPath();

            hasDestination = false;
            nextRepath = 0f;

            if (state == State.Patrol)
                waitUntil = 0f;
        }

        // 1. Detect player.
        PlayerLife seen = Target;

        if (seen != null && !seen.IsDead)
        {
            float distance = Vector3.Distance(
                transform.position,
                seen.transform.position
            );

            if (distance <= DetectionRange)
            {
                state = State.Chase;

                lastSeenPosition = seen.transform.position;
                lastSeenTime = Time.time;

                nextRepath = 0f;

                TryAttack(seen, distance);
            }
        }

        // 2. Persistent chase.
        if (state == State.Chase)
        {
            if (Time.time - lastSeenTime < LoseSightSeconds)
            {
                Chase(lastSeenPosition);
                return;
            }

            state = State.Investigate;

            hasDestination = false;
            nextRepath = 0f;
        }

        // 3. Informant alert.
        if (state != State.Chase &&
            state != State.Investigate &&
            HasInformantAlert)
        {
            bool newAlert =
                state != State.AlertInvestigate ||
                Vector3.Distance(
                    alertPosition,
                    InformantAlertPosition
                ) > 1f;

            if (newAlert)
            {
                alertPosition = InformantAlertPosition;

                state = State.AlertInvestigate;

                hasDestination = false;
                nextRepath = 0f;
                waitUntil = 0f;
            }
        }

        // 4. Behaviour.
        switch (state)
        {
            case State.Patrol:
                Patrol();
                break;

            case State.Chase:
                Chase(lastSeenPosition);
                break;

            case State.Investigate:
                Investigate();
                break;

            case State.AlertInvestigate:
                InvestigateAlert();
                break;
        }
    }

    // ---------------- Patrol ----------------

    private void Patrol()
    {
        agent.speed = patrolSpeed;

        if (Time.time < waitUntil)
        {
            StopMovement();
            return;
        }

        agent.isStopped = false;

        bool arrived =
            hasDestination &&
            !agent.pathPending &&
            agent.hasPath &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f;

        if (arrived)
        {
            hasDestination = false;

            agent.ResetPath();

            waitUntil = Time.time + patrolWaitTime;
            return;
        }

        if (!hasDestination)
            FindPatrolPoint();
    }

    private void FindPatrolPoint()
    {
        for (int i = 0; i < 20; i++)
        {
            Vector3 candidate =
                homePosition +
                Random.insideUnitSphere * patrolRadius;

            candidate.y = homePosition.y;

            if (!NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                patrolSampleRadius,
                agent.areaMask))
                continue;

            NavMeshPath path = new NavMeshPath();

            if (agent.CalculatePath(hit.position, path) &&
                path.status == NavMeshPathStatus.PathComplete)
            {
                patrolPoint = hit.position;

                agent.isStopped = false;
                agent.SetPath(path);

                currentDestination = hit.position;
                hasDestination = true;

                return;
            }
        }
    }

    // ---------------- Chase ----------------

    private void Chase(Vector3 position)
    {
        agent.speed = chaseSpeed;
        agent.isStopped = false;

        if (Time.time < nextRepath)
            return;

        nextRepath = Time.time + repathInterval;

        if (hasDestination &&
            Vector3.Distance(
                currentDestination,
                position
            ) < 0.5f)
            return;

        SetDestination(position);
    }

    // ---------------- Investigation ----------------

    private void Investigate()
    {
        agent.speed = investigateSpeed;
        agent.isStopped = false;

        if (!hasDestination)
        {
            if (!SetDestination(lastSeenPosition))
            {
                ReturnToPatrol();
                return;
            }
        }

        if (!agent.pathPending &&
            agent.hasPath &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            ReturnToPatrol();
        }
    }

    // ---------------- Informant Investigation ----------------

    private void InvestigateAlert()
    {
        agent.speed = investigateSpeed *
                      InformantAlertSpeedMultiplier;

        if (Time.time < waitUntil)
        {
            StopMovement();
            return;
        }

        agent.isStopped = false;

        bool arrived =
            hasDestination &&
            !agent.pathPending &&
            agent.hasPath &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f;

        if (arrived)
        {
            agent.ResetPath();

            hasDestination = false;

            waitUntil =
                Time.time + InformantAlertWait;

            return;
        }

        if (!hasDestination ||
            Time.time >= nextRepath)
        {
            nextRepath = Time.time + repathInterval;
            SetDestination(alertPosition);
        }
    }

    // ---------------- Destination ----------------

    private bool SetDestination(Vector3 position)
    {
        if (!NavMesh.SamplePosition(
            position,
            out NavMeshHit hit,
            destinationSampleRadius,
            agent.areaMask))
            return false;

        NavMeshPath path = new NavMeshPath();

        if (!agent.CalculatePath(hit.position, path))
            return false;

        if (path.status != NavMeshPathStatus.PathComplete)
            return false;

        agent.isStopped = false;
        agent.SetPath(path);

        currentDestination = hit.position;
        hasDestination = true;

        return true;
    }

    // ---------------- Return To Patrol ----------------

    private void ReturnToPatrol()
    {
        state = State.Patrol;

        hasDestination = false;

        waitUntil = Time.time + patrolWaitTime;

        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
    }

    // ---------------- Attack ----------------

    private void TryAttack(PlayerLife player, float distance)
    {
        if (distance > Data.catchDistance ||
            Time.time < nextAttack)
            return;

        nextAttack = Time.time + AttackCooldown;

        player.Kill(Data.displayName);
    }

    // ---------------- Stop ----------------

    private void StopMovement()
    {
        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    // ---------------- Gizmos ----------------

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos)
            return;

        Vector3 origin = transform.position;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, DetectionRange);

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(
            Application.isPlaying ? homePosition : origin,
            patrolRadius
        );

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            origin,
            Data != null ? Data.catchDistance : 1f
        );

        if (!Application.isPlaying)
            return;

        Gizmos.color = state == State.Chase
            ? Color.red
            : state == State.Investigate
                ? Color.yellow
                : state == State.AlertInvestigate
                    ? Color.magenta
                    : Color.green;

        Vector3 destination =
            state == State.Chase ||
            state == State.Investigate
                ? lastSeenPosition
                : state == State.AlertInvestigate
                    ? alertPosition
                    : patrolPoint;

        Gizmos.DrawLine(origin, destination);
        Gizmos.DrawSphere(destination, 0.3f);

        if (agent != null &&
            agent.enabled &&
            agent.hasPath)
        {
            Gizmos.color = Color.magenta;

            Vector3[] corners = agent.path.corners;

            for (int i = 0; i < corners.Length - 1; i++)
            {
                Gizmos.DrawLine(
                    corners[i],
                    corners[i + 1]
                );
            }
        }
    }
}
