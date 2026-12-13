
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;
using System.Collections;

public class InformantEnemy : EnemyBase
{
    [Header("Vision")]
    [SerializeField] private float eyeHeight = 1.5f;
    [SerializeField] private float fieldOfView = 90f;

    [Header("Explosion")]
    [SerializeField] private float explosionDelay = 3f;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float explosionRadius = 5f;

    [Header("Patrol")]
    [SerializeField] private float patrolRadius = 15f;
    [SerializeField] private float patrolSpeedMultiplier = 0.5f;
    [SerializeField] private float patrolWaitTime = 2f;
    [SerializeField] private float repathInterval = 0.5f;

    [Header("Animation")]
    [SerializeField] private Animator animator;

    [Header("Gizmos")]
    [SerializeField] private bool showGizmos = true;

    private static readonly int WalkHash =
        Animator.StringToHash("walk");

    private static readonly int AttackHash =
        Animator.StringToHash("attack01");

    private static readonly int DamageHash =
        Animator.StringToHash("damage");

    private InformantDataSO settings;
    private NavMeshAgent agent;

    private PlayerLife spottedPlayer;

    private float nextBroadcast;
    private float nextPatrolTime;
    private float nextRepath;

    private bool detectedByLight;
    private bool exploding;

    private Vector3 home;
    private Vector3 lastSeenPosition;

    protected override void OnInit()
    {
        settings = Data as InformantDataSO;
        agent = GetComponent<NavMeshAgent>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        home = transform.position;

        SetWalkAnimation(false);

        if (agent != null)
        {
            agent.isStopped = false;
            agent.speed = MoveSpeed * patrolSpeedMultiplier;
            agent.autoBraking = true;
        }

        if (settings == null)
        {
            Debug.LogWarning(
                "Informant requires InformantDataSO.", this);
        }
    }

    protected override void Tick()
    {
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            return;

        if (!IsHostile || exploding)
            return;

        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
            return;

        // Check for players.
        spottedPlayer = FindDetectedPlayer();

        if (spottedPlayer != null)
        {
            lastSeenPosition = spottedPlayer.transform.position;

            // Stop patrol immediately.
            agent.isStopped = true;
            agent.ResetPath();

            SetWalkAnimation(false);

            // Broadcast alert.
            if (Time.time >= nextBroadcast)
            {
                nextBroadcast = Time.time + 1f;

                EnemyAlertSystem.Broadcast(
                    lastSeenPosition,
                    AlertDuration,
                    BroadcastRange
                );
            }

            // Start explosion countdown once.
            if (!exploding)
            {
                PlayAttackAnimation();
                StartCoroutine(ExplodeAfterDelay());
            }

            return;
        }

        // Patrol when no player is detected.
        Patrol();
    }

    // ---------------- Explosion ----------------

    private IEnumerator ExplodeAfterDelay()
    {
        exploding = true;

        SetWalkAnimation(false);

        if (agent != null && agent.enabled)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        yield return new WaitForSeconds(explosionDelay);

        // Spawn explosion effect.
        if (explosionPrefab != null)
        {
            Instantiate(
                explosionPrefab,
                transform.position,
                Quaternion.identity
            );
        }

        // Kill nearby players.
        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player == null || player.IsDead)
                continue;

            float distance = Vector3.Distance(
                transform.position,
                player.transform.position
            );

