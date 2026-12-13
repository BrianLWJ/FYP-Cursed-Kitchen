using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Photon.Pun;

public abstract class EnemyBase : MonoBehaviourPun
{
    [Header("Shared Stuck Detection")]
    [SerializeField] private float stuckCheckInterval = 2f;
    [SerializeField] private float stuckDistance = 0.15f;

    [Header("Photon")]
    [Tooltip("Optional but recommended: this enemy's own data asset. Lets an enemy start thinking by itself when " +
             "this player becomes the master (the old master left).")]
    [SerializeField] private EnemyDataSO dataAsset;

    [Tooltip("Writes who controls this enemy and when its NavMeshAgent is switched on or off.")]
    [SerializeField] private bool logOwnership = true;

    [Header("NavMeshAgent Recovery")]
    [Tooltip("How often (seconds) a controlled enemy retries putting its agent on the NavMesh.")]
    [SerializeField] private float agentRetryInterval = 0.5f;

    [Tooltip("How far from the enemy a NavMesh point is searched for.")]
    [SerializeField] private float agentSampleRadius = 10f;

    public EnemyDataSO Data { get; private set; }

    public PlayerLife Target { get; private set; }

    public float MoveSpeed { get; private set; }

    public float DetectionRange { get; private set; }

    public bool IsHostile =>
        Data != null && Data.isHostile;

    protected bool IsStuck { get; private set; }

    /// <summary>True when THIS player controls the enemy (the master in a room, or you in solo).</summary>
    protected bool IsOwnerCopy =>
        !PhotonNetwork.InRoom || photonView == null || photonView.IsMine;

    // Shared Informant alert information.
    protected bool HasInformantAlert { get; private set; }

    protected Vector3 InformantAlertPosition { get; private set; }

    protected float InformantAlertSpeedMultiplier =>
        Data != null ? Data.alertMovementSpeedMultiplier : 0.8f;

    protected float InformantAlertWait =>
        Data != null ? Data.alertInvestigationWait : 3f;

    private bool initialized;

    // Ownership / agent tracking.
    private NavMeshAgent cachedAgent;
    private bool ownershipKnown;
    private bool lastOwnership;
    private bool warnedAgentSwitchedOff;
    private bool warnedNoData;
    private float nextAgentRetry;
    private int agentFailCount;

    // Stuck detection tracking.
    private Vector3 lastAgentPosition;
    private float lastProgressTime;
    private float lastRemainingDistance;

    private float nextAlertCheck;

