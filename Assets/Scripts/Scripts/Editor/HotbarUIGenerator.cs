#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Menu: GameObject > UI > Hotbar (4 Slots). Must stay in a folder named 'Editor'.</summary>
public static class HotbarUIGenerator
{
    private const int SlotCount = 4;
    private static readonly Vector2 SlotSize = new Vector2(100f, 100f);
    private const float Spacing = 18f;

    [MenuItem("GameObject/UI/Hotbar (4 Slots)", false, 10)]
    private static void Create()
    {
        Canvas canvas = FindOrCreateCanvas();

        GameObject root = new GameObject("Hotbar", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create Hotbar");
        root.transform.SetParent(canvas.transform, false);

        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, 40f);
        rootRect.sizeDelta = new Vector2(
            SlotCount * SlotSize.x + (SlotCount - 1) * Spacing,
            SlotSize.y);

        HorizontalLayoutGroup layout = root.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = Spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        List<HotbarSlotUI> slots = new List<HotbarSlotUI>();

        for (int i = 0; i < SlotCount; i++)
            slots.Add(CreateSlot(root.transform, i));

        // Auto-fill the PlayerHotbar in the scene (or open prefab), if there is one.
        PlayerHotbar hotbar = Object.FindFirstObjectByType<PlayerHotbar>();

        if (hotbar != null)
        {
            SerializedObject so = new SerializedObject(hotbar);
            SerializedProperty list = so.FindProperty("slots");
            list.arraySize = slots.Count;

            for (int i = 0; i < slots.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];

            so.ApplyModifiedProperties();
        }
        else
        {
            Debug.Log(
                "Hotbar UI created. No PlayerHotbar found: " +
                "drag the slots into its 'Slots' list yourself.");
        }

        Selection.activeGameObject = root;
    }

    private static Canvas FindOrCreateCanvas()
    {
        Canvas canvas = null;

        if (Selection.activeGameObject != null)
            canvas = Selection.activeGameObject.GetComponentInParent<Canvas>();

        if (canvas == null)
            canvas = Object.FindFirstObjectByType<Canvas>();

        if (canvas != null)
            return canvas;

        GameObject go = new GameObject("Canvas");
        Undo.RegisterCreatedObjectUndo(go, "Create Canvas");

        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static HotbarSlotUI CreateSlot(Transform parent, int index)
    {
        GameObject go = new GameObject($"Slot {index + 1}", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = SlotSize;

        Image background = go.AddComponent<Image>();
        background.color = new Color(0.45f, 0.37f, 0.28f, 0.75f);
        background.raycastTarget = false;

        HotbarSlotUI slot = go.AddComponent<HotbarSlotUI>();
        slot.background = background;

        // Icon
        GameObject iconObject = new GameObject("Icon", typeof(RectTransform));
        iconObject.transform.SetParent(go.transform, false);
        Stretch((RectTransform)iconObject.transform, 14f);

        Image icon = iconObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.enabled = false;
        slot.icon = icon;

        // Name (used when an item has no icon)
        slot.label = CreateText(go.transform, "Label", 18,
            TextAlignmentOptions.Center, Color.white, false, 8f);
        slot.label.enableAutoSizing = true;
        slot.label.fontSizeMin = 8;
        slot.label.fontSizeMax = 20;

        // Stack amount (bottom right)
        slot.amount = CreateText(go.transform, "Amount", 28,
            TextAlignmentOptions.BottomRight, Color.white, true, 8f);

        // Number badge (top left)
        GameObject badge = new GameObject("Number Badge", typeof(RectTransform));
        badge.transform.SetParent(go.transform, false);

        RectTransform badgeRect = (RectTransform)badge.transform;
        badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0f, 1f);
        badgeRect.pivot = new Vector2(0.5f, 0.5f);
        badgeRect.sizeDelta = new Vector2(34f, 34f);
        badgeRect.anchoredPosition = new Vector2(10f, -6f);

        Image badgeImage = badge.AddComponent<Image>();
        badgeImage.color = Color.white;
        badgeImage.raycastTarget = false;

        TMP_Text number = CreateText(badge.transform, "Number", 22,
            TextAlignmentOptions.Center, new Color(0.15f, 0.12f, 0.1f), true, 0f);
        number.text = (index + 1).ToString();

        return slot;
    }

    private static TMP_Text CreateText(
        Transform parent, string name, float size,
        TextAlignmentOptions alignment, Color color, bool bold, float padding)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, padding);

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }
}
#endif
