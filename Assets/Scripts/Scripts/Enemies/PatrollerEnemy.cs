
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;

public class PatrollerEnemy : EnemyBase
{
    private enum State
    {
        Patrol,
        Chase,
        Investigate,
        AlertInvestigate
    }

    [Header("Movement")]
    [SerializeField] private float repathInterval = 0.25f;
    [SerializeField] private float sampleRadius = 3f;

    [Header("Informant Alert")]
    [SerializeField] private float alertInvestigationWait = 3f;

    [Header("Gizmos")]
    [SerializeField] private bool showGizmos = true;

    private PatrollerDataSO settings;
    private NavMeshAgent agent;

    private State state = State.Patrol;

    private Vector3 home;
    private Vector3 lastSeenPosition;
    private Vector3 alertPosition;
    private Vector3 currentDestination;

    private float lastSeenTime = -999f;
    private float waitUntil;
    private float nextAttack;
    private float nextRepath;

    private bool hasDestination;

    // ---------------- Settings ----------------

    private float PatrolSpeedMultiplier =>
        settings != null ? settings.patrolSpeedMultiplier : 0.5f;

    private float LoseSightSeconds =>
        settings != null ? settings.loseSightSeconds : 5f;

    private float AttackCooldown =>
        settings != null ? settings.attackCooldown : 2f;

    private float PatrolRadius =>
        settings != null ? settings.patrolRadius : 25f;

    private float WaitMin =>
        settings != null ? settings.waitMin : 1.5f;

    private float WaitMax =>
        settings != null ? settings.waitMax : 4f;

    private float HearingRange =>
        settings != null ? settings.hearingRange : 4f;

    private float SightHalfAngle =>
        settings != null ? settings.sightHalfAngle : 55f;

    private float EyeHeight =>
        settings != null ? settings.eyeHeight : 1.5f;

    private LayerMask ObstructionMask =>
        settings != null ? settings.obstructionMask : ~0;

    // ---------------- Initialization ----------------