            if (distance <= explosionRadius)
            {
                player.Kill(Data.displayName);
            }
        }

        // Destroy Informant.
        if (PhotonNetwork.InRoom)
        {
            PhotonView view = GetComponent<PhotonView>();

            if (PhotonNetwork.IsMasterClient &&
                view != null &&
                view.ViewID != 0)
            {
                PhotonNetwork.Destroy(gameObject);
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ---------------- Patrol ----------------

    private void Patrol()
    {
        agent.speed = MoveSpeed * patrolSpeedMultiplier;

        if (Time.time < nextPatrolTime)
        {
            agent.isStopped = true;
            SetWalkAnimation(false);
            return;
        }

        agent.isStopped = false;

        if (agent.pathPending)
            return;

        if (agent.hasPath &&
            agent.remainingDistance <=
            agent.stoppingDistance + 0.3f)
        {
            agent.isStopped = true;
            agent.ResetPath();

            SetWalkAnimation(false);

            nextPatrolTime = Time.time + patrolWaitTime;
            return;
        }

        if (!agent.hasPath && Time.time >= nextRepath)
        {
            nextRepath = Time.time + repathInterval;

            Vector3 randomPoint =
                home + Random.insideUnitSphere * patrolRadius;

            randomPoint.y = home.y;

            if (NavMesh.SamplePosition(
                randomPoint,
                out NavMeshHit hit,
                3f,
                agent.areaMask))
            {
                NavMeshPath path = new NavMeshPath();

                if (agent.CalculatePath(hit.position, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                {
                    agent.SetPath(path);
                }
            }
        }

        // Update walking animation.
        SetWalkAnimation(
            agent.hasPath &&
            agent.velocity.sqrMagnitude > 0.05f
        );
    }

    // ---------------- Detection ----------------

    private PlayerLife FindDetectedPlayer()
    {
        PlayerLife best = null;
        float closestDistance = float.MaxValue;

        PlayerFlashlight.TryGetIlluminatingPlayer(
            transform,
            out PlayerLife lightPlayer
        );

        detectedByLight = false;

        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player == null || player.IsDead)
                continue;

            float distance = Vector3.Distance(
                transform.position,
                player.transform.position
            );

            if (distance > DetectionRange ||
                distance >= closestDistance)
                continue;

            bool normalVision = CanSeePlayer(player);
            bool flashlightVision = lightPlayer == player;

            if (!normalVision && !flashlightVision)
                continue;

            detectedByLight = flashlightVision && !normalVision;

            closestDistance = distance;
            best = player;
        }

        return best;
    }

    private bool CanSeePlayer(PlayerLife player)
    {
        Vector3 eye = transform.position +
                      Vector3.up * eyeHeight;

        Vector3 target = player.FocusPosition;
        Vector3 direction = target - eye;

        float distance = direction.magnitude;

        if (distance > DetectionRange)
            return false;

        if (Vector3.Angle(
            transform.forward,
            direction) > fieldOfView * 0.5f)
            return false;

        if (Physics.Raycast(
            eye,
            direction.normalized,
            out RaycastHit hit,
            distance,
            ~0,
            QueryTriggerInteraction.Ignore))
        {
            return hit.transform.IsChildOf(player.transform);
        }

        return false;
    }

    // ---------------- Animation ----------------

    private void SetWalkAnimation(bool walking)
    {
        if (animator != null)
            animator.SetBool(WalkHash, walking);
    }

    private void PlayAttackAnimation()
    {
        if (animator != null)
            animator.SetTrigger(AttackHash);
    }

    private void PlayDamageAnimation()
    {
        if (animator != null)
            animator.SetTrigger(DamageHash);
    }

    // Call this method when the Informant receives damage.
    public void PlayDamage()
    {
        if (animator == null || exploding)
            return;

        PlayDamageAnimation();
    }

    // ---------------- Settings ----------------

    private float DetectionRange =>
        settings != null ? settings.detectionRange : 8f;

    private float BroadcastRange =>
        settings != null ? settings.broadcastRange : 30f;

    private float AlertDuration =>
        settings != null ? settings.alertDuration : 12f;

    // ---------------- Gizmos ----------------

    private void OnDrawGizmosSelected()
    {
        if (!showGizmos)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, DetectionRange);

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(
            Application.isPlaying ? home : transform.position,
            patrolRadius
        );

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);

        if (Application.isPlaying && spottedPlayer != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(
                transform.position,
                spottedPlayer.FocusPosition
            );
        }
    }
}
