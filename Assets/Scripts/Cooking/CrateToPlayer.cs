using UnityEngine;

public class CrateToPlayer : MonoBehaviour
{
    [Header("Inventories")]
    [Tooltip("The crate's stock container (e.g. this crate's InventoryContainer).")]
    [SerializeField] private InventoryLink crateInventory = new InventoryLink();

    [Tooltip("The player's inventory container.")]
    [SerializeField] private InventoryLink playerInventory = new InventoryLink("Player");

    [Header("Interaction")]
    public KeyCode useKey = KeyCode.E;
    public bool requirePlayerInTrigger = true;
    public int giveAmountPerUse = 1;

    private bool playerInside;

    private InventoryContainer Crate => crateInventory.Value;
    private InventoryContainer Player => playerInventory.Value;

    private void OnTriggerEnter(Collider other)
    {
        if (!requirePlayerInTrigger) return;
        if (other.CompareTag("Player"))
        {
            playerInside = true;
            Debug.Log($"[CrateToPlayer] Player entered crate trigger on {name}");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!requirePlayerInTrigger) return;
        if (other.CompareTag("Player"))
        {
            playerInside = false;
            Debug.Log($"[CrateToPlayer] Player left crate trigger on {name}");
        }
    }

    private void Update()
    {
        if (requirePlayerInTrigger && !playerInside) return;

        if (Input.GetKeyDown(useKey))
        {
            Debug.Log($"[CrateToPlayer] {useKey} pressed near crate {name}");
            TryGiveFromCrateToPlayer();
        }
    }

    public void TryGiveFromCrateToPlayer()
    {
        Debug.Log($"[CrateToPlayer] TryGiveFromCrateToPlayer called on {name}");

        if (Crate == null)
        {
            Debug.LogWarning($"[CrateToPlayer] crateInventory.Value is null on {name}. Check containerId / reference.");
            return;
        }

        if (Player == null)
        {
            Debug.LogWarning($"[CrateToPlayer] playerInventory.Value is null on {name}. Check 'Player' InventoryContainer.");
            return;
        }

        Debug.Log($"[CrateToPlayer] Before: Crate UsedSlots={Crate.UsedSlots}, TotalItems={Crate.TotalItems}; Player UsedSlots={Player.UsedSlots}, TotalItems={Player.TotalItems}");

        if (Crate.IsEmpty)
        {
            Debug.Log($"[CrateToPlayer] Crate {name}: crate inventory empty.");
            return;
        }

        var items = Crate.Items;
        if (items.Count == 0)
        {
            Debug.Log("[CrateToPlayer] Crate.Items.Count == 0, but IsEmpty was false. Unexpected.");
            return;
        }

        ItemEntry entry = items[0];
        if (entry.itemData == null || entry.amount <= 0)
        {
            Debug.Log($"[CrateToPlayer] First crate slot empty/invalid on {name}.");
            return;
        }

        ItemData item = entry.itemData;
        int available = entry.amount;
        int toGive = Mathf.Min(giveAmountPerUse, available);
        Debug.Log($"[CrateToPlayer] Crate {name} first slot: {item.displayName} x{available}, trying to give {toGive}.");

        if (toGive <= 0) return;

        int fit = Player.FitCount(item, toGive);
        Debug.Log($"[CrateToPlayer] Player can fit {fit} of {item.displayName}.");

        if (fit <= 0)
        {
            Debug.Log($"[CrateToPlayer] Crate {name}: player inventory full for {item.displayName}.");
            return;
        }

        int removed = Crate.RemoveFromSlot(0, fit);
        Debug.Log($"[CrateToPlayer] Removed {removed} from crate.");

        if (removed <= 0)
        {
            Debug.Log($"[CrateToPlayer] Crate {name}: failed to remove {item.displayName} from crate.");
            return;
        }

        int leftover = Player.Add(item, removed);
        int actuallyAdded = removed - leftover;

        Debug.Log($"[CrateToPlayer] Tried to add {removed} to player, leftover={leftover}, actuallyAdded={actuallyAdded}.");

        if (actuallyAdded > 0)
        {
            Debug.Log($"[CrateToPlayer] Crate {name}: gave {actuallyAdded} x {item.displayName} to player.");
        }

        Debug.Log($"[CrateToPlayer] After: Crate UsedSlots={Crate.UsedSlots}, TotalItems={Crate.TotalItems}; Player UsedSlots={Player.UsedSlots}, TotalItems={Player.TotalItems}");
    }
}
