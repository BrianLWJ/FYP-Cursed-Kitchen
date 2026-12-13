
using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class EnemyAlertSystem : MonoBehaviourPun
{
    private static EnemyAlertSystem instance;

    public static Vector3 LastKnownPosition { get; private set; }

    public static float BroadcastRange { get; private set; }

    private static double alertUntil;

    public static bool IsAlertActive =>
        CurrentTime < alertUntil;

    private static double CurrentTime =>
        PhotonNetwork.InRoom
            ? PhotonNetwork.Time
            : Time.time;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogError(
                "Multiple EnemyAlertSystem instances found.",
                this
            );
            return;
        }

        instance = this;
    }

    // Called by the Informant.
    public static void Broadcast(
        Vector3 position,
        float duration,
        float radius)
    {
        if (instance == null)
        {
            Debug.LogError(
                "EnemyAlertSystem is missing from the scene."
            );
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            if (!PhotonNetwork.InRoom ||
                instance.photonView.ViewID == 0)
                return;

            // Send the alert to every Photon client.
            instance.photonView.RPC(
                nameof(RPC_ReceiveAlert),
                RpcTarget.AllViaServer,
                position,
                duration,
                radius
            );
        }
        else
        {
            ApplyAlert(position, duration, radius);
        }
    }

    [PunRPC]
    private void RPC_ReceiveAlert(
        Vector3 position,
        float duration,
        float radius)
    {
        ApplyAlert(position, duration, radius);
    }

    private static void ApplyAlert(
        Vector3 position,
        float duration,
        float radius)
    {
        LastKnownPosition = position;
        BroadcastRange = radius;

        alertUntil = System.Math.Max(
            alertUntil,
            CurrentTime + duration
        );

        Debug.Log(
            "[EnemyAlertSystem] Alert received at " + position
        );
    }

    public static bool IsAlertActiveFor(Vector3 enemyPosition)
    {
        if (!IsAlertActive)
            return false;

        return Vector3.Distance(
            enemyPosition,
            LastKnownPosition
        ) <= BroadcastRange;
    }

    // Call this when starting a new round.
    public static void Clear()
    {
        if (instance != null && PhotonNetwork.InRoom)
        {
            instance.photonView.RPC(
                nameof(RPC_ClearAlert),
                RpcTarget.AllViaServer
            );
        }
        else
        {
            ApplyClear();
        }
    }

    [PunRPC]
    private void RPC_ClearAlert()
    {
        ApplyClear();
    }

    private static void ApplyClear()
    {
        alertUntil = 0;
        BroadcastRange = 0f;
        LastKnownPosition = Vector3.zero;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            ApplyClear();
        }
    }
}
