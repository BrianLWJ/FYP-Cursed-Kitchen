

using UnityEngine;

public class CrateUseOnKey : MonoBehaviour
{
    public CrateInventoryDispenser dispenser;
    public KeyCode useKey = KeyCode.E;

    private bool playerInside;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            playerInside = true;
        Debug.Log("You are in me");

    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            playerInside = false;
        Debug.Log("You are NOT in me");
    }

    private void Update()
    {
        if (playerInside && Input.GetKeyDown(useKey))
        {
            dispenser.TryGiveToInventory();
            Debug.Log("Attempting to Dispense");
        }
    }
}
