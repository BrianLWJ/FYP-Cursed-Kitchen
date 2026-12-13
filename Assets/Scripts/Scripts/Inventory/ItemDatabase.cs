using System.Collections.Generic;
using UnityEngine;

/// <summary>Lets the network turn an item ID back into the asset. Lives in a Resources folder.</summary>
[CreateAssetMenu(menuName = "Game/Item Database")]
public class ItemDatabase : ScriptableObject
{
    public List<ItemData> items = new List<ItemData>();

    private static ItemDatabase instance;
    private Dictionary<string, ItemData> lookup;

    public static ItemData Get(string id)
    {
        if (instance == null)
            instance = Resources.Load<ItemDatabase>("ItemDatabase");

        if (instance == null)
        {
            Debug.LogError("No ItemDatabase found. Create one at Assets/Resources/ItemDatabase.asset");
            return null;
        }

        return instance.Find(id);
    }

    private ItemData Find(string id)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, ItemData>();

            foreach (ItemData item in items)
            {
                if (item == null) continue;

                if (lookup.ContainsKey(item.Id))
                    Debug.LogWarning($"ItemDatabase: two items share the name '{item.Id}'.");
                else
                    lookup.Add(item.Id, item);
            }
        }

        return lookup.TryGetValue(id, out ItemData found) ? found : null;
    }

#if UNITY_EDITOR
    [ContextMenu("Collect all items in project")]
    private void CollectAll()
    {
        items.Clear();

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:ItemData"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            ItemData item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null) items.Add(item);
        }

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
