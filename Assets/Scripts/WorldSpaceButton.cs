
using UnityEngine;

public class WorldSpaceButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaitingRoomManager waitingRoomManager;

    public void Interact()
    {
        if (waitingRoomManager == null)
        {
            Debug.LogError("[WorldSpaceButton] WaitingRoomManager not assigned!");
            return;
        }

        Debug.Log("[WorldSpaceButton] Start Cooking button interacted!");

        // Let WaitingRoomManager handle master check,
        // warning message and scene loading.
        waitingRoomManager.StartCooking();
    }
}
