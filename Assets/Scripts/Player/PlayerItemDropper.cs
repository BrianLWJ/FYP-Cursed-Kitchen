using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
public class PlayerItemDropper : MonoBehaviour
{
    [Tooltip("Where items are dropped from (e.g. the same transform as InteractorSource).")]
    [SerializeField] private Transform dropOrigin;
    [SerializeField, Min(0.5f)] private float dropDistance = 1.2f;
    [SerializeField] private string actionName = "Drop";
    [SerializeField] private InventoryLink carried = new InventoryLink("Player");

    private InputAction dropAction;

    private void Awake()
    {
        PlayerInput playerInput = GetComponent<PlayerInput>();
        dropAction = playerInput.actions.FindAction(actionName);

        if (dropAction == null)
            Debug.LogWarning(
                $"PlayerItemDropper: no '{actionName}' action in the Input Actions asset.", this);

        if (dropOrigin == null)
            dropOrigin = transform;
    }

    private void OnEnable()
    {
        if (dropAction != null)
            dropAction.performed += OnDrop;
    }

    private void OnDisable()
    {
        if (dropAction != null)
            dropAction.performed -= OnDrop;
    }

    private void OnDrop(InputAction.CallbackContext context)
    {
        InventoryContainer inventory = carried.Value;
        if (inventory == null || inventory.Items.Count == 0) return;

        ItemEntry last = inventory.Items[inventory.Items.Count - 1];
        ItemData item = last.itemData;
        int amount = last.amount;

        if (item == null || item.worldPrefab == null) return;

        inventory.Remove(item, amount);

        GameObject dropped = Instantiate(
            item.worldPrefab,
            dropOrigin.position + dropOrigin.forward * dropDistance,
            Quaternion.identity);

        WorldItem worldItem = dropped.GetComponent<WorldItem>();

        if (worldItem != null)
            worldItem.Setup(item, amount);
    }
}