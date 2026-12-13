
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PhotonView))]
public class PlayerWorldSpaceInteractor : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 5f;
    [SerializeField] private Key interactKey = Key.E;

    [Header("UI")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField] private Font uiFont;

    private WorldSpaceButton targetedButton;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);
    }

    private void Update()
    {
        if (!IsLocalPlayer)
            return;

        targetedButton = null;

        if (playerCamera == null ||
            !playerCamera.isActiveAndEnabled)
            return;

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            targetedButton =
                hit.collider.GetComponentInParent<WorldSpaceButton>();
        }

        if (targetedButton == null)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard[interactKey].wasPressedThisFrame)
        {
            targetedButton.Interact();
        }
    }


    private void OnGUI()
    {
        if (!showPrompt ||
            !IsLocalPlayer ||
            targetedButton == null)
            return;

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.8f,
            2.5f
        );

        float width = 420f * scale;
        float height = 90f * scale;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(32f * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(15, 15, 10, 10)
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        GUI.Box(
            new Rect(
                (Screen.width - width) / 2f,
                Screen.height - height - 280f,
                width,
                height
            ),
            "[E]  START COOKING",
            style
        );
    }
}
