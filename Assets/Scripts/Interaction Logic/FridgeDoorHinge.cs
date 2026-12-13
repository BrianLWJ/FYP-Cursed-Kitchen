
using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(HingeJoint))]
[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(AudioSource))]
public class FridgeDoorHinge : MonoBehaviourPun
{
    [Header("Door Settings")]
    public bool isOpen = false;

    public float closedAngle = 0f;
    public float openAngle = -70f;
    public float springStrength = 50f;
    public float springDamper = 5f;

    [Header("Audio")]
    [SerializeField] private AudioSource doorAudioSource;
    [SerializeField] private AudioClip doorOpenClip;

    [Header("Interaction")]
    public KeyCode interactKey = KeyCode.F;
    public float interactionDistance = 3f;
    public bool showInteractionGUI = true;

    private HingeJoint hinge;
    private Transform player;
    private bool playerInRange = false;

    private GUIStyle interactionStyle;

    private void Awake()
    {
        hinge = GetComponent<HingeJoint>();

        hinge.useSpring = true;
        hinge.useLimits = true;

        // Auto-assign AudioSource
        if (doorAudioSource == null)
            doorAudioSource = GetComponent<AudioSource>();

        UpdateSpringTarget(isOpen ? openAngle : closedAngle);
    }

    private void Start()
    {
        // Find the local player's camera
        FindLocalPlayerCamera();
    }

    private void Update()
    {
        // Retry finding camera if it wasn't available at Start
        if (player == null)
            FindLocalPlayerCamera();

        if (player == null)
            return;

        // Check interaction distance
        float distance = Vector3.Distance(
            player.position,
            transform.position
        );

        playerInRange = distance <= interactionDistance;

        // Interact using F
        if (playerInRange && Input.GetKeyDown(interactKey))
        {
            RequestToggle();
        }
    }

    private void FindLocalPlayerCamera()
    {
        Camera mainCamera = Camera.main;

        if (mainCamera != null)
        {
            player = mainCamera.transform;
        }
    }

    // Request toggle across all Photon clients
    public void RequestToggle()
    {
        if (PhotonNetwork.InRoom)
        {
            photonView.RPC(
                nameof(RpcSetOpen),
                RpcTarget.All,
                !isOpen
            );
        }
        else
        {
            RpcSetOpen(!isOpen);
        }
    }

    // Direct set request
    public void RequestSetOpen(bool open)
    {
        if (PhotonNetwork.InRoom)
        {
            photonView.RPC(
                nameof(RpcSetOpen),
                RpcTarget.All,
                open
            );
        }
        else
        {
            RpcSetOpen(open);
        }
    }

    [PunRPC]
    private void RpcSetOpen(bool open)
    {
        bool wasOpen = isOpen;
        isOpen = open;

        float target = isOpen ? openAngle : closedAngle;

        UpdateSpringTarget(target);

        // Play sound only when opening
        if (!wasOpen && isOpen)
        {
            PlayDoorOpenSound();
        }
    }

    private void UpdateSpringTarget(float targetAngle)
    {
        JointSpring spring = hinge.spring;

        spring.spring = springStrength;
        spring.damper = springDamper;
        spring.targetPosition = targetAngle;

        hinge.spring = spring;
    }

    private void PlayDoorOpenSound()
    {
        if (doorAudioSource == null || doorOpenClip == null)
            return;

        doorAudioSource.PlayOneShot(doorOpenClip);
    }

    // Interaction GUI
    private void OnGUI()
    {
        if (!showInteractionGUI || !playerInRange)
            return;

        string message = isOpen
            ? "[F] Close "
            : "[F] Open ";

        if (interactionStyle == null)
        {
            interactionStyle = new GUIStyle(GUI.skin.box);

            interactionStyle.fontSize = 22;
            interactionStyle.fontStyle = FontStyle.Bold;
            interactionStyle.alignment = TextAnchor.MiddleCenter;
            interactionStyle.normal.textColor = Color.white;
        }

        float width = 220f;
        float height = 50f;

        Rect rect = new Rect(
            (Screen.width - width) / 2,
            Screen.height * 0.65f,
            width,
            height
        );

        GUI.Box(rect, message, interactionStyle);
    }
}
