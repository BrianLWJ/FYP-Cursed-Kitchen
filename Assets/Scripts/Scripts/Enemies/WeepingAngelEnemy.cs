
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;

public class WeepingAngelEnemy : EnemyBase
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
    [SerializeField] private float destinationSampleRadius = 3f;

    [Header("Patrol")]
    [SerializeField] private float patrolRadius = 10f;
    [SerializeField] private float patrolWaitTime = 2f;
    [SerializeField] private float patrolSpeed = 2f;

    [Header("Chase")]
    [SerializeField] private float chaseSpeed = 5f;
    [SerializeField] private float investigateSpeed = 3f;

    [Header("Player Vision")]
    [SerializeField] private LayerMask playerSightMask = ~0;
    [SerializeField] private bool showVisionRaycast = true;

    [Header("Player Camera Observation")]
    [SerializeField] private bool showPlayerRaycast = true;

    [Header("Gizmos")]
    [SerializeField] private bool showGizmos = true;

    public bool IsObserved { get; private set; }

    private WeepingAngelDataSO settings;
    private NavMeshAgent agent;

    private State state = State.Patrol;

    private Vector3 homePosition;
    private Vector3 patrolPoint;
    private Vector3 lastSeenPosition;
    private Vector3 alertPosition;
    private Vector3 currentDestination;

    // Camera observation debug.
    private Vector3 debugCameraOrigin;
    private Vector3 debugCameraDirection;
    private bool debugRayHitAngel;

    // Enemy vision debug.
    private Vector3 debugVisionOrigin;
    private Vector3 debugVisionDirection;
    private bool debugVisionHitPlayer;

    private float lastSeenTime = -999f;
    private float nextAttack;
    private float nextRepath;
    private float patrolWaitUntil;
    private float alertWaitUntil;

    private bool hasPatrolPoint;
    private bool hasDestination;

    private float MaxSightDistance =>
        settings != null ? settings.maxSightDistance : 80f;

    [SerializeField] private float loseSightSeconds = 5f;

    private float LoseSightSeconds => loseSightSeconds;

    private float AttackCooldown =>
        settings != null ? settings.attackCooldown : 2f;

    // ---------------- Initialization ----------------

    protected override void OnInit()
    {
        agent = GetComponent<NavMeshAgent>();

        settings = Data as WeepingAngelDataSO;

        if (settings == null)
        {
            Debug.LogWarning(
                "WeepingAngelEnemy requires WeepingAngelDataSO.",
                this
            );
        }

        homePosition = transform.position;

        if (agent != null)
        {
            agent.speed = patrolSpeed;
            agent.acceleration = 12f;
            agent.angularSpeed = 240f;
            agent.autoBraking = true;

            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType.HighQualityObstacleAvoidance;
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

        // 1. Check if any player is looking directly at the Angel.
        IsObserved = IsSeenByAnyPlayer();

        // Angel freezes while observed.
        if (IsObserved)
        {
            Freeze();
            return;
        }

        Resume();

        // 2. Shared stuck detection.
        if (CheckStuck(agent))
        {
            hasDestination = false;
            hasPatrolPoint = false;
            nextRepath = 0f;

            agent.ResetPath();
        }

        // 3. Detect visible players using enemy vision.
        PlayerLife seen = IsHostile
            ? FindVisiblePlayer()
            : null;

        if (seen != null)
        {
            state = State.Chase;

            lastSeenPosition = seen.transform.position;
            lastSeenTime = Time.time;

            hasDestination = false;
            nextRepath = 0f;

            TryAttack(seen);
        }
        else if (state == State.Chase)
        {
            // Keep chasing last known position.
            // Only leave Chase after loseSightSeconds.
            if (Time.time - lastSeenTime >= LoseSightSeconds)
            {
                state = State.Investigate;

                hasDestination = false;
                nextRepath = 0f;
            }
        }

        // 4. Informant alert.
        if (state != State.Chase &&
            state != State.Investigate &&
            IsHostile &&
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
                alertWaitUntil = 0f;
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
                Chase();
                break;

            case State.Investigate:
                Investigate();
                break;

            case State.AlertInvestigate:
                InvestigateAlert();
                break;
        }
    }

    // ---------------- Freeze ----------------

    private void Freeze()
    {
        if (agent == null || !agent.enabled)
            return;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;

        // Don't reset the path.
        // Preserve the current destination so the Angel
        // can continue its previous behaviour when unobserved.
    }

    private void Resume()
    {
        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh)
        {
            agent.isStopped = false;
        }
    }

    // ---------------- Patrol ----------------

    private void Patrol()
    {
        agent.speed = patrolSpeed;

        if (Time.time < patrolWaitUntil)
        {
            Freeze();
            return;
        }

        Resume();

        bool arrived =
            hasPatrolPoint &&
            !agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f;

        if (arrived)
        {
            hasPatrolPoint = false;
            hasDestination = false;

            patrolWaitUntil =
                Time.time + patrolWaitTime;

            Freeze();
            return;
        }

        if (!hasPatrolPoint)
            FindPatrolPoint();
    }

    private void FindPatrolPoint()
    {
        for (int i = 0; i < 15; i++)
        {
            Vector3 candidate =
                homePosition +
                Random.insideUnitSphere * patrolRadius;

            candidate.y = homePosition.y;

            if (!NavMesh.SamplePosition(
                candidate,
                out NavMeshHit hit,
                destinationSampleRadius,
                agent.areaMask))
                continue;

            NavMeshPath path = new NavMeshPath();

            if (agent.CalculatePath(hit.position, path) &&
                path.status == NavMeshPathStatus.PathComplete)
            {
                patrolPoint = hit.position;
                hasPatrolPoint = true;

                SetDestination(hit.position);
                return;
            }
        }
    }

    // ---------------- Chase ----------------

    private void Chase()
    {
        agent.speed = chaseSpeed;

        Resume();

        GoTo(lastSeenPosition);

    }

    // ---------------- Player Investigation ----------------

    private void Investigate()
    {
        agent.speed = investigateSpeed;

        Resume();

        if (!hasDestination)
        {
            if (!SetDestination(lastSeenPosition))
            {
                state = State.Patrol;
                return;
            }
        }

        if (!agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            hasDestination = false;
            hasPatrolPoint = false;

            state = State.Patrol;

            patrolWaitUntil = Time.time + patrolWaitTime;
        }
    }

    // ---------------- Informant Investigation ----------------

    private void InvestigateAlert()
    {
        agent.speed = investigateSpeed;

        if (Time.time < alertWaitUntil)
        {
            Freeze();
            return;
        }

        Resume();

        if (!hasDestination)
        {
            if (!SetDestination(alertPosition))
            {
                state = State.Patrol;
                return;
            }
        }

        if (!agent.pathPending &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            hasDestination = false;

            state = State.Patrol;

            patrolWaitUntil =
                Time.time + patrolWaitTime;
        }
    }

    // ---------------- Destination ----------------

    private void GoTo(Vector3 position)
    {
        if (Time.time < nextRepath)
            return;

        nextRepath = Time.time + repathInterval;

        if (hasDestination &&
            Vector3.Distance(currentDestination, position) < 0.5f)
            return;

        SetDestination(position);
    }

    private bool SetDestination(Vector3 position)
    {
        if (!NavMesh.SamplePosition(
            position,
            out NavMeshHit hit,
            destinationSampleRadius,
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

    // ---------------- Attack ----------------

    private void TryAttack(PlayerLife player)
    {
        if (player == null || player.IsDead)
            return;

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

    // ---------------- Enemy Vision Raycast ----------------

    private PlayerLife FindVisiblePlayer()
    {
        PlayerLife best = null;
        float bestDistance = float.MaxValue;

        Vector3 eye = transform.position + Vector3.up * 1.5f;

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

            debugVisionOrigin = eye;
            debugVisionDirection = toTarget.normalized;
            debugVisionHitPlayer = false;

            if (Physics.Raycast(
                eye,
                toTarget.normalized,
                out RaycastHit hit,
                distance,
                playerSightMask,
                QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(player.transform))
                    continue;
            }

            debugVisionHitPlayer = true;

            bestDistance = distance;
            best = player;
        }

        return best;
    }

    // ---------------- Player Camera Observation ----------------


    private bool IsSeenByAnyPlayer()
    {
        debugRayHitAngel = false;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
            return false;

        foreach (FollowPlayer follow in FindObjectsByType<FollowPlayer>(
            FindObjectsSortMode.None))
        {
            if (follow == null || !follow.isActiveAndEnabled)
                continue;

            Camera playerCamera = follow.PlayerCamera;

            if (playerCamera == null ||
                !playerCamera.isActiveAndEnabled)
                continue;

            foreach (Renderer rend in renderers)
            {
                if (rend == null || !rend.enabled)
                    continue;

                Bounds bounds = rend.bounds;

                // Check the center and corners of the renderer.
                Vector3[] points =
                {
                bounds.center,

                bounds.min,
                bounds.max,

                new Vector3(bounds.min.x, bounds.min.y, bounds.max.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.min.z),
                new Vector3(bounds.max.x, bounds.max.y, bounds.min.z),
                new Vector3(bounds.min.x, bounds.max.y, bounds.max.z),
                new Vector3(bounds.max.x, bounds.min.y, bounds.max.z)
            };

                foreach (Vector3 point in points)
                {
                    Vector3 viewport =
                        playerCamera.WorldToViewportPoint(point);

                    // Point must be in front of the camera
                    // and inside the screen.
                    if (viewport.z <= 0f ||
                        viewport.x < 0f || viewport.x > 1f ||
                        viewport.y < 0f || viewport.y > 1f)
                        continue;

                    Vector3 direction =
                        point - playerCamera.transform.position;

                    float distance = direction.magnitude;

                    if (distance > MaxSightDistance)
                        continue;

                    Ray ray = new Ray(
                        playerCamera.transform.position,
                        direction.normalized
                    );

                    debugCameraOrigin = ray.origin;
                    debugCameraDirection = ray.direction;

                    // The first object hit must belong to this Angel.
                    if (Physics.Raycast(
                        ray,
                        out RaycastHit hit,
                        distance + 0.1f,
                        playerSightMask,
                        QueryTriggerInteraction.Ignore))
                    {
                        WeepingAngelEnemy hitAngel =
                            hit.collider.GetComponentInParent<WeepingAngelEnemy>();

                        if (hitAngel == this)
                        {
                            debugRayHitAngel = true;
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }


    // ---------------- Gizmos ----------------

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying)
            return;

        if (showPlayerRaycast)
        {
            Gizmos.color = debugRayHitAngel
                ? Color.green
                : Color.red;

            Gizmos.DrawRay(
                debugCameraOrigin,
                debugCameraDirection * MaxSightDistance
            );
        }

        if (showVisionRaycast)
        {
            Gizmos.color = debugVisionHitPlayer
                ? Color.green
                : Color.yellow;

            Gizmos.DrawRay(
                debugVisionOrigin,
                debugVisionDirection * DetectionRange
            );
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos)
            return;

        Vector3 origin = transform.position;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, DetectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            origin,
            Data != null ? Data.catchDistance : 1f
        );

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(
            Application.isPlaying ? homePosition : origin,
            patrolRadius
        );

        if (Application.isPlaying)
        {
            Gizmos.color = state == State.Chase
                ? Color.red
                : state == State.Investigate
                    ? Color.yellow
                    : state == State.AlertInvestigate
                        ? Color.magenta
                        : Color.green;

            Vector3 destination =
                state == State.Chase || state == State.Investigate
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
}
