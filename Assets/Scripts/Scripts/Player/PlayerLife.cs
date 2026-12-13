
using System;
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PhotonView))]
public class PlayerLife : MonoBehaviourPunCallbacks, IPunObservable
{
    public const byte TeamWipeEventCode = 151;

    private static readonly List<PlayerLife> All =
        new List<PlayerLife>();

    public static IReadOnlyList<PlayerLife> Players => All;

    public static event Action<PlayerLife, string> AnyPlayerDied;
    public static event Action<PlayerLife> AnyPlayerExited;
    public static event Action<PlayerLife> AnyPlayerRevived;
    public static event Action TeamWiped;

    public static bool AnyoneExited { get; private set; }

    private static bool wipeFired;
    private static bool sceneTransitioning;

    [Header("Persistence")]
    [SerializeField] private bool persistPlayerAcrossScenes = true;

    [Header("Spectator")]
    [SerializeField] private Transform spectateFocus;

    [Header("Disable When Dead Or Exited")]
    [SerializeField] private GameObject[] disableObjects;
    [SerializeField] private Behaviour[] disableBehaviours;

    [Header("Events")]
    [SerializeField] private UnityEvent onDied;
    [SerializeField] private UnityEvent onExited;

    [Header("Death")]
    [SerializeField] private bool removeBodyOnDeath = true;
    [SerializeField, Min(0f)] private float removeDelay = 0.5f;

    [Header("Exit")]
    [SerializeField] private bool hideBodyOnExit = true;

    public bool IsLocal =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    public bool IsDead { get; private set; }
    public bool HasExited { get; private set; }

    public string PlayerName
    {
        get
        {
            Player owner = photonView.Owner;

            if (owner == null)
                return "Player";

            return string.IsNullOrEmpty(owner.NickName)
                ? $"Player {owner.ActorNumber}"
                : owner.NickName;
        }
    }

    public Vector3 FocusPosition =>
        spectateFocus != null
            ? spectateFocus.position
            : transform.position + Vector3.up * 1.6f;

    private Vector3 syncedView = Vector3.forward;
    private bool hasSyncedView;

    public Vector3 ViewDirection
    {
        get
        {
            if (IsLocal)
            {
                Camera cam = Camera.main;

                return cam != null
                    ? cam.transform.forward
                    : transform.forward;
            }

            return hasSyncedView
                ? syncedView
                : transform.forward;
        }
    }

    // --------------------------------------------------
    // INITIALIZATION
    // --------------------------------------------------

    private void Awake()
    {
        if (disableObjects == null)
            disableObjects = new GameObject[0];

        if (disableBehaviours == null)
            disableBehaviours = new Behaviour[0];

        if (PhotonNetwork.InRoom && persistPlayerAcrossScenes)
        {
            DontDestroyOnLoad(transform.root.gameObject);
        }
    }

    public override void OnEnable()
    {
        base.OnEnable();

        RegisterPlayer();
    }

    public override void OnDisable()
    {
        base.OnDisable();

        UnregisterPlayer();
    }

    private void OnDestroy()
    {
        UnregisterPlayer();
    }

    private void RegisterPlayer()
    {
        All.RemoveAll(player => player == null);

        if (!All.Contains(this))
            All.Add(this);
    }

    private void UnregisterPlayer()
    {
        All.Remove(this);
    }

