
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

// PhotonView MUST be on the same GameObject as this script.
[RequireComponent(typeof(PhotonView))]
public class PlayerFlashlight : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Light flashlight;

    [Header("Toggle Settings")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F;
    [SerializeField] private bool startsOn = false;

    [Header("Light Settings")]
    [SerializeField] private float intensity = 3f;
    [SerializeField] private float range = 20f;

    [SerializeField, Range(1f, 179f)]
    private float spotAngle = 45f;

    [Header("Scene Control")]
    [SerializeField] private bool restrictByScene = true;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = true;

    public bool IsOn { get; private set; }

    public Light LightSource => flashlight;

    private static readonly List<PlayerFlashlight> ActiveFlashlights =
        new List<PlayerFlashlight>();

    private bool flashlightAllowedInThisScene;

    private void Awake()
    {
        FindFlashlight();

        RefreshScenePermission();

        IsOn = flashlightAllowedInThisScene && startsOn;

        ApplySettings();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;

        if (!ActiveFlashlights.Contains(this))
            ActiveFlashlights.Add(this);

        RefreshScenePermission();
        ApplySettings();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ActiveFlashlights.Remove(this);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ActiveFlashlights.Remove(this);
    }

    // FIND FLASHLIGHT AGAIN
    private void FindFlashlight()
    {
        if (flashlight == null)
            flashlight = GetComponentInChildren<Light>(true);

        if (flashlight == null && debugLogs)
        {
            Debug.LogWarning(
                "[Flashlight] No Light component found on player!"
            );
        }
    }

    // REFRESH AFTER SCENE CHANGE
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindFlashlight();

        RefreshScenePermission();

        // Turn OFF if new scene does not allow flashlight.
        if (!flashlightAllowedInThisScene)
        {
            IsOn = false;
        }

        ApplySettings();

        if (debugLogs)
        {
            Debug.Log(
                "[Flashlight] Scene changed: " + scene.name +
                " | Allowed: " + flashlightAllowedInThisScene +
                " | IsOn: " + IsOn
            );
        }
    }

    private void RefreshScenePermission()
    {
        flashlightAllowedInThisScene =
            IsFlashlightAllowedInScene(
                SceneManager.GetActiveScene().name
            );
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
        if (!flashlightAllowedInThisScene)
            return;

        // Only local player handles keyboard input.
        if (PhotonNetwork.InRoom && !photonView.IsMine)
            return;

        if (Input.GetKeyDown(toggleKey))
        {
            ToggleFlashlight();
        }
    }

    // TOGGLE
    public void ToggleFlashlight()
    {
        SetFlashlight(!IsOn);
    }

    // SET FLASHLIGHT
    public void SetFlashlight(bool on)
    {
        if (PhotonNetwork.InRoom && !photonView.IsMine)
            return;

        if (!flashlightAllowedInThisScene && on)
        {
            if (debugLogs)
                Debug.Log("[Flashlight] Blocked by scene restriction.");

            return;
        }

        if (PhotonNetwork.InRoom)
        {
            if (!PhotonNetwork.IsConnectedAndReady)
                return;

            photonView.RPC(
                nameof(RpcSetFlashlight),
                RpcTarget.AllBufferedViaServer,
                on
            );
        }
        else
        {
            ApplyFlashlightState(on);
        }
    }

    [PunRPC]
    private void RpcSetFlashlight(bool on)
    {
        ApplyFlashlightState(on);
    }

    private void ApplyFlashlightState(bool on)
    {
        if (!flashlightAllowedInThisScene)
            on = false;

        IsOn = on;

        ApplySettings();

        if (debugLogs)
        {
            Debug.Log(
                "[Flashlight] " +
                (IsOn ? "ON" : "OFF") +
                " | Scene: " +
                SceneManager.GetActiveScene().name
            );
        }
    }

    // APPLY LIGHT SETTINGS
    private void ApplySettings()
    {
        FindFlashlight();

        if (flashlight == null)
            return;

        flashlight.type = LightType.Spot;
        flashlight.intensity = intensity;
        flashlight.range = range;
        flashlight.spotAngle = spotAngle;
        flashlight.enabled = IsOn;
    }

    // FIND PLAYER ILLUMINATING ENEMY
    public static bool TryGetIlluminatingPlayer(
        Transform enemy,
        out PlayerLife player)
    {
        player = null;

        if (enemy == null)
            return false;

        Collider enemyCollider =
            enemy.GetComponentInChildren<Collider>();

        if (enemyCollider == null)
            return false;

        foreach (PlayerFlashlight source in ActiveFlashlights)
        {
            if (source == null ||
                !source.isActiveAndEnabled ||
                !source.IsOn ||
                source.flashlight == null ||
                !source.flashlight.enabled)
            {
                continue;
            }

            PlayerLife owner =
                source.GetComponentInParent<PlayerLife>();

            if (owner == null || owner.IsDead)
                continue;

            Transform lightTransform =
                source.flashlight.transform;

            Vector3 targetPoint =
                enemyCollider.bounds.center;

            Vector3 direction =
                targetPoint - lightTransform.position;

            float distance = direction.magnitude;

            if (distance < 0.01f ||
                distance > source.flashlight.range)
                continue;

            if (Vector3.Angle(
                lightTransform.forward,
                direction) >
                source.flashlight.spotAngle * 0.5f)
            {
                continue;
            }

            if (Physics.Raycast(
                lightTransform.position,
                direction.normalized,
                out RaycastHit hit,
                distance + 0.1f,
                ~0,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == enemyCollider ||
                    hit.collider.transform.IsChildOf(enemy))
                {
                    player = owner;
                    return true;
                }
            }
        }

        return false;
    }
}
