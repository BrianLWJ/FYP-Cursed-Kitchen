using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PhotonView))]
public class CustomerInteractor : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 3f;

    [Header("UI")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField] private Font uiFont;

    [Header("Serving")]
    [SerializeField] private PlayerHotbar hotbar;
    [SerializeField] private Key serveKey = Key.E;

    [Tooltip("Finished dishes allowed by this player's interaction UI.")]
    [SerializeField] private FoodSO[] acceptedDishes;

    [SerializeField] private PlayerWarningPopup warningPopup;

    private CustomerController target;
    private CustomerController visualTarget;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();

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
            UpdateOrderVisual();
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
            target = hit.collider.GetComponentInParent<CustomerController>();
        }

        UpdateOrderVisual();

        Keyboard keyboard = Keyboard.current;

        if (target != null &&
            keyboard != null &&
            keyboard[serveKey].wasPressedThisFrame)
        {
            TryServeFood();
        }
    }

    private void TryServeFood()
    {
        if (target == null || hotbar == null)
            return;

        if (target.State != CustomerController.CustomerState.WaitingForOrder &&
            target.State != CustomerController.CustomerState.WaitingForFood)
        {
            return;
        }

        ItemEntry selected = hotbar.SelectedEntry;

        if (selected == null ||
            selected.itemData == null ||
            selected.amount <= 0)
        {
            ShowMessage("Select a finished dish to serve.");
            return;
        }

        FoodSO food = selected.itemData as FoodSO;

        if (food == null || !IsAcceptedDish(food))
        {
            ShowMessage("Customers can only receive finished dishes.");
            return;
        }

        target.RequestServe(food, hotbar.SelectedIndex, photonView.ViewID);
    }

    private bool IsAcceptedDish(FoodSO food)
    {
        if (acceptedDishes == null)
            return false;

        foreach (FoodSO dish in acceptedDishes)
        {
            if (dish == food)
                return true;
        }

        return false;
    }

    public void ShowServeFeedback(bool success, bool correct)
    {
        if (!IsLocalPlayer)
            return;

        if (!success)
        {
            ShowMessage(
                "Unable to serve. The customer may already be receiving food.");
            return;
        }

        // Wrong dish successfully accepted: increase aggression
        if (!correct && OrderEvaluation.Instance != null)
        {
            OrderEvaluation.Instance.ApplyWrongDishPenalty();
        }

        ShowMessage(correct
            ? "Correct dish! Thank you!"
            : "That wasn't what I ordered...");
    }

    private void ShowMessage(string message)
    {
        if (warningPopup != null)
            warningPopup.Show(message);
        else
            Debug.Log(message, this);
    }

    private void UpdateOrderVisual()
    {
        if (visualTarget != null && visualTarget != target)
            visualTarget.SetOrderVisualVisible(false);

        visualTarget = target;

        if (visualTarget != null)
            visualTarget.SetOrderVisualVisible(true);
    }

    private void OnDisable()
    {
        if (visualTarget != null)
            visualTarget.SetOrderVisualVisible(false);

        visualTarget = null;
        target = null;
    }

    private void OnGUI()
    {
        if (!showPrompt ||
            !IsLocalPlayer ||
            target == null ||
            !target.HasOrder)
        {
            return;
        }

        RecipeSO dish = target.DesiredDish;
        FoodSO resultItem = dish != null ? dish.resultItem : null;

        string dishName = resultItem != null
            ? resultItem.displayName
            : "Unknown dish";

        string message;

        switch (target.State)
        {
            case CustomerController.CustomerState.WaitingForOrder:
            case CustomerController.CustomerState.WaitingForFood:
                message =
                    $"Customer wants: {dishName}\n" +
                    $"[{serveKey}] Give selected dish";
                break;

            case CustomerController.CustomerState.Eating:
                message = "Customer is eating...";
                break;

            default:
                return;
        }

        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 2f);
        float width = Mathf.Min(500f * scale, Screen.width - 40f);

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(24f * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(15, 15, 12, 12)
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        float height = Mathf.Max(
            80f * scale,
            style.CalcHeight(new GUIContent(message), width));

        Rect panel = new Rect(
            (Screen.width - width) / 2f,
            Screen.height * 0.25f,
            width,
            height);

        GUI.Box(panel, message, style);
    }
}
