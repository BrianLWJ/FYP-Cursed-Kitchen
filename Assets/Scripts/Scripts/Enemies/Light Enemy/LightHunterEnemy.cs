
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;

public class LightHunterEnemy : EnemyBase
{
    private enum State
    {
        Patrol,
        Chase,
        Investigate,
        AlertInvestigate
    }

    [Header("Patrol")]
    [SerializeField] private float patrolRadius = 12f;
    [SerializeField] private float patrolSpeed = 1.5f;
    [SerializeField] private float patrolWaitTime = 2f;
    [SerializeField] private float patrolSampleRadius = 3f;

    [Header("Movement")]
    [SerializeField] private float repathInterval = 0.25f;
    [SerializeField] private float investigateSpeed = 3f;

    [Header("Informant Alert")]
    [SerializeField] private float alertInvestigationWait = 3f;

    [Header("Gizmos")]
    [SerializeField] private bool showGizmos = true;

    private LightHunterDataSO settings;
    private NavMeshAgent agent;

    private State state = State.Patrol;

    private PlayerLife huntedPlayer;

    private Vector3 homePosition;
    private Vector3 lastLightPosition;
    private Vector3 alertPosition;
    private Vector3 currentDestination;
    private Vector3 patrolPoint;

    private float lastLightSeen = -999f;
    private float nextAttack;
    private float nextRepath;
    private float waitUntil;

    private bool hasPatrolDestination;
    private bool hasDestination;

    // ---------------- Settings ----------------

    private float LightRange =>
        settings != null
            ? settings.lightDetectionRange
            : 25f;

    private float LoseTargetTime =>
        settings != null
            ? settings.loseTargetTime
            : 5f;

    private float AttackCooldown =>
        settings != null
            ? settings.attackCooldown
            : 2f;

    // ---------------- Initialization ----------------

    protected override void OnInit()
    {
        settings = Data as LightHunterDataSO;
        agent = GetComponent<NavMeshAgent>();

        homePosition = transform.position;

        if (agent != null)
        {
            agent.speed = patrolSpeed;
            agent.acceleration = 10f;
            agent.angularSpeed = 240f;
            agent.autoBraking = true;

            agent.isStopped = false;

            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }

        if (settings == null)
        {
            Debug.LogWarning(
                "LightHunter requires LightHunterDataSO.",
                this
            );
        }
    }

    // ---------------- Main Behaviour ----------------

    protected override void Tick()
    {
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            return;

        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
            return;

        if (!IsHostile)
        {
            huntedPlayer = null;
            state = State.Patrol;
            hasDestination = false;
            hasPatrolDestination = false;

            StopMovement();
            return;
        }

        // 1. Shared stuck detection.
        if (CheckStuck(agent))
        {
            agent.ResetPath();

            hasDestination = false;
            hasPatrolDestination = false;

            nextRepath = 0f;

            if (state == State.Patrol)
                waitUntil = 0f;
        }

        // 2. Detect flashlight illumination.
        if (PlayerFlashlight.TryGetIlluminatingPlayer(
            transform,
            out PlayerLife illuminatedPlayer))
        {
            if (illuminatedPlayer != null &&
                !illuminatedPlayer.IsDead)
            {
                float distance = Vector3.Distance(
                    transform.position,
                    illuminatedPlayer.transform.position
                );

                if (distance <= LightRange)
                {
                    // Refresh persistent chase target.
                    huntedPlayer = illuminatedPlayer;

                    lastLightPosition =
                        illuminatedPlayer.transform.position;

                    lastLightSeen = Time.time;

                    state = State.Chase;

                    hasDestination = false;
                    hasPatrolDestination = false;

                    nextRepath = 0f;
                }
            }
        }

        // 3. Persistent flashlight chase.
        if (state == State.Chase)
        {
            if (huntedPlayer != null &&
                !huntedPlayer.IsDead &&
                Time.time - lastLightSeen <= LoseTargetTime)
            {
                // Update position only while illuminated.
                // Otherwise retain the last known position.
                Chase(lastLightPosition);

                float distance = Vector3.Distance(
                    transform.position,
                    huntedPlayer.transform.position
                );

                if (distance <= Data.catchDistance &&
                    Time.time >= nextAttack)
                {
                    nextAttack = Time.time + AttackCooldown;

                    huntedPlayer.Kill(Data.displayName);
                }

                return;
            }

            // Target lost or dead.
            huntedPlayer = null;

            state = State.Investigate;

            hasDestination = false;
            nextRepath = 0f;
        }

        // 4. Informant alert.
        if (state != State.Investigate &&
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
                waitUntil = 0f;
                nextRepath = 0f;
            }
        }

        // 5. Execute current behaviour.
        switch (state)
        {
            case State.Patrol:
                Patrol();
                break;

            case State.Chase:
                Chase(lastLightPosition);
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
            hasPatrolDestination &&
            !agent.pathPending &&
            agent.hasPath &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f;

        if (arrived)
        {
            hasPatrolDestination = false;
            hasDestination = false;

            agent.ResetPath();

            waitUntil = Time.time + patrolWaitTime;
            return;
        }

        if (!hasPatrolDestination)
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

                hasPatrolDestination = true;
                hasDestination = true;

                currentDestination = hit.position;

                return;
            }
        }
    }

    // ---------------- Persistent Chase ----------------

    private void Chase(Vector3 position)
    {
        agent.speed = MoveSpeed;

        agent.isStopped = false;

        if (Time.time < nextRepath)
            return;

        nextRepath = Time.time + repathInterval;

        // Avoid unnecessary path recalculation.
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
            if (!SetDestination(lastLightPosition))
            {
                ReturnToPatrol();
                return;
            }
        }

        if (!agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            ReturnToPatrol();
        }
    }

    // ---------------- Informant Investigation ----------------

    private void InvestigateAlert()
    {
        agent.speed =
            MoveSpeed * InformantAlertSpeedMultiplier;

        if (Time.time < waitUntil)
        {
            StopMovement();
            return;
        }

        agent.isStopped = false;

        if (!hasDestination)
        {
            if (!SetDestination(alertPosition))
            {
                ReturnToPatrol();
                return;
            }
        }

        if (!agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            hasDestination = false;

            state = State.Patrol;

            waitUntil =
                Time.time + alertInvestigationWait;
        }
    }

    // ---------------- Destination ----------------

    private bool SetDestination(Vector3 position)
    {
        if (!NavMesh.SamplePosition(
            position,
            out NavMeshHit hit,
            patrolSampleRadius,
            agent.areaMask))
        {
            return false;
        }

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
        hasPatrolDestination = false;

        waitUntil = Time.time + patrolWaitTime;

        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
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
        Gizmos.DrawWireSphere(origin, LightRange);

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
            state == State.Chase || state == State.Investigate
                ? lastLightPosition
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
