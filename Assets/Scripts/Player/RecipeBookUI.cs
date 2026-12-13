using UnityEngine;
using TMPro;

public class RecipeBookUI : MonoBehaviour
{
    [Header("Recipes to Display")]
    [SerializeField] private RecipeSO[] recipes;

    [Header("UI")]
    [SerializeField] private Transform recipeListParent;
    [SerializeField] private GameObject recipeEntryPrefab;

    private bool initialized;

    private void OnEnable()
    {
        if (!initialized)
        {
            BuildList();
            initialized = true;
        }
    }

    private void BuildList()
    {
        Debug.Log("[RecipeBookUI] BuildList called", this);

        if (recipeListParent == null || recipeEntryPrefab == null)
        {
            Debug.LogWarning("[RecipeBookUI] Missing references.", this);
            return;
        }

        foreach (Transform child in recipeListParent)
            Destroy(child.gameObject);

        if (recipes == null || recipes.Length == 0)
        {
            Debug.LogWarning("[RecipeBookUI] No recipes assigned.", this);
            return;
        }

        foreach (var recipe in recipes)
        {
            if (recipe == null)
            {
                Debug.LogWarning("[RecipeBookUI] Null recipe in list.", this);
                continue;
            }

            if (recipe.resultItem == null)
            {
                Debug.LogWarning($"[RecipeBookUI] Recipe '{recipe.name}' has no resultItem.", this);
                continue;
            }

            Debug.Log($"[RecipeBookUI] Creating entry for recipe '{recipe.name}'", this);

            GameObject entry = Instantiate(recipeEntryPrefab, recipeListParent);
            SetupEntry(entry, recipe);
        }
    }

    private void SetupEntry(GameObject entry, RecipeSO recipe)
    {
        var resultFood = recipe.resultItem;

        var nameText = entry.transform.Find("ResultNameText")
            ?.GetComponent<TextMeshProUGUI>();
        var ingText = entry.transform.Find("IngredientsText")
            ?.GetComponent<TextMeshProUGUI>();

        if (nameText != null)
            nameText.text = resultFood != null ? resultFood.name : "Unknown Dish";

        if (ingText != null)
            ingText.text = BuildIngredientsText(recipe);
    }

    private string BuildIngredientsText(RecipeSO recipe)
    {
        if (recipe.ingredients == null || recipe.ingredients.Length == 0)
            return "Ingredients:\n—";

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("Ingredients:\n");

        foreach (var food in recipe.ingredients)
        {
            if (food == null) continue;
            sb.Append("• ");
            sb.Append(food.name); // or displayName if you have it
            sb.Append('\n');
        }

        return sb.ToString();
    }
}
