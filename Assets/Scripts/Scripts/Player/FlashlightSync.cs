using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes your flashlight visible to the other players. Put it on the Player ROOT (next to the PhotonView).
/// Your real flashlight lives under Mark, so it only exists on YOUR screen. This script watches it and
/// switches a second light (the "world light", outside Mark) on and off on everybody else's screen.
/// </summary>
public class FlashlightSync : MonoBehaviourPun
{
    [Header("Your flashlight (the one that already exists, under Mark)")]
    [SerializeField] private Light localLight;

    [Header("What the OTHER players see (must be OUTSIDE Mark)")]
    [Tooltip("A copy of your flashlight Light, a child of the player root. Same range, angle, intensity, color.")]
    [SerializeField] private Light worldLight;

    [Tooltip("How high above the player's feet the light sits.")]
    [SerializeField, Min(0f)] private float lightHeight = 1.5f;

    [SerializeField, Min(1f)] private float aimSharpness = 15f;

    [Header("Scene Control")]
    [Tooltip("If true, sync is only active in Horror scene.")]
    [SerializeField] private bool restrictByScene = true;

    private PlayerLife life;
    private bool lastSent;
    private bool initialized;
    private bool flashlightAllowedInThisScene;

    private void Start()
    {
        life = GetComponent<PlayerLife>();

        flashlightAllowedInThisScene = IsFlashlightAllowedInScene(
            SceneManager.GetActiveScene().name);

        // Everyone starts with the world light off. Your own copy never uses it (you have the real one).
        if (worldLight != null)
            worldLight.enabled = false;
    }

    private bool IsFlashlightAllowedInScene(string sceneName)
    {
        if (!restrictByScene)
            return true;

        switch (sceneName)
        {
            case "Horror":
                return true;

            case "Cooking":
                return false;

            default:
                return false;
        }
    }

    private void Update()
    {
        if (!PhotonNetwork.InRoom || !photonView.IsMine)
            return;

        // No syncing in scenes where flashlight is disabled
        if (!flashlightAllowedInThisScene)
            return;

        // Works with any toggle: it just looks at whether your flashlight is on.
        bool on = localLight != null &&
                  localLight.enabled &&
                  localLight.gameObject.activeInHierarchy;

        if (initialized && on == lastSent) return;

        SetFlashlight(on);
    }

    /// <summary>Called automatically. You can also call it from your own toggle script.</summary>
    public void SetFlashlight(bool on)
    {
        initialized = true;
        lastSent = on;

        if (!PhotonNetwork.InRoom) return;

        // Keep only the latest state buffered, so a player who joins later sees the right one.
        PhotonNetwork.RemoveRPCs(photonView);
        photonView.RPC(nameof(RpcSetFlashlight), RpcTarget.OthersBuffered, on);
    }

    [PunRPC]
    private void RpcSetFlashlight(bool on)
    {
        if (worldLight != null)
            worldLight.enabled = on && !photonView.IsMine;
    }

    private void LateUpdate()
    {
        if (worldLight == null || photonView.IsMine || !worldLight.enabled) return;

        // Aim where that player is looking (synced by PlayerLife if it is in the PhotonView's Observed Components).
        Vector3 direction = life != null ? life.ViewDirection : transform.forward;

        if (direction.sqrMagnitude < 0.001f) return;

        Transform t = worldLight.transform;
        t.position = transform.position + Vector3.up * lightHeight;
        t.rotation = Quaternion.Slerp(
            t.rotation,
            Quaternion.LookRotation(direction),
            1f - Mathf.Exp(-aimSharpness * Time.deltaTime));
    }
}