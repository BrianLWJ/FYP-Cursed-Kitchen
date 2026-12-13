using UnityEngine;

public class HingeDoorInteractor : MonoBehaviour
{
    public Camera mainCamera;
    public float interactDistance = 3f;
    public KeyCode interactKey = KeyCode.F;
    public bool showDebugRay = false;

    private FridgeDoorHinge lastDoor;

    private void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }


    private void Update()
    {
        // Per-frame highlight check
        UpdateDoorHighlight();

        if (Input.GetKeyDown(interactKey))
        {
            Debug.Log("[Door] Interact key pressed.");

            if (mainCamera == null)
            {
                Debug.LogWarning("[Door] No camera assigned.");
                return;
            }

            Debug.Log($"[Door] Using camera: {mainCamera.name}", mainCamera);

            TryInteract();
        }
    }

    private void TryInteract()
    {
        Ray ray = mainCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));

        // Visible in Scene view with Gizmos enabled for 2 seconds.
        Debug.DrawRay(
            ray.origin,
            ray.direction * interactDistance,
            Color.green,
            2f);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            Debug.Log(
                $"[Door] Hit: {hit.collider.name}, distance: {hit.distance:F2}",
                hit.collider);

            FridgeDoorHinge door =
                hit.collider.GetComponentInParent<FridgeDoorHinge>();

            if (door != null)
            {
                Debug.Log($"[Door] Found hinge script on {door.name}. Requesting toggle.", door);
                door.RequestToggle();
            }
            else
            {
                Debug.LogWarning("[Door] Hit object has no FridgeDoorHinge in its parent hierarchy.");
            }
        }
        else
        {
            Debug.Log("[Door] Raycast hit nothing within reach.");
        }
    }

    private void UpdateDoorHighlight()
    {
        if (mainCamera == null)
            return;

        Ray ray = mainCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));

        FridgeDoorHinge hitDoor = null;

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            hitDoor = hit.collider.GetComponentInParent<FridgeDoorHinge>();
        }

        // Turn off previous door if changed
        if (lastDoor != null && lastDoor != hitDoor)
        {
            SimpleHighlighter h = lastDoor.GetComponent<SimpleHighlighter>();
            if (h != null)
                h.SetHighlighted(false);
            lastDoor = null;
        }

        // Turn on highlight for new door
        if (hitDoor != null && lastDoor != hitDoor)
        {
            SimpleHighlighter h = hitDoor.GetComponent<SimpleHighlighter>();
            if (h != null)
                h.SetHighlighted(true);
            lastDoor = hitDoor;
        }
    }
    
}