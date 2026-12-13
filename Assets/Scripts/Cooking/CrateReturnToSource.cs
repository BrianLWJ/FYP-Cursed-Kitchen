using UnityEngine;

public class CrateReturnToSource : MonoBehaviour
{
    [Header("Inventories")]
    [SerializeField] private InventoryLink crateInventory = new InventoryLink();      // crate stock
    [SerializeField] private InventoryLink playerInventory = new InventoryLink("Player"); // player

    [Header("Interaction")]
    public KeyCode returnKey = KeyCode.R;   // Press R to return items
    public bool requirePlayerInTrigger = true;

    private bool playerInside;

    private InventoryContainer Crate => crateInventory.Value;
    private InventoryContainer Player => playerInventory.Value;

    private void OnTriggerEnter(Collider other)
    {
        if (!requirePlayerInTrigger) return;

        if (other.CompareTag("Player"))
            playerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!requirePlayerInTrigger) return;

        if (other.CompareTag("Player"))
            playerInside = false;
    }

    private void Update()
    {
        if (requirePlayerInTrigger && !playerInside) return;

        if (Input.GetKeyDown(returnKey))
        {
            ReturnOneStackFromPlayer();
        }
    }

    public void ReturnOneStackFromPlayer()
    {
        if (Crate == null)
        {
            Debug.LogWarning($"CrateReturnToSource on {name}: crateInventory not found.");
            return;
        }

        if (Player == null)
        {
            Debug.LogWarning($"CrateReturnToSource on {name}: playerInventory not found.");
            return;
        }

        if (Player.IsEmpty)
        {
            Debug.Log("Player has no items to return.");
            return;
        }

        var items = Player.Items;
        if (items.Count == 0) return;

        // Example: use the first occupied slot in the player's inventory
        ItemEntry entry = items[0];
        if (entry.itemData == null || entry.amount <= 0)
        {
            Debug.Log("First player slot empty or invalid.");
            return;
        }

        ItemData item = entry.itemData;
        int available = entry.amount;

        // Check how many would fit into the crate
        int fit = Crate.FitCount(item, available);
        if (fit <= 0)
        {
            Debug.Log($"Crate {name}: cannot accept more of {item.displayName} (crate full).");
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
