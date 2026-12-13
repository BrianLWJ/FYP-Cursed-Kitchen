
using UnityEngine;

/// <summary>
/// Put on the exit door/hatch (with a non-trigger Collider).
/// Automatically finds LocationRun.
/// Shows "E to leave" while the local player looks at it.
/// </summary>
public class ExitPoint : MonoBehaviour, IInteractable
{
    [Header("Location Run")]
    [SerializeField] private LocationRun run;

    [Header("Prompt")]
    [SerializeField] private string promptText = "E to leave";

    [Tooltip("How close the player must be.")]
    [SerializeField, Min(0.5f)] private float lookDistance = 3f;

    [SerializeField] private LayerMask lookMask = ~0;

    [SerializeField, Min(8)] private int fontSize = 26;

    [SerializeField, Range(0f, 1f)]
    private float screenHeight = 0.6f;

    private bool looking;
    private GUIStyle style;
    private GUIStyle shadowStyle;

    // ---------------- LIFECYCLE ----------------

    private void Awake()
    {
        FindLocationRun();
    }

    private void Start()
    {
        if (run == null)
            FindLocationRun();
    }

    private void FindLocationRun()
    {
        if (run != null)
            return;

        run = FindFirstObjectByType<LocationRun>();

        if (run != null)
        {
            Debug.Log(
                "[ExitPoint] Successfully found LocationRun: " +
                run.gameObject.name, this);
        }
        else
        {
            Debug.LogError(
                "[ExitPoint] Could not find LocationRun in the scene!",
                this);
        }
    }

    // ---------------- INTERACTION ----------------

    public void Interact()
    {
        if (run == null)
            FindLocationRun();

        if (run != null)
            run.Extract();
        else
            Debug.LogError(
                "[ExitPoint] Cannot extract: LocationRun is missing.",
                this);
    }

    // ---------------- LOOK DETECTION ----------------

    private void Update()
    {
        if (run == null)
            FindLocationRun();

        looking = IsPlayerLookingAtMe();
    }

    private void OnDisable()
    {
        looking = false;
    }

    private bool IsPlayerLookingAtMe()
    {
        if (run == null)
            return false;

        Camera cam = Camera.main;

        if (cam == null || !cam.enabled)
            return false;

        // Dead players cannot leave.
        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player != null && player.IsLocal && player.IsDead)
                return false;
        }

        Ray ray = cam.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f));

        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            lookDistance,
            lookMask,
            QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // Accept this object and its children.
        return hit.collider.transform == transform ||
               hit.collider.transform.IsChildOf(transform);
    }

    // ---------------- PROMPT ----------------

    private void OnGUI()
    {
        if (!looking)
            return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold
            };

            style.normal.textColor = Color.white;

            shadowStyle = new GUIStyle(style);
            shadowStyle.normal.textColor = Color.black;
        }

        Rect rect = new Rect(
            0f,
            Screen.height * screenHeight,
            Screen.width,
            50f);

        GUI.Label(
            new Rect(rect.x + 2f, rect.y + 2f,
                rect.width, rect.height),
            promptText,
            shadowStyle);

        GUI.Label(rect, promptText, style);
    }
}