    private void OnEnableSceneEvents()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        OnEnableSceneEvents();
    }

    private void OnDisableSceneEvents()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        sceneTransitioning = false;

        RegisterPlayer();

        // Persistent player retains its death/exit state.
        // Do not automatically revive an exited player.
    }

    // --------------------------------------------------
    // STATIC RESET
    // --------------------------------------------------

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();

        AnyPlayerDied = null;
        AnyPlayerExited = null;
        AnyPlayerRevived = null;
        TeamWiped = null;

        AnyoneExited = false;
        wipeFired = false;
        sceneTransitioning = false;
    }

    // --------------------------------------------------
    // PHOTON SYNCHRONIZATION
    // --------------------------------------------------

    public void OnPhotonSerializeView(
        PhotonStream stream,
        PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(ViewDirection);
        }
        else
        {
            syncedView = (Vector3)stream.ReceiveNext();
            hasSyncedView = true;
        }
    }

    // --------------------------------------------------
    // DEATH
    // --------------------------------------------------

    public void Kill(string cause = "")
    {
        if (IsDead)
            return;

        if (!PhotonNetwork.InRoom)
        {
            ApplyDeath(cause);
            return;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC(
                nameof(RpcKill),
                RpcTarget.All,
                cause
            );
        }
        else
        {
            photonView.RPC(
                nameof(RpcRequestKill),
                RpcTarget.MasterClient,
                cause
            );
        }
    }

    [PunRPC]
    private void RpcRequestKill(
        string cause,
        PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient)
            return;

        if (info.Sender != photonView.Owner)
            return;

        if (IsDead)
            return;

        photonView.RPC(
            nameof(RpcKill),
            RpcTarget.All,
            cause
        );
    }

    [PunRPC]
    private void RpcKill(string cause)
    {
        ApplyDeath(cause);
    }

    private void ApplyDeath(string cause)
    {
        if (IsDead)
            return;

        IsDead = true;

        Debug.Log(
            $"[PlayerLife] {PlayerName} died. Cause: {cause}");

        RaiseAnyPlayerDied(this, cause);

        SetEnabled(false);

        try
        {
            onDied?.Invoke();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }

        CheckTeamWipe();

        if (removeBodyOnDeath)
            RemoveBody();
    }

    // --------------------------------------------------
    // EXIT
    // --------------------------------------------------

    public void Exit()
    {
        if (IsDead)
            return;

        if (!PhotonNetwork.InRoom)
        {
            ApplyExit();
            return;
        }

        if (!photonView.IsMine)
            return;

        photonView.RPC(
            nameof(RpcExit),
            RpcTarget.All
        );
    }

    [PunRPC]
    private void RpcExit()
    {
        ApplyExit();
    }

    private void ApplyExit()
    {
        if (IsDead)
            return;

        IsDead = true;
        HasExited = true;
        AnyoneExited = true;

        Debug.Log(
            $"[PlayerLife] {PlayerName} left through the exit.");

        RaiseAnyPlayerExited(this);

        SetEnabled(false);

        try
        {
            onExited?.Invoke();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }

        CheckTeamWipe();

        if (hideBodyOnExit)
            HideBody();

        // IMPORTANT:
        // Do not destroy the player.
        // The customized mesh remains available for the next scene.
    }

    // --------------------------------------------------
    // BODY
    // --------------------------------------------------

    private void HideBody()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = false;
        }

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
        }
    }

    private void RemoveBody()
    {
        HideBody();

        StartCoroutine(DestroyBodyRoutine());
    }

    private IEnumerator DestroyBodyRoutine()
    {
        yield return new WaitForSecondsRealtime(removeDelay);

        if (!PhotonNetwork.InRoom)
        {
            Destroy(gameObject);
            yield break;
        }

        Player owner = photonView.Owner;

        bool ownerGone =
            owner == null || owner.IsInactive;

        if (photonView.IsMine ||
            (ownerGone && PhotonNetwork.IsMasterClient))
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    // --------------------------------------------------
    // REVIVE
    // --------------------------------------------------

    public void Revive()
    {
        if (PhotonNetwork.InRoom)
        {
            if (!PhotonNetwork.IsMasterClient)
                return;

            photonView.RPC(
                nameof(RpcRevive),
                RpcTarget.All
            );
        }
        else
        {
            ApplyRevive();
        }
    }

    [PunRPC]
    private void RpcRevive()
    {
        ApplyRevive();
    }

    private void ApplyRevive()
    {
        if (!IsDead)
            return;

        IsDead = false;
        HasExited = false;

        SetEnabled(true);

        wipeFired = false;

        // Restore body visibility when reviving.
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = true;

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            c.enabled = true;

        AnyPlayerRevived?.Invoke(this);
    }

    // --------------------------------------------------
    // PLAYER COMPONENT CONTROL
    // --------------------------------------------------

    private void SetEnabled(bool value)
    {
        foreach (GameObject go in disableObjects)
        {
            if (go != null)
                go.SetActive(value);
        }

        foreach (Behaviour behaviour in disableBehaviours)
        {
            if (behaviour != null)
                behaviour.enabled = value;
        }
    }

    // --------------------------------------------------
    // TEAM WIPE
    // --------------------------------------------------

    private static void CheckTeamWipe()
    {
        All.RemoveAll(player => player == null);

        if (wipeFired || All.Count == 0)
            return;

        if (sceneTransitioning)
            return;

        if (PhotonNetwork.InRoom &&
            !PhotonNetwork.IsMasterClient)
            return;

        if (AnyAlive())
            return;

        wipeFired = true;

        Debug.Log(AnyoneExited
            ? "[PlayerLife] Run completed. Nobody remains exploring."
            : "[PlayerLife] TEAM WIPE!");

        if (PhotonNetwork.InRoom)
        {
            try
            {
                PhotonNetwork.RaiseEvent(
                    TeamWipeEventCode,
                    new object[] { AnyoneExited },
                    new RaiseEventOptions
                    {
                        Receivers = ReceiverGroup.Others
                    },
                    ExitGames.Client.Photon.SendOptions.SendReliable
                );
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        RaiseTeamWiped();
    }

    public static void NotifyTeamWipeFromNetwork(
        bool anyoneExited = false)
    {
        if (anyoneExited)
            AnyoneExited = true;

        if (wipeFired)
            return;

        wipeFired = true;

        RaiseTeamWiped();
    }

    public static void NotifyTeamWipeLocally()
    {
        if (wipeFired)
            return;

        wipeFired = true;

        RaiseTeamWiped();
    }

    // --------------------------------------------------
    // PLAYER STATUS
    // --------------------------------------------------

    public static bool AnyAlive()
    {
        All.RemoveAll(player => player == null);

        foreach (PlayerLife player in All)
        {
            if (player.IsDead)
                continue;

            Player owner = player.photonView.Owner;

            if (owner != null && owner.IsInactive)
                continue;

            return true;
        }

        return false;
    }

    public static PlayerLife GetClosestAlive(Vector3 position)
    {
        PlayerLife closest = null;

        float bestDistance = float.MaxValue;

        foreach (PlayerLife player in All)
        {
            if (player == null || player.IsDead)
                continue;

            float distance =
                (player.transform.position - position).sqrMagnitude;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                closest = player;
            }
        }

        return closest;
    }

    public static PlayerLife GetFirstAlive()
    {
        foreach (PlayerLife player in All)
        {
            if (player != null && !player.IsDead)
                return player;
        }

        return null;
    }

    // --------------------------------------------------
    // SAFE EVENTS
    // --------------------------------------------------

    private static void RaiseAnyPlayerDied(
        PlayerLife player,
        string cause)
    {
        Action<PlayerLife, string> handlers = AnyPlayerDied;

        if (handlers == null)
            return;

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<PlayerLife, string>)handler)(
                    player, cause);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }

    private static void RaiseAnyPlayerExited(PlayerLife player)
    {
        Action<PlayerLife> handlers = AnyPlayerExited;

        if (handlers == null)
            return;

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<PlayerLife>)handler)(player);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }

    private static void RaiseTeamWiped()
    {
        Action handlers = TeamWiped;

        if (handlers == null)
            return;

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action)handler)();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }

    // --------------------------------------------------
    // ROUND RESET
    // --------------------------------------------------

    public static void ResetRoundState()
    {
        AnyoneExited = false;
        wipeFired = false;
    }

    public static string DescribeExploring()
    {
        All.RemoveAll(player => player == null);

        System.Text.StringBuilder text =
            new System.Text.StringBuilder();

        foreach (PlayerLife player in All)
        {
            if (player.IsDead)
                continue;

            Player owner = player.photonView.Owner;

            if (owner != null && owner.IsInactive)
                continue;

            if (text.Length > 0)
                text.Append(", ");

            text.Append(player.PlayerName)
                .Append(" (")
                .Append(player.name)
                .Append(")");
        }

        return text.Length == 0
            ? "nobody"
            : text.ToString();
    }
    public void ResetForNewRound()
    {
        IsDead = false;
        HasExited = false;

        SetEnabled(true);

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = true;

        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            c.enabled = true;
    }
}
