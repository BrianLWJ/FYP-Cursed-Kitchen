#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ItemDatabase))]
public class ItemDatabaseEditor : Editor
{
    private SerializedProperty itemsProp;

    // Foldout state per category
    private readonly Dictionary<ItemData.ItemCategory, bool> foldoutState =
        new Dictionary<ItemData.ItemCategory, bool>();

    private void OnEnable()
    {
        itemsProp = serializedObject.FindProperty("items");

        // Initialize foldouts as open
        foreach (ItemData.ItemCategory cat in System.Enum.GetValues(typeof(ItemData.ItemCategory)))
        {
            foldoutState[cat] = true;
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        ItemDatabase db = (ItemDatabase)target;

        // Top buttons: Collect / Clear
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Collect all items in project"))
        {
            CallCollectAll(db);
        }
        if (GUILayout.Button("Clear list"))
        {
            itemsProp.ClearArray();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();

        // Group indices by ItemCategory
        Dictionary<ItemData.ItemCategory, List<int>> indicesByCategory =
            new Dictionary<ItemData.ItemCategory, List<int>>();

        for (int i = 0; i < itemsProp.arraySize; i++)
        {
            SerializedProperty element = itemsProp.GetArrayElementAtIndex(i);
            ItemData item = (ItemData)element.objectReferenceValue;
            if (item == null) continue;

            ItemData.ItemCategory cat = item.category;
            if (!indicesByCategory.ContainsKey(cat))
                indicesByCategory[cat] = new List<int>();

            indicesByCategory[cat].Add(i);
        }

        // Draw each category as a foldout
        foreach (ItemData.ItemCategory cat in System.Enum.GetValues(typeof(ItemData.ItemCategory)))
        {
            if (!indicesByCategory.TryGetValue(cat, out var indices) ||
                indices.Count == 0)
            {
                continue;
            }

            foldoutState[cat] = EditorGUILayout.Foldout(
                foldoutState[cat],
                $"{cat} ({indices.Count})",
                true);

            if (!foldoutState[cat])
                continue;

            EditorGUI.indentLevel++;

            for (int n = 0; n < indices.Count; n++)
            {
                int i = indices[n];
                SerializedProperty element = itemsProp.GetArrayElementAtIndex(i);
                ItemData item = (ItemData)element.objectReferenceValue;

                EditorGUILayout.BeginHorizontal();

                EditorGUILayout.ObjectField(
                    item,
                    typeof(ItemData),
                    false);

                if (GUILayout.Button("X", GUILayout.Width(20f)))
                {
                    itemsProp.DeleteArrayElementAtIndex(i);
                    break; // array changed, break loop
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space();
        }

        // Show null/unassigned entries (if any)
        DrawNullEntries();

        // Manual add area
        DrawAddItemArea();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawNullEntries()
    {
        List<int> nullIndices = new List<int>();

        for (int i = 0; i < itemsProp.arraySize; i++)
        {
            SerializedProperty element = itemsProp.GetArrayElementAtIndex(i);
            if (element.objectReferenceValue == null)
                nullIndices.Add(i);
        }

        if (nullIndices.Count == 0) return;

        EditorGUILayout.LabelField(
            $"Null / Unassigned entries ({nullIndices.Count})",
            EditorStyles.boldLabel);

        EditorGUI.indentLevel++;

        for (int n = 0; n < nullIndices.Count; n++)
        {
            int i = nullIndices[n];

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Element {i}", GUILayout.MaxWidth(150f));
            if (GUILayout.Button("Remove", GUILayout.Width(60f)))
            {
                itemsProp.DeleteArrayElementAtIndex(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUI.indentLevel--;
        EditorGUILayout.Space();
    }

    private void DrawAddItemArea()
    {
        EditorGUILayout.LabelField(
            "Add Item",
            EditorStyles.boldLabel);

        EditorGUI.indentLevel++;

        EditorGUILayout.BeginHorizontal();
        ItemData newItem = (ItemData)EditorGUILayout.ObjectField(
            null,
            typeof(ItemData),
            false);

        if (newItem != null)
        {
            int newIndex = itemsProp.arraySize;
            itemsProp.InsertArrayElementAtIndex(newIndex);
            itemsProp.GetArrayElementAtIndex(newIndex).objectReferenceValue = newItem;
        }

        EditorGUILayout.EndHorizontal();

        EditorGUI.indentLevel--;
    }

    private void CallCollectAll(ItemDatabase db)
    {
        // Invoke the existing private CollectAll via reflection
        var method = typeof(ItemDatabase).GetMethod(
            "CollectAll",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic);

        method?.Invoke(db, null);
    }
}
#endif
