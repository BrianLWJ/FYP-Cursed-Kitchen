using UnityEngine;

public class CrateInventorySource : MonoBehaviour
{
    [Header("Crate Inventory")]
    [SerializeField] private InventoryLink crateInventory = new InventoryLink(); // link to this crate's container
    [SerializeField] private InventoryLink playerInventory = new InventoryLink("Player");

    [Header("Interactions")]
    public KeyCode useKey = KeyCode.E;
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

        if (Input.GetKeyDown(useKey))
        {
            TryTakeOneStack();
        }
    }

    /// <summary>
    /// Take ONE stack (or portion) of whatever is in the first slot of the crate and move it to the player.
    /// You can customize this to be per item type, etc.
    /// </summary>
    public void TryTakeOneStack()
    {
        if (Crate == null)
        {
            Debug.LogWarning($"CrateInventorySource on {name}: crateInventory not found.");
            return;
        }

        if (Player == null)
        {
            Debug.LogWarning($"CrateInventorySource on {name}: playerInventory not found.");
            return;
        }

        if (Crate.IsEmpty)
        {
            Debug.Log($"Crate {name}: no items in crate inventory.");
            return;
        }

        // Example: take from slot 0
        var items = Crate.Items;
        if (items.Count == 0) return;

        ItemEntry entry = items[0];
        if (entry.itemData == null || entry.amount <= 0)
        {
            Debug.Log($"Crate {name}: first slot empty or invalid.");
            return;
        }

        ItemData item = entry.itemData;
        int available = entry.amount;

        // How many could fit in player inventory?
        int fit = Player.FitCount(item, available);
        if (fit <= 0)
        {
            Debug.Log($"Crate {name}: player inventory full for {item.displayName}.");
            return;
        }

        // Add to player
        int leftover = Player.Add(item, fit);
        int actuallyAdded = fit - leftover;

        if (actuallyAdded > 0)
        {
            // Remove from crate
            Crate.RemoveFromSlot(0, actuallyAdded);
            Debug.Log($"Crate {name}: gave {actuallyAdded} x {item.displayName} to player.");
        }
    }
}