    protected override void OnInit()
    {
        agent = GetComponent<NavMeshAgent>();

        settings = Data as PatrollerDataSO;

        if (settings == null)
        {
            Debug.LogWarning(
                "PatrollerEnemy requires PatrollerDataSO.",
                this
            );
        }

        home = transform.position;

        if (agent != null)
        {
            agent.acceleration = 10f;
            agent.angularSpeed = 240f;
            agent.autoBraking = true;

            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }

        SetSpeed(MoveSpeed * PatrolSpeedMultiplier);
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

        // Shared stuck detection and recovery.
        if (CheckStuck(agent))
        {
            hasDestination = false;
            nextRepath = 0f;

            if (state == State.Patrol)
                waitUntil = 0f;
        }

        // 1. Player detection always has priority.

        PlayerLife seen = IsHostile
            ? FindVisiblePlayer()
            : null;

        if (seen != null)
        {
            // Player is currently visible.
            state = State.Chase;

            lastSeenPosition = seen.transform.position;
            lastSeenTime = Time.time;

            hasDestination = false;
            nextRepath = 0f;

            TryAttack(seen);
        }
        else if (state == State.Chase)
        {
            // Player is no longer visible.
            // Keep chasing the last known position.

            if (Time.time - lastSeenTime >= LoseSightSeconds)
            {
                state = State.Investigate;

                hasDestination = false;
                nextRepath = 0f;
            }
        }

        // 2. Check shared Informant alert.

        if (state != State.Chase &&
            HasInformantAlert)
        {
            Vector3 newAlertPosition = InformantAlertPosition;

            bool newPosition =
                Vector3.Distance(
                    alertPosition,
                    newAlertPosition
                ) > 1f;

            if (state != State.AlertInvestigate ||
                newPosition)
            {
                alertPosition = newAlertPosition;

                state = State.AlertInvestigate;

                hasDestination = false;
                waitUntil = 0f;
                nextRepath = 0f;
            }
        }

        // 3. Behaviour.

        switch (state)
        {
            case State.Patrol:
                Patrol();
                break;

            case State.Chase:
                SetSpeed(MoveSpeed);
                GoTo(lastSeenPosition);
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
        SetSpeed(MoveSpeed * PatrolSpeedMultiplier);

        if (Time.time < waitUntil)
        {
            agent.isStopped = true;
            return;
        }

        agent.isStopped = false;

        bool arrived =
            hasDestination &&
            !agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f;

        if (arrived)
        {
            hasDestination = false;

            waitUntil = Time.time + Random.Range(
                WaitMin,
                Mathf.Max(WaitMin, WaitMax)
            );

            agent.isStopped = true;
            return;
        }

        if (!hasDestination &&
            TryRandomPoint(out Vector3 point))
        {
            SetDestination(point);
        }
    }

    private bool TryRandomPoint(out Vector3 point)
    {
        for (int i = 0; i < 15; i++)
        {
            Vector3 candidate =
                home + Random.insideUnitSphere * PatrolRadius;

            candidate.y = home.y;

            if (NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                sampleRadius,
                agent.areaMask))
            {
                NavMeshPath path = new NavMeshPath();

                if (agent.CalculatePath(hit.position, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    point = hit.position;
                    return true;
                }
            }
        }

        point = home;
        return false;
    }

    // ---------------- Chase ----------------

    private void GoTo(Vector3 position)
    {
        agent.isStopped = false;

        if (Time.time < nextRepath)
            return;

        nextRepath = Time.time + repathInterval;

        // Avoid recalculating the same destination.
        if (hasDestination &&
            Vector3.Distance(currentDestination, position) < 0.5f)
            return;

        if (SetDestination(position))
        {
            currentDestination = position;
        }
    }

    // ---------------- Player Investigation ----------------

    private void Investigate()
    {
        SetSpeed(MoveSpeed * 0.8f);

        if (!hasDestination)
        {
            if (SetDestination(lastSeenPosition))
            {
                hasDestination = true;
            }
            else
            {
                state = State.Patrol;
                return;
            }
        }

        if (hasDestination &&
            !agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            state = State.Patrol;

            hasDestination = false;

            waitUntil = Time.time + 1f;
        }
    }

    // ---------------- Informant Investigation ----------------

    private void InvestigateAlert()
    {
        SetSpeed(MoveSpeed * 0.8f);

        if (Time.time < waitUntil)
        {
            agent.isStopped = true;
            return;
        }

        if (!hasDestination)
        {
            if (SetDestination(alertPosition))
            {
                hasDestination = true;
            }
            else
            {
                state = State.Patrol;
                return;
            }
        }

        agent.isStopped = false;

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
            sampleRadius,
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

        hasDestination = true;
        currentDestination = hit.position;

        return true;
    }

    // ---------------- Attack ----------------

    private void TryAttack(PlayerLife player)
    {
        float distance = Vector3.Distance(
            transform.position,
            player.transform.position
        );

        if (distance > Data.catchDistance ||
            Time.time < nextAttack)
            return;

        nextAttack = Time.time + AttackCooldown;

        player.Kill(Data.displayName);
    }

    private void SetSpeed(float speed)
    {
        if (agent != null)
            agent.speed = speed;
    }

    // ---------------- Senses ----------------

    private PlayerLife FindVisiblePlayer()
    {
        PlayerLife best = null;
        float bestDistance = float.MaxValue;

        Vector3 eye =
            transform.position + Vector3.up * EyeHeight;

        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player == null || player.IsDead)
                continue;

            Vector3 target = player.FocusPosition;
            Vector3 toTarget = target - eye;

            float distance = toTarget.magnitude;

            if (distance > DetectionRange ||
                distance >= bestDistance)
                continue;

            // Hearing bypasses the field-of-view angle.
            bool heard = distance <= HearingRange;

            if (!heard)
            {
                Vector3 flatForward = transform.forward;
                flatForward.y = 0f;

                Vector3 flatTo = toTarget;
                flatTo.y = 0f;

                if (Vector3.Angle(
                    flatForward,
                    flatTo
                ) > SightHalfAngle)
                    continue;
            }

            // Raycast vision.
            if (Physics.Raycast(
                eye,
                toTarget.normalized,
                out RaycastHit hit,
                distance,
                ObstructionMask,
                QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(player.transform))
                    continue;
            }

            bestDistance = distance;
            best = player;
        }

        return best;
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
            Application.isPlaying ? home : origin,
            PatrolRadius
        );

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            origin,
            Data != null ? Data.catchDistance : 1f
        );

        Vector3 left = Quaternion.Euler(
            0f, -SightHalfAngle, 0f
        ) * transform.forward;

        Vector3 right = Quaternion.Euler(
            0f, SightHalfAngle, 0f
        ) * transform.forward;

        Gizmos.color = Color.cyan;

        Gizmos.DrawRay(
            origin + Vector3.up * EyeHeight,
            left * DetectionRange
        );

        Gizmos.DrawRay(
            origin + Vector3.up * EyeHeight,
            right * DetectionRange
        );

        Gizmos.DrawRay(
            origin + Vector3.up * EyeHeight,
            transform.forward * DetectionRange
        );

        if (Application.isPlaying)
        {
            Gizmos.color = state == State.Chase
                ? Color.red
                : state == State.AlertInvestigate
                    ? Color.magenta
                    : state == State.Investigate
                        ? Color.yellow
                        : Color.green;

            Vector3 destination =
                state == State.AlertInvestigate
                    ? alertPosition
                    : lastSeenPosition;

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
}
