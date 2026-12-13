using UnityEngine;

public class CrateInventoryDispenser : MonoBehaviour
{
    [Header("Item & Stock")]
    [Tooltip("What item this crate dispenses (e.g. a FoodSO).")]
    public ItemData itemToGive;

    [Tooltip("How many items the crate starts with.")]
    public int startingStock = 10;

    [Tooltip("Optional cap on stock. 0 = no maximum.")]
    public int maxStock = 0;

    [Tooltip("How many items are given each time the player uses the crate.")]
    public int giveAmountPerUse = 1;

    [Header("Target Inventory")]
    [Tooltip("Which inventory receives items from this crate (e.g. 'Player').")]
    [SerializeField] private InventoryLink targetInventory = new InventoryLink("Player");

    [Header("Interaction")]
    [Tooltip("Optional: auto-give once when player enters trigger.")]
    public bool autoGiveOnEnter = false;

    private int currentStock;
    private bool playerNearby;

    public int CurrentStock => currentStock;

    private void Awake()
    {
        currentStock = Mathf.Max(0, startingStock);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = true;
            Debug.Log($"Player near crate {name}. Stock: {currentStock}");

            if (autoGiveOnEnter)
            {
                TryGiveToInventory();
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerNearby = false;
            Debug.Log($"Player left crate {name}.");
        }
    }

    /// <summary>
    /// Call this from input (e.g. when player presses a key) to give items.
    /// </summary>
    public bool TryGiveToInventory()
    {
        if (itemToGive == null)
        {
            Debug.LogWarning($"Crate {name}: no ItemData assigned.");
            return false;
        }

        InventoryContainer inv = targetInventory.Value;
        if (inv == null)
        {
            Debug.LogWarning($"Crate {name}: target inventory not found.");
            return false;
        }

        if (currentStock <= 0)
        {
            Debug.Log($"Crate {name}: out of stock.");
            return false;
        }

        int amountToGive = Mathf.Min(giveAmountPerUse, currentStock);
        if (amountToGive <= 0) return false;

        // Check how many would fit
        int fit = inv.FitCount(itemToGive, amountToGive);
        if (fit <= 0)
        {
            Debug.Log($"Crate {name}: target inventory full, cannot add {itemToGive.displayName}.");
            return false;
        }

        int leftover = inv.Add(itemToGive, fit);
        int actuallyAdded = fit - leftover;

        if (actuallyAdded > 0)
        {
            currentStock -= actuallyAdded;
            Debug.Log($"Crate {name}: gave {actuallyAdded} x {itemToGive.displayName}. Stock now {currentStock}.");
            return true;
        }

        return false;
    }

    /// <summary>Adds stock (e.g. called by your friend's system).</summary>
    public void AddStock(int amount)
    {
        if (amount <= 0) return;

        currentStock += amount;
        if (maxStock > 0)
            currentStock = Mathf.Min(currentStock, maxStock);

        Debug.Log($"Crate {name}: stock increased by {amount}. New stock: {currentStock}");
    }

    /// <summary>Sets stock to an exact amount.</summary>
    public void SetStock(int amount)
    {
        currentStock = Mathf.Max(0, amount);
        if (maxStock > 0)
            currentStock = Mathf.Min(currentStock, maxStock);

        Debug.Log($"Crate {name}: stock set to {currentStock}");
    }
}

