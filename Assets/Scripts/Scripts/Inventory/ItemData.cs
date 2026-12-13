using UnityEngine;

[CreateAssetMenu(menuName = "Game/Item")]
public class ItemData : ScriptableObject
{
    public string displayName = "Item";
    public Sprite icon;
    [TextArea] public string description;

    [Tooltip("Prefab with a WorldItem + a non-trigger Collider. Used for dropping and for the pile in the drop-off box.")]
    public GameObject worldPrefab;

    public bool stackable = true;
    [Min(1)] public int maxStack = 10;

    /// <summary>Stable id used over the network. Keep every item's asset name unique.</summary>
    public string Id => name;
    public enum ItemCategory
    {
        RawIngredient,
        PreparedIngredient,
        Meat,
        Bun,
        FinishedDish,
        Misc
    }
    [Header("Editor / Organization")]
    public ItemCategory category = ItemCategory.Misc;
}
