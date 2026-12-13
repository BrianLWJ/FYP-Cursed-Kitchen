
using UnityEngine;

public class CrateExtractor : MonoBehaviour
{
    [Header("Inventory Source")]
    [SerializeField] private InventoryContainer sourceInventory;
    [SerializeField] private string inventoryId = "Permanent";

    [Header("Player Inventory")]
    [SerializeField]
    private InventoryLink playerInventory =
        new InventoryLink("Player");

    [Header("Item to Extract")]
    [SerializeField] private ItemData requiredItem;

    [Header("Extraction Settings")]
    [Min(1)]
    [SerializeField] private int extractAmount = 1;

    [SerializeField] private bool allowExtraction = true;

    [Header("Deposit Settings")]
    [SerializeField] private bool allowDeposit = true;

    [Min(1)]
    [SerializeField] private int maxDepositAmount = 100;

    [Header("Optional Output")]
    [SerializeField] private Transform outputPoint;
    [SerializeField] private GameObject outputPrefab;

    [Header("Debug")]
    [SerializeField] private bool showDebugMessages = true;

    private InventoryContainer Player => playerInventory.Value;

    // The exact ScriptableObject this crate produces.
    public ItemData OutputItem => requiredItem;

    private void Start()
    {
        ConnectInventory();
    }

    private void ConnectInventory()
    {
        if (sourceInventory != null)
            return;

        sourceInventory = InventoryContainer.Get(inventoryId);

        if (sourceInventory != null && showDebugMessages)
        {
            Debug.Log(
                $"[CrateExtractor] Connected to {sourceInventory.Id}",
                this);
        }
    }

    private void Update()
    {
        if (sourceInventory == null)
            ConnectInventory();
    }

    // --------------------------------------------------
    // EXTRACT FROM PERMANENT
    // --------------------------------------------------

    public bool Extract()
    {
        if (!allowExtraction)
            return false;

        ConnectInventory();

        InventoryContainer player = Player;

        if (sourceInventory == null || player == null)
            return false;

        if (requiredItem == null)
            return false;

        int amount = Mathf.Max(1, extractAmount);

        int available = sourceInventory.Count(requiredItem);

        if (available < amount)
        {
            Debug.Log(
                $"[CrateExtractor] Not enough {requiredItem.displayName}. Available: {available}",
                this);

            return false;
        }

        int fit = player.FitCount(requiredItem, amount);

        if (fit < amount)
        {
            player.NotifyItemRejected(requiredItem, amount - fit);

            Debug.Log(
                "[CrateExtractor] Player inventory cannot fit the requested amount.",
                this);

            return false;
        }

        // Add to player first.
        int leftover = player.Add(requiredItem, amount);

        if (leftover > 0)
        {
            Debug.LogWarning(
                "[CrateExtractor] Player inventory rejected items.",
                this);

            return false;
        }

        // Remove from Permanent.
        bool removed = sourceInventory.Remove(requiredItem, amount);

        if (!removed)
        {
            // Rollback.
            player.Remove(requiredItem, amount);

            Debug.LogWarning(
                "[CrateExtractor] Extraction rolled back.",
                this);

            return false;
        }

        if (showDebugMessages)
        {
            Debug.Log(
                $"[CrateExtractor] Extracted {amount}x {requiredItem.displayName}.",
                this);
        }

        // Optional output.
        if (outputPrefab != null)
        {
            Transform spawnPoint = outputPoint != null
                ? outputPoint
                : transform;

            Instantiate(
                outputPrefab,
                spawnPoint.position,
                spawnPoint.rotation);
        }

        return true;
    }

    // --------------------------------------------------
    // DEPOSIT BACK INTO PERMANENT
    // --------------------------------------------------

    /// <summary>
    /// Deposits items from Player into Permanent.
    /// Only accepts the exact requiredItem ScriptableObject.
    /// Returns the amount successfully deposited.
    /// </summary>
    public int Deposit(int requestedAmount)
    {
        if (!allowDeposit)
            return 0;

        ConnectInventory();

        InventoryContainer player = Player;

        if (sourceInventory == null || player == null)
            return 0;

        if (requiredItem == null || requestedAmount <= 0)
            return 0;

        // Limit the requested amount.
        int amount = Mathf.Min(
            requestedAmount,
            maxDepositAmount);

        // Check player stock of the exact ScriptableObject.
        int playerAmount = player.Count(requiredItem);

        if (playerAmount <= 0)
            return 0;

        amount = Mathf.Min(amount, playerAmount);

        // Check how much Permanent can accept.
        int fit = sourceInventory.FitCount(
            requiredItem,
            amount);

        amount = Mathf.Min(amount, fit);

        if (amount <= 0)
        {
            if (showDebugMessages)
            {
                Debug.Log(
                    "[CrateExtractor] Permanent inventory cannot accept more items.",
                    this);
            }

            return 0;
        }

        // Add to Permanent first.
        int leftover = sourceInventory.Add(
            requiredItem,
            amount);

        int accepted = amount - leftover;

        if (accepted <= 0)
            return 0;

        // Remove only the amount actually accepted.
        bool removed = player.Remove(
            requiredItem,
            accepted);

        if (!removed)
        {
            // Rollback the Permanent addition.
            bool rollback = sourceInventory.Remove(
                requiredItem,
                accepted);

            Debug.LogWarning(
                "[CrateExtractor] Player removal failed. " +
                "Deposit rollback: " + rollback,
                this);

            return 0;
        }

        if (showDebugMessages)
        {
            Debug.Log(
                $"[CrateExtractor] Deposited {accepted}x {requiredItem.displayName} into Permanent.",
                this);
        }

        return accepted;
    }

    // --------------------------------------------------
    // CONFIGURATION
    // --------------------------------------------------

    public void SetRequiredItem(ItemData item)
    {
        requiredItem = item;
    }

    public void SetExtractAmount(int amount)
    {
        extractAmount = Mathf.Max(1, amount);
    }

    public void SetInventory(InventoryContainer inventory)
    {
        sourceInventory = inventory;
    }

    // --------------------------------------------------
    // INFORMATION
    // --------------------------------------------------

    public int GetAvailableAmount()
    {
        ConnectInventory();

        if (sourceInventory == null || requiredItem == null)
            return 0;

        return sourceInventory.Count(requiredItem);
    }

    public int GetPlayerItemAmount()
    {
        if (requiredItem == null || Player == null)
            return 0;

        return Player.Count(requiredItem);
    }

    public int GetDepositCapacity()
    {
        ConnectInventory();

        if (sourceInventory == null || requiredItem == null)
            return 0;

        return sourceInventory.FitCount(
            requiredItem,
            maxDepositAmount);
    }

    public bool CanExtract()
    {
        ConnectInventory();

        InventoryContainer player = Player;

        return allowExtraction &&
               requiredItem != null &&
               sourceInventory != null &&
               player != null &&
               GetAvailableAmount() >= extractAmount &&
               player.FitCount(requiredItem, extractAmount) >= extractAmount;
    }

    public bool CanDeposit()
    {
        return allowDeposit &&
               requiredItem != null &&
               GetPlayerItemAmount() > 0 &&
               GetDepositCapacity() > 0;
    }
}
