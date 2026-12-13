
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerPermanentInventoryUI : MonoBehaviour
{
    [Header("Inventory Source")]
    [SerializeField] private InventoryContainer permanentInventory;

    [Header("UI References")]
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform contentParent;
    [SerializeField] private GameObject itemSlotPrefab;

    [Header("Input")]
    [SerializeField] private Key toggleKey = Key.Tab;

    [Header("Display Settings")]
    [SerializeField] private bool showItemName = true;
    [SerializeField] private bool showAmount = true;
    [SerializeField] private bool showMaxStack = true;

    [Header("Text Settings")]
    [SerializeField] private float itemNameFontSize = 22f;
    [SerializeField] private float amountFontSize = 18f;
    [SerializeField] private Color itemNameColor = Color.white;
    [SerializeField] private Color amountColor = Color.yellow;

    public bool IsOpen { get; private set; }

    private readonly List<GameObject> spawnedSlots =
        new List<GameObject>();

    private void Awake()
    {
        if (inventoryPanel == null)
            inventoryPanel = gameObject;

        SetInventoryOpen(false);
    }

    private void OnEnable()
    {
        ConnectInventory();
    }

    private void OnDisable()
    {
        DisconnectInventory();
    }

    private void Update()
    {
        if (permanentInventory == null)
            ConnectInventory();

        Keyboard keyboard = Keyboard.current;

        if (keyboard != null &&
            keyboard[toggleKey].wasPressedThisFrame)
        {
            ToggleInventory();
        }
    }

    // ---------------- Inventory Connection ----------------

    private void ConnectInventory()
    {
        if (permanentInventory == null)
            FindPermanentInventory();

        if (permanentInventory == null)
            return;

        permanentInventory.Changed -= Refresh;
        permanentInventory.Changed += Refresh;

        Debug.Log(
            "[PermanentInventoryUI] Connected to: "
            + permanentInventory.gameObject.name
        );

        Refresh();
    }

    private void DisconnectInventory()
    {
        if (permanentInventory != null)
            permanentInventory.Changed -= Refresh;
    }

    // ---------------- UI Toggle ----------------

    public void ToggleInventory()
    {
        SetInventoryOpen(!IsOpen);
    }

    public void OpenInventory()
    {
        SetInventoryOpen(true);
    }

    public void CloseInventory()
    {
        SetInventoryOpen(false);
    }

    private void SetInventoryOpen(bool open)
    {
        IsOpen = open;

        if (inventoryPanel != null)
            inventoryPanel.SetActive(open);

        if (open)
            Refresh();
    }

    // ---------------- Refresh ----------------

    public void Refresh()
    {
        if (permanentInventory == null ||
            contentParent == null ||
            itemSlotPrefab == null)
            return;

        ClearSlots();

        foreach (ItemEntry entry in permanentInventory.Items)
        {
            if (entry == null ||
                entry.itemData == null ||
                entry.amount <= 0)
                continue;

            CreateItemSlot(entry);
        }
    }

    // ---------------- Create Item Slot ----------------

    private void CreateItemSlot(ItemEntry entry)
    {
        GameObject slot = Instantiate(
            itemSlotPrefab,
            contentParent
        );

        spawnedSlots.Add(slot);

        // Remove image components if the prefab has them.
        Image[] images = slot.GetComponentsInChildren<Image>(true);

        foreach (Image img in images)
        {
            if (img.gameObject != slot)
                Destroy(img.gameObject);
        }

        // Item name
        if (showItemName)
        {
            CreateText(
                slot.transform,
                "ItemName",
                entry.itemData.displayName,
                itemNameFontSize,
                itemNameColor,
                TextAlignmentOptions.MidlineLeft
            );
        }

        // Amount
        if (showAmount)
        {
            ItemData item = entry.itemData;

            int maxStack = item.stackable
                ? Mathf.Max(1, item.maxStack)
                : 1;

            string amountText = entry.amount.ToString();

            CreateText(
                slot.transform,
                "Amount",
                amountText,
                amountFontSize,
                amountColor,
                TextAlignmentOptions.MidlineRight
            );
        }
    }

    // ---------------- Create TMP Text ----------------

    private void CreateText(
        Transform parent,
        string objectName,
        string value,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        textObject.transform.SetParent(parent, false);

        RectTransform rect =
            textObject.GetComponent<RectTransform>();

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(10f, 5f);
        rect.offsetMax = new Vector2(-10f, -5f);

        TMP_Text text = textObject.AddComponent<TextMeshProUGUI>();

        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.fontSizeMax = fontSize;
    }

    // ---------------- Clear Slots ----------------

    private void ClearSlots()
    {
        foreach (GameObject slot in spawnedSlots)
        {
            if (slot != null)
                Destroy(slot);
        }

        spawnedSlots.Clear();
    }

    private void FindPermanentInventory()
    {
        permanentInventory = null;

        GameObject inventoryObject = null;

        InventoryContainer found =
            InventoryContainer.Get("Permanent");

        if (found != null)
        {
            permanentInventory = found;
            inventoryObject = found.gameObject;

            Debug.Log(
                "[PermanentInventoryUI] Found Permanent Inventory GameObject: "
                + inventoryObject.name,
                inventoryObject
            );
        }
        else
        {
            Debug.LogWarning(
                "[PermanentInventoryUI] Permanent inventory not found yet."
            );
        }
    }
}
