using UnityEngine;

public class PlayerToCrate : MonoBehaviour
{
    [Header("Inventories")]
    [Tooltip("The crate's stock container.")]
    [SerializeField] private InventoryLink crateInventory = new InventoryLink();

    [Tooltip("The player's inventory container.")]
    [SerializeField] private InventoryLink playerInventory = new InventoryLink("Player");

    [Header("Interaction")]
    public KeyCode returnKey = KeyCode.R;
    public bool requirePlayerInTrigger = true;

    [Tooltip("How many units to try to return per use.")]
    public int returnAmountPerUse = 1;

    private bool playerInside;

    private InventoryContainer Crate => crateInventory.Value;
    private InventoryContainer Player => playerInventory.Value;

    private void OnTriggerEnter(Collider other)
    {
        if (!requirePlayerInTrigger) return;
        if (other.CompareTag("Player"))
            playerInside = true;
        Debug.Log("You are in me");
    }

    private void OnTriggerExit(Collider other)
    {
        if (!requirePlayerInTrigger) return;
        if (other.CompareTag("Player"))
            playerInside = false;
        Debug.Log("You are NOT in me");
    }

    private void Update()
    {
        if (requirePlayerInTrigger && !playerInside) return;

        if (Input.GetKeyDown(returnKey))
        {
            ReturnFromPlayerToCrate();
            Debug.Log("Returning to crate");
        }
    }

    public void ReturnFromPlayerToCrate()
    {
        if (Crate == null)
        {
            Debug.LogWarning($"PlayerToCrate on {name}: crateInventory not found.");
            return;
        }

        if (Player == null)
        {
            Debug.LogWarning($"PlayerToCrate on {name}: playerInventory not found.");
            return;
        }

        if (Player.IsEmpty)
        {
            Debug.Log("Player has no items to return.");
            return;
        }

        var items = Player.Items;
        if (items.Count == 0) return;

        // Example: use the first player slot
        ItemEntry entry = items[0];
        if (entry.itemData == null || entry.amount <= 0)
        {
            Debug.Log("First player slot empty/invalid.");
            return;
        }

        ItemData item = entry.itemData;
        int available = entry.amount;
        int toReturn = Mathf.Min(returnAmountPerUse, available);
        if (toReturn <= 0) return;

        int fit = Crate.FitCount(item, toReturn);
        if (fit <= 0)
        {
            Debug.Log($"Crate {name}: cannot accept more {item.displayName}.");
            return;
        }

        // Remove from player
        int removed = Player.RemoveFromSlot(0, fit);
        if (removed <= 0)
        {
            Debug.Log("Failed to remove items from player.");
            return;
        }

        // Add to crate
        int leftover = Crate.Add(item, removed);
        int actuallyAdded = removed - leftover;

        if (actuallyAdded > 0)
        {
            Debug.Log($"Player returned {actuallyAdded} x {item.displayName} to crate {name}.");
        }
    }
}
