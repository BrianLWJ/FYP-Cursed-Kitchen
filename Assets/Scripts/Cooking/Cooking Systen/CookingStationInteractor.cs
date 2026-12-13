using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PhotonView))]
public class CookingStationInteractor : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerHotbar hotbar;

    [Header("Interaction")]
    [SerializeField] private float reachDistance = 3f;
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private Key workKey = Key.F;
    [SerializeField] private Key removeKey = Key.R;

    [Header("Interaction UI")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField] private PlayerWarningPopup warningPopup;

    [Header("UI")]
    [SerializeField] private Font uiFont;

    private ArcadeCookingStation target;
    private ArcadeCookingStation lastTarget;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private void Awake()
    {
        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (warningPopup == null)
            warningPopup = GetComponent<PlayerWarningPopup>();
    }

    private void Update()
    {
        target = null;

        if (!IsLocalPlayer ||
            playerCamera == null ||
            !playerCamera.isActiveAndEnabled)
        {
            ClearHighlight();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            reachDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            target =
                hit.collider.GetComponentInParent<ArcadeCookingStation>();
        }

        UpdateStationHighlight();

        Keyboard keyboard = Keyboard.current;

        if (target == null || keyboard == null)
            return;

        if (keyboard[useKey].wasPressedThisFrame)
        {
            // If the station has a ready output, E means "collect result".
            // Do NOT validate the hotbar here.
            if (target.HasReadyOutput)
            {
                target.RequestUse(null);
                return;
            }
            // Otherwise we're placing an ingredient: validate selected slot.
            ItemEntry selected = hotbar != null
                ? hotbar.SelectedEntry
                : null;

            ItemData item =
                selected != null && selected.amount > 0
                    ? selected.itemData
                    : null;
            if (item == null)
            {
                warningPopup?.Show("No ingredient in the selected slot.");
                return;
            }
            // Local early check: can this station ever accept this ingredient?
            if (!target.CanAcceptIngredient(item.Id))
            {
                warningPopup?.Show("That ingredient can't be used at this station.");
                return;
            }
            target.RequestUse(item);
        }
        else if (keyboard[workKey].wasPressedThisFrame)
        {
            target.RequestWork();
        }
        else if (keyboard[removeKey].wasPressedThisFrame)
        {
            target.RequestRemoveLast();
        }
    }

    private void UpdateStationHighlight()
    {
        if (lastTarget == target)
            return;

        ClearHighlight();

        if (target == null)
            return;

        SimpleHighlighter highlighter =
            target.GetComponent<SimpleHighlighter>();

        if (highlighter != null)
            highlighter.SetHighlighted(true);

        lastTarget = target;
    }

    private void ClearHighlight()
    {
        if (lastTarget != null)
        {
            SimpleHighlighter highlighter =
                lastTarget.GetComponent<SimpleHighlighter>();

            if (highlighter != null)
                highlighter.SetHighlighted(false);
        }

        lastTarget = null;
    }

    private void OnDisable()
    {
        ClearHighlight();
        target = null;
    }

    private void OnGUI()
    {
        if (!showPrompt ||
            !IsLocalPlayer ||
            target == null)
        {
            return;
        }

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.7f,
            2f);

        float width = Mathf.Min(
            900f * scale,
            Screen.width - 40f);

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(25f * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(18, 18, 14, 14)
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        string message =
            $"{target.name}\n\n" +
            target.GetStatus(
                useKey.ToString(),
                workKey.ToString(),
                removeKey.ToString());

        float height = Mathf.Max(
            150f * scale,
            style.CalcHeight(
                new GUIContent(message),
                width));

        Rect panel = new Rect(
            (Screen.width - width) / 2f,
            Screen.height - height - 30f,
            width,
            height);

        GUI.Box(panel, message, style);
    }
}