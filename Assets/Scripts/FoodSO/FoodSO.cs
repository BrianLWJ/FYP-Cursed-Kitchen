using UnityEngine;

[CreateAssetMenu(fileName = "FoodObject", menuName = "Food Object")]
public class FoodSO : ItemData
{
    public GameObject foodPrefab;

    // OnEnable also runs in BUILDS. OnValidate only runs in the Editor, which is why drops
    // worked in Play mode but the World Prefab was empty in the executable.
    private void OnEnable() => FillDefaults();
    private void OnValidate() => FillDefaults();

    private void FillDefaults()
    {
        // Reuse the food prefab for dropping / the drop-off pile.
        if (worldPrefab == null)
            worldPrefab = foodPrefab;

        // Default the display name to the asset name (e.g. "Raw Tomato").
        if (string.IsNullOrWhiteSpace(displayName) || displayName == "Item")
            displayName = name;
    }
}