    private static readonly HashSet<EnemyBase> Active =
        new HashSet<EnemyBase>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active.Clear();
    }

    // ---------------- Initialization ----------------

    public void Init(
        EnemyDataSO data,
        OrderEvaluation evaluation)
    {
        if (data == null)
        {
            Debug.LogError("EnemyBase: Missing EnemyDataSO.", this);
            return;
        }

        Data = data;

        float speedMultiplier = evaluation != null
            ? evaluation.EnemySpeedMultiplier
            : 1f;

        float detectionMultiplier = evaluation != null
            ? evaluation.EnemyDetectionMultiplier
            : 1f;

        MoveSpeed = Data.moveSpeed * speedMultiplier;
        DetectionRange = Data.detectionRange * detectionMultiplier;

        lastAgentPosition = transform.position;
        lastRemainingDistance = float.MaxValue;
        lastProgressTime = Time.time;

        HasInformantAlert = false;
        IsStuck = false;

        nextAlertCheck = 0f;

        Active.Add(this);

        initialized = true;

        // Make sure the agent is ON (this player controls the enemy) and has the right speed.
        ownershipKnown = false;
        nextAgentRetry = 0f;
        RefreshOwnership();

        OnInit();
    }

    protected virtual void OnInit() { }

    protected virtual void Start()
    {
        RefreshOwnership();
    }

    // ---------------- Ownership (who runs this enemy) ----------------

    private NavMeshAgent GetAgent()
    {
        if (cachedAgent == null)
            cachedAgent = GetComponent<NavMeshAgent>();

        return cachedAgent;
    }

    /// <summary>
    /// Only the copy that THIS player controls may have its NavMeshAgent ON. Checked every frame, so it also
    /// catches "I just became the master" and a wrong first reading at spawn time.
    /// </summary>
    private void RefreshOwnership()
    {
        bool owner = IsOwnerCopy;

        if (ownershipKnown && owner == lastOwnership)
        {
            if (owner) KeepAgentOn();
            return;
        }

        ownershipKnown = true;
        lastOwnership = owner;
        nextAgentRetry = 0f;

        NavMeshAgent agent = GetAgent();

        if (agent != null)
        {
            if (owner)
            {
                EnableAgent(agent);

                if (initialized)
                    agent.speed = MoveSpeed;
            }
            else if (agent.enabled)
            {
                agent.enabled = false;
            }
        }

        if (logOwnership)
        {
            Debug.Log(
                $"[Enemy] {name}: " + (owner
                    ? "this player CONTROLS it (NavMeshAgent ON)."
                    : "remote copy, another player controls it (NavMeshAgent OFF is normal)."),
                this);
        }
    }

    /// <summary>
    /// The controlling copy must keep its agent on the NavMesh. If it is off or detached (for example it
    /// spawned before the runtime bake finished, common in builds), retry every agentRetryInterval seconds.
    /// It no longer depends on the baker's flags: it just tries, and the retry is throttled.
    /// </summary>
    private void KeepAgentOn()
    {
        NavMeshAgent agent = GetAgent();

        if (agent == null)
            return;

        // Healthy: enabled and attached to the NavMesh.
        if (agent.enabled && agent.isOnNavMesh)
        {
            warnedAgentSwitchedOff = false;
            return;
        }

        if (Time.time < nextAgentRetry)
            return;

        nextAgentRetry = Time.time + Mathf.Max(0.1f, agentRetryInterval);

        if (!warnedAgentSwitchedOff)
        {
            warnedAgentSwitchedOff = true;

            Debug.LogWarning(
                $"[Enemy] {name}: NavMeshAgent needs recovery " +
                $"(enabled={agent.enabled}, onNavMesh={agent.isOnNavMesh}).",
                this);
        }

        if (EnableAgent(agent) && initialized)
            agent.speed = MoveSpeed;
    }

    private bool EnableAgent(NavMeshAgent agent)
    {
        if (agent == null)
            return false;

        // Find the generated NavMesh near the enemy.
        if (!NavMesh.SamplePosition(
            transform.position,
            out NavMeshHit hit,
            agentSampleRadius,
            NavMesh.AllAreas))
        {
            // Log the first failure, then only every 10th, so the build log shows the cause without spam.
            if (agentFailCount++ % 10 == 0)
            {
                Debug.LogWarning(
                    $"[Enemy] {name}: no NavMesh within {agentSampleRadius}m of {transform.position}. " +
                    "Will retry.",
                    this);
            }

            return false;
        }

        // Disable before repositioning if already enabled.
        if (agent.enabled)
            agent.enabled = false;

        transform.position = hit.position;

        agent.enabled = true;

        if (!agent.isOnNavMesh)
            agent.Warp(hit.position);

        if (!agent.isOnNavMesh)
        {
            Debug.LogWarning(
                $"[Enemy] {name}: Failed to place agent on NavMesh. Will retry.",
                this);

            agent.enabled = false;
            return false;
        }

        agentFailCount = 0;
        warnedAgentSwitchedOff = false;

        if (logOwnership)
        {
            Debug.Log(
                $"[Enemy] {name}: NavMeshAgent successfully placed on NavMesh.",
                this);
        }

        return true;
    }

    // ---------------- Update ----------------

    protected virtual void Update()
    {
        RefreshOwnership();

        // Copies another player controls only show the synced position.
        // (This now runs for every remote copy, which are never Init'ed.)
        if (PhotonNetwork.InRoom &&
            photonView != null &&
            !photonView.IsMine)
        {
            OnRemoteUpdate();
            return;
        }

        // Controlled by this player but never set up: it spawned on another master that has left.
        if (!initialized)
        {
            TryAutoInit();

            if (!initialized)
                return;
        }

        Target = PlayerLife.GetClosestAlive(transform.position);

        CheckInformantAlert();

        Tick();
    }

    private void TryAutoInit()
    {
        if (dataAsset == null)
        {
            if (!warnedNoData)
            {
                warnedNoData = true;

                Debug.LogWarning(
                    $"[Enemy] {name} is controlled by this player but was never initialized. " +
                    "Assign 'Data Asset' on the enemy prefab so it can start by itself after a master change.", this);
            }

            return;
        }

        Init(dataAsset, FindFirstObjectByType<OrderEvaluation>());
    }

    protected virtual void OnRemoteUpdate() { }

    protected abstract void Tick();

    // ---------------- Informant Alert ----------------

    private void CheckInformantAlert()
    {
        if (!IsHostile ||
            Data == null ||
            !Data.canInvestigateInformant)
        {
            HasInformantAlert = false;
            return;
        }

        float interval = Mathf.Max(
            0.1f,
            Data.alertRecheckInterval
        );

        if (Time.time < nextAlertCheck)
            return;

        nextAlertCheck = Time.time + interval;

        if (EnemyAlertSystem.IsAlertActiveFor(transform.position))
        {
            InformantAlertPosition =
                EnemyAlertSystem.LastKnownPosition;

            HasInformantAlert = true;
        }
        else
        {
            HasInformantAlert = false;
        }
    }

    // ---------------- Shared Stuck Detection ----------------

    protected bool CheckStuck(NavMeshAgent agent)
    {
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
        {
            IsStuck = false;
            return false;
        }

        // An intentionally stopped enemy is not stuck.
        if (agent.isStopped || !agent.hasPath)
        {
            IsStuck = false;

            ResetStuckTracking(agent);

            return false;
        }

        float moved = Vector3.Distance(
            transform.position,
            lastAgentPosition
        );

        bool madeProgress =
            agent.remainingDistance <
            lastRemainingDistance - stuckDistance;

        if (moved >= stuckDistance || madeProgress)
        {
            IsStuck = false;
            lastProgressTime = Time.time;
        }
        else if (Time.time - lastProgressTime >=
                 Mathf.Max(0.1f, stuckCheckInterval))
        {
            IsStuck = true;
        }

        lastAgentPosition = transform.position;
        lastRemainingDistance = agent.remainingDistance;

        return IsStuck;
    }

    private void ResetStuckTracking(NavMeshAgent agent)
    {
        lastAgentPosition = transform.position;

        lastRemainingDistance =
            agent.hasPath
                ? agent.remainingDistance
                : float.MaxValue;

        lastProgressTime = Time.time;
    }

    // ---------------- Cleanup ----------------

    public static void DestroyAll()
    {
        List<EnemyBase> enemies =
            new List<EnemyBase>(Active);

        Active.Clear();

        foreach (EnemyBase enemy in enemies)
        {
            if (enemy == null)
                continue;

            PhotonView view =
                enemy.GetComponent<PhotonView>();

            if (PhotonNetwork.InRoom &&
                PhotonNetwork.IsMasterClient &&
                view != null &&
                view.ViewID != 0)
            {
                PhotonNetwork.Destroy(enemy.gameObject);
            }
            else if (!PhotonNetwork.InRoom)
            {
                Object.Destroy(enemy.gameObject);
            }
        }
    }

    protected virtual void OnDestroy()
    {
        Active.Remove(this);
    }
}