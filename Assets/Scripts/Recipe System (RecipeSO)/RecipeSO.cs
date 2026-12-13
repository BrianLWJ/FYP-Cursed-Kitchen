
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Recipe", menuName = "Food/Recipe")]
public class RecipeSO : ScriptableObject
{
    [Header("Required Ingredients")]
    [Tooltip("Order does not matter. Repeat an ingredient to require more than one.")]
    public FoodSO[] ingredients;

    [Header("Inventory Result")]
    [Tooltip("The finished food added to inventory by the new cooking station.")]
    public FoodSO resultItem;

    [Header("Legacy World Result")]
    [Tooltip("Retained for older scripts that spawn the completed food prefab.")]
    public GameObject combinationResultGameObject;

    // Name retained so FoodRecipeManager and old Plate code still compile.
    // Matching is now unordered despite the original method name.
    public bool IsMatchOrdered(FoodSO[] input)
    {
        if (input == null)
            return false;

        List<string> ids = new List<string>();

        foreach (FoodSO food in input)
        {
            if (food == null)
                return false;

            ids.Add(food.Id);
        }

        return Matches(ids);
    }

    // Used by ArcadeCookingStation, which stores ingredient IDs.
    public bool Matches(List<string> suppliedIds)
    {
        if (ingredients == null ||
            ingredients.Length == 0 ||
            suppliedIds == null ||
            suppliedIds.Count != ingredients.Length)
        {
            return false;
        }

        Dictionary<string, int> requiredCounts =
            new Dictionary<string, int>();

        foreach (FoodSO ingredient in ingredients)
        {
            if (ingredient == null)
                return false;

            string id = ingredient.Id;

            if (!requiredCounts.ContainsKey(id))
                requiredCounts[id] = 0;

            requiredCounts[id]++;
        }

        foreach (string id in suppliedIds)
        {
            if (string.IsNullOrEmpty(id) ||
                !requiredCounts.TryGetValue(id, out int remaining) ||
                remaining <= 0)
            {
                return false;
            }

            requiredCounts[id] = remaining - 1;
        }

        return true;
    }
}