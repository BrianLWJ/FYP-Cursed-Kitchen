
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerHotbar : MonoBehaviour
{
    [Header("Container")]

    [SerializeField]
    private InventoryLink carried =
        new InventoryLink("Player");

    [Header("UI Canvas Slots")]

    [SerializeField]
    private List<Image> slots =
        new List<Image>();

    [Header("Item Display")]

    [SerializeField]
    private List<Image> itemIcons =
        new List<Image>();

    [SerializeField] private bool showNameWhenNoIcon = true;
    [SerializeField] private bool showAmount = true;

    [SerializeField, Min(0f)]
    private float iconPadding = 10f;

    [Header("Selection")]

    [SerializeField] private bool keepOriginalSlotColor = true;

    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;

    [Header("Input")]

    [SerializeField] private Key dropKey = Key.G;
    [SerializeField] private bool useScrollWheel = true;

    [Header("Dropping")]

    [SerializeField] private Transform dropOrigin;

    [SerializeField, Min(0.3f)]
    private float dropDistance = 1.2f;

    [SerializeField, Min(0f)]
    private float throwSpeed = 2f;

    [Header("Inventory Full Popup")]

    [Tooltip("The popup GameObject. Can contain a TMP text.")]
    [SerializeField] private GameObject inventoryFullPopup;

    [Tooltip("Text displayed inside the popup.")]
    [SerializeField] private TMP_Text inventoryFullText;

    [SerializeField]
    private string inventoryFullMessage =
        "INVENTORY FULL";

    [SerializeField, Min(0.1f)]
    private float popupDuration = 2f;

    public string DropKeyLabel => dropKey.ToString();

    public int SelectedIndex { get; private set; }

    public ItemEntry SelectedEntry =>
        container != null &&
        SelectedIndex >= 0 &&
        SelectedIndex < container.Items.Count
            ? container.Items[SelectedIndex]
            : null;

    private InventoryContainer container;

    private int slotCount;

    private Image[] icons;
    private TMP_Text[] nameTexts;
    private TMP_Text[] amountTexts;

    private Color[] originalColors;

    private Coroutine popupCoroutine;

    private void Awake()
    {
        EnsureDropOrigin();

        if (inventoryFullPopup != null)
            inventoryFullPopup.SetActive(false);
    }

    private void EnsureDropOrigin()
    {
        if (dropOrigin != null)
            return;

        if (Camera.main != null)
        {
            dropOrigin = Camera.main.transform;
            return;
        }

        Camera playerCamera =
            transform.root.GetComponentInChildren<Camera>(true);

        dropOrigin = playerCamera != null
            ? playerCamera.transform
            : transform.root;
    }

    private void OnDestroy()
    {
        if (container != null)
        {
            container.Changed -= Refresh;
            container.ItemRejected -= ShowInventoryFull;
        }
    }

    private void Update()
    {
        if (container == null)
        {
            TryConnect();

            if (container == null)
                return;
        }

        HandleInput();
    }

    // ---------------- Container Connection ----------------

    private void TryConnect()
    {
        container = carried.Value;

        if (container == null)
            return;

        slotCount = slots.Count > 0
            ? slots.Count
            : container.MaxSlots > 0
                ? container.MaxSlots
                : 4;

        if (slotCount <= 0)
            return;

        if (container.MaxSlots > 0 &&
            slots.Count != container.MaxSlots)
        {
            Debug.LogWarning(
                "Hotbar UI slots do not match inventory MaxSlots.",
                this);
        }

        SelectedIndex = Mathf.Clamp(
            SelectedIndex,
            0,
            slotCount - 1);

        BuildItemVisuals();

        container.Changed += Refresh;
        container.ItemRejected += ShowInventoryFull;

        Debug.Log("PlayerHotbar subscribed to ItemRejected!");

        Refresh();
    }

    // ---------------- Inventory Full Popup ----------------

    private void ShowInventoryFull(
        ItemData item,
        int rejectedAmount)
    {
        Debug.Log(
            "PLAYER HOTBAR RECEIVED INVENTORY FULL EVENT!");

        if (inventoryFullPopup == null)
        {
            Debug.LogError(
                "Inventory Full Popup is NOT assigned!",
                this);

            return;
        }

        if (inventoryFullText != null)
            inventoryFullText.text = inventoryFullMessage;

        inventoryFullPopup.SetActive(true);

        Debug.Log("Inventory Full Popup enabled!");

        if (popupCoroutine != null)
            StopCoroutine(popupCoroutine);

        popupCoroutine =
            StartCoroutine(HidePopupAfterDelay());
    }

    private IEnumerator HidePopupAfterDelay()
    {
        yield return new WaitForSeconds(popupDuration);

        if (inventoryFullPopup != null)
            inventoryFullPopup.SetActive(false);

        popupCoroutine = null;
    }

    // ---------------- Item Visuals ----------------

    private void BuildItemVisuals()
    {
        int count = slots.Count;

        icons = new Image[count];
        nameTexts = new TMP_Text[count];
        amountTexts = new TMP_Text[count];
        originalColors = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Image slot = slots[i];

            if (slot == null)
                continue;

            originalColors[i] = slot.color;

            Image icon = i < itemIcons.Count
                ? itemIcons[i]
                : null;

            if (icon == null || icon == slot)
                icon = CreateIcon(slot.transform);

            icon.raycastTarget = false;
            icon.preserveAspect = true;
            icon.enabled = false;

            icons[i] = icon;

            nameTexts[i] = CreateText(
                slot.transform,
                "ItemName",
                18f,
                TextAlignmentOptions.Center,
                FontStyles.Normal,
                true
            );

            amountTexts[i] = CreateText(
                slot.transform,
                "ItemAmount",
                26f,
                TextAlignmentOptions.BottomRight,
                FontStyles.Bold,
                false
            );
        }
    }

    private Image CreateIcon(Transform parent)
    {
        GameObject go = new GameObject(
            "ItemIcon",
            typeof(RectTransform)
        );

        go.transform.SetParent(parent, false);

        RectTransform rect =
            (RectTransform)go.transform;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;

        rect.offsetMin = new Vector2(
            iconPadding,
            iconPadding);

        rect.offsetMax = new Vector2(
            -iconPadding,
            -iconPadding);

        return go.AddComponent<Image>();
    }

    private TMP_Text CreateText(
        Transform parent,
        string objectName,
        float size,
        TextAlignmentOptions alignment,
        FontStyles style,
        bool autoSize)
    {
        GameObject go = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        go.transform.SetParent(parent, false);

        RectTransform rect =
            (RectTransform)go.transform;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;

        rect.offsetMin = new Vector2(6f, 6f);
        rect.offsetMax = new Vector2(-6f, -6f);

        TextMeshProUGUI text =
            go.AddComponent<TextMeshProUGUI>();

        text.fontSize = size;
        text.alignment = alignment;
        text.fontStyle = style;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = "";

        if (autoSize)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = size;
        }

        return text;
    }

    // ---------------- Input ----------------

    private void HandleInput()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        for (int i = 0; i < slotCount && i < 9; i++)
        {
            Key key = (Key)((int)Key.Digit1 + i);

            if (keyboard[key].wasPressedThisFrame)
                Select(i);
        }

        if (useScrollWheel &&
            Mouse.current != null &&
            slotCount > 0)
        {
            float scroll =
                Mouse.current.scroll.ReadValue().y;

            if (scroll > 0.1f)
            {
                Select(
                    (SelectedIndex - 1 + slotCount) %
                    slotCount);
            }
            else if (scroll < -0.1f)
            {
                Select(
                    (SelectedIndex + 1) %
                    slotCount);
            }
        }

        if (keyboard[dropKey].wasPressedThisFrame)
            DropSelectedOne();
    }

    private void Select(int index)
    {
        if (slotCount <= 0)
            return;

        SelectedIndex = Mathf.Clamp(
            index,
            0,
            slotCount - 1);

        Refresh();
    }

    // ---------------- Dropping ----------------

    private void DropSelectedOne()
    {
        if (container == null)
            return;

        EnsureDropOrigin();

        if (SelectedIndex < 0 ||
            SelectedIndex >= container.Items.Count)
            return;

        ItemEntry entry =
            container.Items[SelectedIndex];

        // Empty slots cannot be dropped.
        if (entry == null ||
            entry.itemData == null ||
            entry.amount <= 0)
            return;

        ItemData item = entry.itemData;

        if (item.worldPrefab == null)
        {
            Debug.LogWarning(
                $"Hotbar: '{item.displayName}' has no World Prefab.",
                this);

            return;
        }

        if (container.RemoveFromSlot(
            SelectedIndex,
            1) <= 0)
            return;

        NetworkItems.Drop(
            item,
            1,
            dropOrigin.position +
            dropOrigin.forward * dropDistance,
            dropOrigin.forward * throwSpeed
        );
    }

    // ---------------- Refresh ----------------

    private void Refresh()
    {
        if (container == null ||
            icons == null ||
            nameTexts == null ||
            amountTexts == null)
            return;

        for (int i = 0; i < slots.Count; i++)
        {
            Image slot = slots[i];

            if (slot == null)
                continue;

            // Selection colour.
            slot.color = i == SelectedIndex
                ? selectedColor
                : keepOriginalSlotColor
                    ? originalColors[i]
                    : normalColor;

            // IMPORTANT:
            // Always read by the original slot index.
            // Never compact or shift entries in the UI.

            ItemEntry entry =
                i < container.Items.Count
                    ? container.Items[i]
                    : null;

            ItemData item =
                entry != null
                    ? entry.itemData
                    : null;

            Image icon = icons[i];

            TMP_Text nameText = nameTexts[i];

            TMP_Text amountText = amountTexts[i];

            // Empty slot.
            if (item == null ||
                entry.amount <= 0)
            {
                if (icon != null)
                {
                    icon.sprite = null;
                    icon.enabled = false;
                }

                if (nameText != null)
                    nameText.text = "";

                if (amountText != null)
                    amountText.text = "";

                continue;
            }

            // Occupied slot.
            bool hasIcon = item.icon != null;

            if (icon != null)
            {
                icon.sprite = item.icon;
                icon.enabled = hasIcon;
            }

            if (nameText != null)
            {
                nameText.text =
                    !hasIcon && showNameWhenNoIcon
                        ? item.displayName
                        : "";
            }

            if (amountText != null)
            {
                amountText.text = showAmount
                    ? $"{entry.amount}/{item.maxStack}"
                    : "";
            }
        }
    }
}
