
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PhotonView))]
public class CrateInteractor : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private Key takeKey = Key.E;
    [SerializeField] private Key putBackKey = Key.F;

    [Header("Deposit")]
    [Min(1)]
    [SerializeField] private int depositAmount = 1;

    [Header("UI")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField] private Font uiFont;

    private CrateExtractor targetedCrate;
    private CrateExtractor lastCrate;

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

        targetedCrate = null;

        if (playerCamera == null ||
            !playerCamera.isActiveAndEnabled)
        {
            UpdateHighlight();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            targetedCrate =
                hit.collider.GetComponentInParent<CrateExtractor>();
        }

        UpdateHighlight();

        if (targetedCrate == null)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard[takeKey].wasPressedThisFrame)
        {
            TryTakeFromCrate();
        }

        if (keyboard[putBackKey].wasPressedThisFrame)
        {
            TryPutBackIntoCrate();
        }
    }

    // --------------------------------------------------
    // EXTRACT
    // --------------------------------------------------

    private void TryTakeFromCrate()
    {
        if (targetedCrate == null)
            return;

        bool success = targetedCrate.Extract();

        if (success)
        {
            Debug.Log(
                $"[CrateInteractor] Successfully extracted from {targetedCrate.name}.");
        }
        else
        {
            Debug.Log(
                $"[CrateInteractor] Extraction failed at {targetedCrate.name}.");
        }
    }

    // --------------------------------------------------
    // DEPOSIT
    // --------------------------------------------------

    private void TryPutBackIntoCrate()
    {
        if (targetedCrate == null)
            return;

        int deposited = targetedCrate.Deposit(depositAmount);

        if (deposited > 0)
        {
            Debug.Log(
                $"[CrateInteractor] Successfully deposited {deposited} items into {targetedCrate.name}.");
        }
        else
        {
            Debug.Log(
                $"[CrateInteractor] Could not deposit items into {targetedCrate.name}.");
        }
    }

    // --------------------------------------------------
    // HIGHLIGHT
    // --------------------------------------------------

    private void UpdateHighlight()
    {
        if (lastCrate != null && lastCrate != targetedCrate)
        {
            SimpleHighlighter oldHighlighter =
                lastCrate.GetComponent<SimpleHighlighter>();

            if (oldHighlighter != null)
                oldHighlighter.SetHighlighted(false);

            lastCrate = null;
        }

        if (targetedCrate != null && lastCrate != targetedCrate)
        {
            SimpleHighlighter newHighlighter =
                targetedCrate.GetComponent<SimpleHighlighter>();

            if (newHighlighter != null)
                newHighlighter.SetHighlighted(true);

            lastCrate = targetedCrate;
        }
    }

    // --------------------------------------------------
    // UI
    // --------------------------------------------------

    private void OnGUI()
    {
        if (!showPrompt ||
            !IsLocalPlayer ||
            targetedCrate == null)
            return;

        int available =
            targetedCrate.GetAvailableAmount();

        int playerAmount =
            targetedCrate.GetPlayerItemAmount();

        bool canExtract =
            targetedCrate.CanExtract();

        bool canDeposit =
            targetedCrate.CanDeposit();

        string extractStatus = canExtract
            ? "Ready"
            : "Unavailable";

        string depositStatus = canDeposit
            ? "Ready"
            : "Unavailable";

        string message =
            $"[E] Extract\n" +
            $"Stock: {available} | {extractStatus}\n\n" +
            $"[F] Put Back\n" +
            $"Deposit: {depositStatus}";

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.7f,
            2f);

        float width = 340f * scale;
        float height = 155f * scale;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(18f * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        GUI.Box(
            new Rect(
                (Screen.width - width) / 2f,
                Screen.height - height - 200f,
                width,
                height),
            message,
            style);
    }

    // --------------------------------------------------
    // CLEANUP
    // --------------------------------------------------

    private void OnDisable()
    {
        if (lastCrate != null)
        {
            SimpleHighlighter highlighter =
                lastCrate.GetComponent<SimpleHighlighter>();

            if (highlighter != null)
                highlighter.SetHighlighted(false);
        }

        lastCrate = null;
        targetedCrate = null;
    }
}
