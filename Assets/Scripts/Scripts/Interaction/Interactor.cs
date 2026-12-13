using UnityEngine;
using UnityEngine.InputSystem;

public interface IInteractable
{
    public void Interact();
}

public class Interactor : MonoBehaviour
{
    [Header("Interactor Settings")]
    public Transform InteractorSource;
    public float InteractRange = 3f;

    [Tooltip("Untick the Player layer so the ray doesn't hit yourself.")]
    public LayerMask interactMask = ~0;

    [Tooltip("Optional: plays the hand 'use' pose when you interact.")]
    [SerializeField] private PlayerHands hands;

    private PlayerInput playerInput;
    private InputAction interactAction;

    void Awake()
    {
        playerInput = GetComponent<PlayerInput>();

        if (playerInput != null)
        {
            interactAction = playerInput.actions["Interact"];
        }
        else
        {
            Debug.LogWarning("PlayerInput component missing on Interactor GameObject.");
        }
    }

    void OnEnable()
    {
        if (interactAction != null)
        {
            interactAction.performed += OnInteract;
            interactAction.Enable();
        }
    }

    void OnDisable()
    {
        if (interactAction != null)
        {
            interactAction.performed -= OnInteract;
            interactAction.Disable();
        }
    }

    private void OnInteract(InputAction.CallbackContext context)
    {
        Ray ray = new Ray(InteractorSource.position, InteractorSource.forward);

        if (Physics.Raycast(
                ray,
                out RaycastHit hitInfo,
                InteractRange,
                interactMask,
                QueryTriggerInteraction.Ignore))
        {
            IInteractable interactObj =
                hitInfo.collider.GetComponentInParent<IInteractable>();

            if (interactObj != null)
            {
                interactObj.Interact();

                if (hands != null)
                    hands.PlayUse();
            }
        }
    }
}
