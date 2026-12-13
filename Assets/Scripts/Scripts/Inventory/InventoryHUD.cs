using System.Collections.Generic;
using UnityEngine;

/// <summary>OPTIONAL debug overlay listing the three inventories. Delete it if you don't need it.</summary>
public class InventoryHUD : MonoBehaviour
{
    [SerializeField] private InventoryLink player = new InventoryLink("Player");
    [SerializeField] private InventoryLink temporary = new InventoryLink("Temporary");
    [SerializeField] private InventoryLink permanent = new InventoryLink("Permanent");

    private readonly List<ItemEntry> rows = new List<ItemEntry>();

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(20, 20, 300, 600));

        Draw("Carrying", player.Value);
        GUILayout.Space(8);
        Draw("Dropped off (Temporary)", temporary.Value);
        GUILayout.Space(8);
        Draw("Permanent", permanent.Value);

        GUILayout.EndArea();
    }

    private void Draw(string title, InventoryContainer container)
    {
        if (container == null)
        {
            GUILayout.Label($"{title}: not found");
            return;
        }

        string capacity = container.MaxSlots > 0
            ? $"{container.UsedSlots}/{container.MaxSlots}"
            : $"{container.UsedSlots}";

        GUILayout.Label($"{title} ({capacity})");

        container.GetTotals(rows);

        foreach (ItemEntry row in rows)
            GUILayout.Label($"  {row.name} x{row.amount}");
    }
}
