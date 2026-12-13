
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class UniversalCrateDisposal : MonoBehaviour
{
    [Header("Inventory References")]
    [SerializeField] private string playerInventoryId = "Player";
    [SerializeField] private string permanentInventoryId = "Permanent";

    [Header("Manual Disposal")]
    [SerializeField] private bool allowDisposal = true;

    [Min(1)]
    [SerializeField] private int maxItemsPerTransfer = 100;

    [SerializeField] private bool depositAllItems = true;

    [Header("Dropped Item Auto Deposit")]
    [SerializeField] private bool autoDepositDroppedItems = true;

    [SerializeField] private bool destroyDroppedObjectAfterDeposit = true;

    [Header("Debug")]
    [SerializeField] private bool showDebugMessages = true;

    private InventoryContainer playerInventory;
    private InventoryContainer permanentInventory;

    private readonly List<ItemEntry> itemTotals =
        new List<ItemEntry>();

    private readonly HashSet<GameObject> processingDroppedItems =
        new HashSet<GameObject>();

    public bool CanDispose =>
        allowDisposal &&
        GetPlayerItemCount() > 0 &&
        GetPermanentCapacity() > 0;

    private void Awake()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    private void Start()
    {
        ConnectInventories();
    }

    private void ConnectInventories()
    {
        if (playerInventory == null)
            playerInventory = InventoryContainer.Get(playerInventoryId);

        if (permanentInventory == null)
            permanentInventory = InventoryContainer.Get(permanentInventoryId);
    }

    // ==================================================
    // MANUAL DEPOSIT
    // ==================================================

    public int DisposeAll()
    {
        if (!allowDisposal)
            return 0;

        ConnectInventories();

        if (playerInventory == null || permanentInventory == null)
        {
            Debug.LogWarning(
                "[UniversalCrateDisposal] Inventories not found.",
                this);

            return 0;
        }

        playerInventory.GetTotals(itemTotals);

        int totalDeposited = 0;

        foreach (ItemEntry entry in itemTotals)
        {
            if (entry == null || entry.itemData == null)
                continue;

            int deposited = DisposeItem(
                entry.itemData,
                entry.amount);

            totalDeposited += deposited;

            if (!depositAllItems)
                break;
        }

        if (showDebugMessages && totalDeposited > 0)
        {
            Debug.Log(
                $"[UniversalCrateDisposal] Deposited {totalDeposited} items.",
                this);
        }

        return totalDeposited;
    }

    // ==================================================
    // DEPOSIT SPECIFIC ITEM
    // ==================================================

    public int DisposeItem(ItemData item, int requestedAmount)
    {
        if (!allowDisposal ||
            item == null ||
            requestedAmount <= 0)
            return 0;

        ConnectInventories();

        if (playerInventory == null || permanentInventory == null)
            return 0;

        int available = playerInventory.Count(item);

        int amount = Mathf.Min(
            requestedAmount,
            available);

        amount = Mathf.Min(
            amount,
            maxItemsPerTransfer);

        int fit = permanentInventory.FitCount(item, amount);

        amount = Mathf.Min(amount, fit);

        if (amount <= 0)
            return 0;

        // Add to Permanent first.
        int leftover = permanentInventory.Add(item, amount);

        int accepted = amount - leftover;

        if (accepted <= 0)
            return 0;

        // Remove only accepted items from Player.
        bool removed = playerInventory.Remove(item, accepted);

        if (!removed)
        {
            permanentInventory.Remove(item, accepted);

            Debug.LogWarning(
                "[UniversalCrateDisposal] Deposit failed. Rollback performed.",
                this);

            return 0;
        }

        if (showDebugMessages)
        {
            Debug.Log(
                $"[UniversalCrateDisposal] Deposited {accepted}x {item.displayName}.",
                this);
        }

        return accepted;
    }

    // ==================================================
    // AUTOMATIC DROPPED ITEM DEPOSIT
    // ==================================================


    private void OnTriggerEnter(Collider other)
    {
        if (!autoDepositDroppedItems || !allowDisposal)
            return;

        WorldItem worldItem =
            other.GetComponentInParent<WorldItem>();

        if (worldItem == null)
            return;

        // Get item information from the existing WorldItem.
        ItemData item = worldItem.Item;
        int amount = worldItem.Amount;

        if (item == null || amount <= 0)
            return;

        int deposited = DepositDroppedItem(item, amount);

        if (deposited <= 0)
            return;

        int remaining = amount - deposited;

        if (remaining <= 0)
        {
            Destroy(worldItem.gameObject);
        }
        else
        {
            worldItem.Setup(item, remaining);
        }
    }

    private int DepositDroppedItem(ItemData item, int requestedAmount)
    {
        if (!allowDisposal || item == null || requestedAmount <= 0)
            return 0;

        ConnectInventories();

        if (permanentInventory == null)
            return 0;

        int amount = Mathf.Min(requestedAmount, maxItemsPerTransfer);

        int fit = permanentInventory.FitCount(item, amount);

        amount = Mathf.Min(amount, fit);

        if (amount <= 0)
            return 0;

        int leftover = permanentInventory.Add(item, amount);

        int deposited = amount - leftover;

        if (showDebugMessages && deposited > 0)
        {
            Debug.Log(
                $"[UniversalCrateDisposal] Automatically deposited {deposited}x {item.displayName}.",
                this);
        }

        return deposited;
    }


    // ==================================================
    // INFORMATION
    // ==================================================

    public int GetPlayerItemCount()
    {
        ConnectInventories();

        return playerInventory != null
            ? playerInventory.TotalItems
            : 0;
    }

    public int GetPermanentCapacity()
    {
        ConnectInventories();

        if (permanentInventory == null)
            return 0;

        if (playerInventory == null)
            return 0;

        playerInventory.GetTotals(itemTotals);

        int capacity = 0;

        foreach (ItemEntry entry in itemTotals)
        {
            if (entry == null || entry.itemData == null)
                continue;

            int amount = Mathf.Min(
                entry.amount,
                maxItemsPerTransfer);

            capacity += permanentInventory.FitCount(
                entry.itemData,
                amount);
        }

        return capacity;
    }

    // ==================================================
    // SETTINGS
    // ==================================================

    public void SetDisposalEnabled(bool enabled)
    {
        allowDisposal = enabled;
    }

    public void SetAutomaticDepositEnabled(bool enabled)
    {
        autoDepositDroppedItems = enabled;
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();

        if (box == null)
            return;

        Gizmos.color = Color.green;

        Matrix4x4 oldMatrix = Gizmos.matrix;

        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.DrawWireCube(
            box.center,
            box.size);

        Gizmos.matrix = oldMatrix;
    }
}
