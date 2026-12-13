using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One hotbar slot. PlayerHotbar tells it what to show.</summary>
public class HotbarSlotUI : MonoBehaviour
{
    [Header("Parts (drag from this slot's children)")]
    public Image background;
    public Image icon;

    [Tooltip("Shows the item name when the item has no icon (optional).")]
    public TMP_Text label;

    [Tooltip("Stack amount (optional).")]
    public TMP_Text amount;

    [Header("Look")]
    [SerializeField] private Color normalColor = new Color(0.45f, 0.37f, 0.28f, 0.75f);
    [SerializeField] private Color selectedColor = new Color(0.16f, 0.12f, 0.08f, 0.95f);

    [Tooltip("1 = no size change. Try 1.1 to make the selected slot pop.")]
    [SerializeField, Min(0.5f)] private float selectedScale = 1f;

    public void SetSelected(bool selected)
    {
        if (background != null)
            background.color = selected ? selectedColor : normalColor;

        transform.localScale = Vector3.one * (selected ? selectedScale : 1f);
    }

    public void Show(ItemEntry entry)
    {
        if (entry == null || entry.itemData == null)
        {
            Clear();
            return;
        }

        ItemData item = entry.itemData;
        bool hasIcon = item.icon != null;

        if (icon != null)
        {
            icon.sprite = item.icon;
            icon.enabled = hasIcon;
        }

        if (label != null)
            label.text = hasIcon ? "" : item.displayName;

        if (amount != null)
            amount.text = entry.amount > 1 ? entry.amount.ToString() : "";
    }

    public void Clear()
    {
        if (icon != null) icon.enabled = false;
        if (label != null) label.text = "";
        if (amount != null) amount.text = "";
    }
}
