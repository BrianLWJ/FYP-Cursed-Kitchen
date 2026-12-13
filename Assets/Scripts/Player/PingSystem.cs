using UnityEngine;
using UnityEngine.InputSystem;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class PingSystem : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerAnimationSync animationSync;

    [Header("Ping Settings")]
    [SerializeField] private GameObject pingMarkerPrefab; // assign in Inspector
    [SerializeField] private float maxPingDistance = 50f;
    [SerializeField] private Key pingKey = Key.Z;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (animationSync == null)
            animationSync = GetComponent<PlayerAnimationSync>();
    }

    private void Update()
    {
        if (!IsLocalPlayer ||
            playerCamera == null ||
            !playerCamera.isActiveAndEnabled)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[pingKey].wasPressedThisFrame)
            TryPing();
    }

    private void TryPing()
    {
        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f));

        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            maxPingDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            return;
        }

        Vector3 pingPos = hit.point;

        SpawnPing(pingPos);          // local
        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(RpcSpawnPing), RpcTarget.Others, pingPos);

        if (animationSync != null)
            animationSync.PlayPing();
        else
            Debug.LogWarning("[PingSystem] PlayerAnimationSync is missing.", this);
    }

    private void SpawnPing(Vector3 position)
    {
        if (pingMarkerPrefab == null)
        {
            Debug.LogWarning("[PingSystem] PingMarkerPrefab is not assigned.", this);
            return;
        }

        Instantiate(pingMarkerPrefab, position, Quaternion.identity);
    }

    [PunRPC]
    private void RpcSpawnPing(Vector3 position, PhotonMessageInfo info)
    {
        // Make sure the ping is coming from the owner of this player object
        if (info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr)
        {
            return;
        }

        SpawnPing(position);
    }
}