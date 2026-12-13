using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[Serializable]
public class ItemEntry
{
    [Tooltip("Filled in automatically from the Item Data.")]
    public string name;
    public ItemData itemData;
    [Min(0)] public int amount = 1;
}

/// <summary>Lets a networking layer take over a shared container. No networking code lives here.</summary>
public interface IInventoryBackend
{
    bool Routes { get; }   // false = behave like a normal local container
    int Add(InventoryContainer container, ItemData item, int amount);
    bool Remove(InventoryContainer container, ItemData item, int amount);
    void Clear(InventoryContainer container);
    int RemoveFromSlot(InventoryContainer container, int index, int amount);
}

public class InventoryContainer : MonoBehaviour
{
    // ---------------- Static registry (lookup by id) ----------------

    private static readonly Dictionary<string, InventoryContainer> Registry =
        new Dictionary<string, InventoryContainer>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Registry.Clear();

    public static InventoryContainer Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        if (Registry.TryGetValue(id, out InventoryContainer c) && c != null)
            return c;

        return null;
    }

    // ---------------- Inspector ----------------

    [Header("Identity")]
    [Tooltip("Other scripts find this container by this id.")]
    [SerializeField] private string containerId = "Player";

    [Tooltip("Keeps this GameObject (and its contents) alive across scene loads.")]
    [SerializeField] private bool persistAcrossScenes = true;

    [Header("Network")]
    [Tooltip("Team-shared: one list for the whole room. Needs InventoryNetworkHub. Keep Max Slots at 0.")]
    [SerializeField] private bool shared = false;

    [Header("Capacity (0 = unlimited)")]
    [SerializeField, Min(0)] private int maxSlots = 6;
    [SerializeField, Min(0)] private int maxTotalItems = 0;

    [Header("Contents (real data: editable here, also while playing)")]
    [SerializeField] private List<ItemEntry> items = new List<ItemEntry>();

    [Header("Totals (display only)")]
    [SerializeField] private int usedSlots;
    [SerializeField] private int totalItems;

    [Header("Slot Behaviour")]
    [SerializeField] private bool keepEmptySlots = false;

    [Header("Stacking")]
    [SerializeField] private bool useItemStackLimit = true;

    // ---------------- Events ----------------

    public event Action Changed;
    public event Action<ItemData, int> ItemAdded;
    public event Action<ItemData, int> ItemRemoved;
    public event Action<ItemData, int> ItemRejected;

    // ---------------- Read access ----------------

    public string Id => containerId;
    public bool IsShared => shared;
    public IReadOnlyList<ItemEntry> Items => items;
    public int MaxSlots => maxSlots;
    public int MaxTotalItems => maxTotalItems;
    public int UsedSlots => usedSlots;
    public int TotalItems => totalItems;
    public bool IsEmpty => totalItems == 0;
    public bool KeepEmptySlots => keepEmptySlots;

    public float FillRatio
    {
        get
        {
            float slotRatio = maxSlots > 0 ? (float)usedSlots / maxSlots : 0f;
            float totalRatio = maxTotalItems > 0 ? (float)totalItems / maxTotalItems : 0f;
            return Mathf.Clamp01(Mathf.Max(slotRatio, totalRatio));
        }
    }

    private IInventoryBackend backend;
    private bool Routed => shared && backend != null && backend.Routes;

    public void SetBackend(IInventoryBackend newBackend) => backend = newBackend;

    // ---------------- Lifecycle ----------------

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(containerId))
            containerId = gameObject.name;

        if (Registry.TryGetValue(containerId, out InventoryContainer existing) &&
            existing != null && existing != this)
        {
            if (persistAcrossScenes && existing.persistAcrossScenes)
            {
                // Entered a scene that also holds this container: keep the original.
                Destroy(gameObject);
                return;
            }

            Debug.LogWarning(
                $"Another container already uses id '{containerId}'. " +
                "This one is not registered and can only be used by direct reference.",
                this);
        }
        else
        {
            Registry[containerId] = this;
        }

        if (persistAcrossScenes)
            DontDestroyOnLoad(transform.root.gameObject);

        Recount();
    }

    private void OnDestroy()
    {
        if (!string.IsNullOrEmpty(containerId) &&
            Registry.TryGetValue(containerId, out InventoryContainer c) &&
            c == this)
        {
            Registry.Remove(containerId);
        }
    }

    private void OnValidate()
    {
        Recount();

        if (Application.isPlaying)
            Changed?.Invoke();
    }

    // ---------------- Public API (routed when shared) ----------------

    /// <summary>Adds items. Returns how many did NOT fit.</summary>
    public int Add(ItemData item, int amount)
    {
        if (item == null || amount <= 0)
            return Mathf.Max(0, amount);

        int leftover = Routed
            ? backend.Add(this, item, amount)
            : AddLocal(item, amount);

        if (leftover > 0)
        {
            Debug.Log($"Inventory rejected {leftover}x {item.displayName}");
            ItemRejected?.Invoke(item, leftover);
        }

        return leftover;
    }

    /// <summary>Removes items. Returns false (and removes nothing) if there aren't enough.</summary>
    public bool Remove(ItemData item, int amount)
    {
        return Routed ? backend.Remove(this, item, amount) : RemoveLocal(item, amount);
    }

    public int RemoveFromSlot(int index, int amount)
    {
        return Routed ? backend.RemoveFromSlot(this, index, amount) : RemoveFromSlotLocal(index, amount);
    }

    public void Clear()
    {
        if (Routed) backend.Clear(this);
        else ClearLocal();
    }

    public int Count(ItemData item)
    {
        if (item == null) return 0;

        int total = 0;

        foreach (ItemEntry e in items)
            if (e.itemData == item)
                total += e.amount;

        return total;
    }

    public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

    /// <summary>How many of 'amount' would fit right now (adds nothing).</summary>
    public int FitCount(ItemData item, int amount)
    {
        if (item == null || amount <= 0)
            return 0;

        int fit = amount;

        if (maxSlots > 0)
        {
            int limit = StackLimit(item);

            // Slots that haven't been created yet.
            // Use long because StackLimit can return int.MaxValue.
            long capacity = (long)Mathf.Max(0, maxSlots - items.Count) * limit;

            foreach (ItemEntry entry in items)
            {
                // Empty hotbar slots can be reused by any item.
                if (entry == null || entry.itemData == null || entry.amount <= 0)
                {
                    capacity += limit;
                }
                else if (entry.itemData == item)
                {
                    // Existing stacks of this item can still have room.
                    capacity += Mathf.Max(0, limit - entry.amount);
                }
            }

            fit = (int)Math.Min(fit, capacity);
        }

        if (maxTotalItems > 0)
            fit = Mathf.Min(fit, Mathf.Max(0, maxTotalItems - totalItems));

        return fit;
    }

    // ---------------- Local operations (used by the network hub) ----------------

    public int AddLocal(ItemData item, int amount)
    {
        if (item == null || amount <= 0)
            return Mathf.Max(0, amount);

        int requested = amount;
        int limit = StackLimit(item);
        int toAdd = amount;

        if (maxTotalItems > 0)
            toAdd = Mathf.Min(toAdd, Mathf.Max(0, maxTotalItems - totalItems));

        int added = 0;

        foreach (ItemEntry e in items)
        {
            if (toAdd <= 0) break;
            if (e == null || e.itemData != item || e.amount <= 0)
                continue;

            int space = limit - e.amount;
            if (space <= 0) continue;

            int moved = Mathf.Min(space, toAdd);
            e.amount += moved;
            toAdd -= moved;
            added += moved;
        }

        // Fill existing empty slots first.
        for (int i = 0; i < items.Count && toAdd > 0; i++)
        {
            ItemEntry e = items[i];

            if (e != null && e.itemData != null && e.amount > 0)
                continue;

            int moved = Mathf.Min(limit, toAdd);

            items[i] = new ItemEntry
            {
                name = item.displayName,
                itemData = item,
                amount = moved
            };

            toAdd -= moved;
            added += moved;
        }

        // Then create new slots.
        while (toAdd > 0 && (maxSlots <= 0 || items.Count < maxSlots))
        {
            int moved = Mathf.Min(limit, toAdd);

            items.Add(new ItemEntry
            {
                name = item.displayName,
                itemData = item,
                amount = moved
            });

            toAdd -= moved;
            added += moved;
        }

        if (added > 0)
        {
            Recount();
            ItemAdded?.Invoke(item, added);
            Changed?.Invoke();
        }

        return requested - added;
    }

    public bool RemoveLocal(ItemData item, int amount)
    {
        if (item == null || amount < 0 || Count(item) < amount)
            return false;

        if (amount == 0)
            return true;

        int remaining = amount;

        for (int i = items.Count - 1; i >= 0 && remaining > 0; i--)
        {
            if (items[i].itemData != item) continue;

            int taken = Mathf.Min(items[i].amount, remaining);
            items[i].amount -= taken;
            remaining -= taken;

            if (items[i].amount <= 0)
            {
                if (keepEmptySlots)
                {
                    items[i].name = "(empty)";
                    items[i].itemData = null;
                    items[i].amount = 0;
                }
                else
                {
                    items.RemoveAt(i);
                }
            }
        }

        Recount();
        ItemRemoved?.Invoke(item, amount);
        Changed?.Invoke();
        return true;
    }

    public int RemoveFromSlotLocal(int index, int amount)
    {
        if (index < 0 || index >= items.Count || amount <= 0)
            return 0;

        ItemEntry entry = items[index];

        if (entry == null || entry.itemData == null)
            return 0;

        ItemData item = entry.itemData;

        int taken = Mathf.Min(entry.amount, amount);
        entry.amount -= taken;

        if (entry.amount <= 0)
        {
            if (keepEmptySlots)
            {
                entry.name = "(empty)";
                entry.itemData = null;
                entry.amount = 0;
            }
            else
            {
                items.RemoveAt(index);
            }
        }

        Recount();
        ItemRemoved?.Invoke(item, taken);
        Changed?.Invoke();

        return taken;
    }
    public void ClearLocal()
    {
        if (items.Count == 0) return;

        if (keepEmptySlots)
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i] = new ItemEntry
                {
                    name = "(empty)",
                    itemData = null,
                    amount = 0
                };
            }
        }
        else
        {
            items.Clear();
        }

        Recount();
        Changed?.Invoke();
    }

    // ---------------- Network state ----------------

    /// <summary>"itemId*amount;itemId*amount" in slot order.</summary>
    public string Serialize()
    {
        StringBuilder sb = new StringBuilder();

        foreach (ItemEntry e in items)
        {
            if (e.itemData == null || e.amount <= 0) continue;

            if (sb.Length > 0) sb.Append(';');
            sb.Append(e.itemData.Id).Append('*').Append(e.amount);
        }

        return sb.ToString();
    }

    /// <summary>Replaces the contents with a serialized state.</summary>
    public void ApplyState(string state)
    {
        items.Clear();

        if (!string.IsNullOrEmpty(state))
        {
            foreach (string part in state.Split(';'))
            {
                int separator = part.LastIndexOf('*');
                if (separator <= 0) continue;

                string id = part.Substring(0, separator);

                if (!int.TryParse(part.Substring(separator + 1), out int amount) || amount <= 0)
                    continue;

                ItemData item = ItemDatabase.Get(id);

                if (item == null)
                {
                    Debug.LogWarning(
                        $"Inventory '{containerId}': unknown item '{id}'. Add it to the ItemDatabase.", this);
                    continue;
                }

                items.Add(new ItemEntry { name = item.displayName, itemData = item, amount = amount });
            }
        }

        Recount();
        Changed?.Invoke();
    }

    // ---------------- Transfer ----------------

    public int TransferTo(InventoryContainer target, ItemData item, int amount)
    {
        if (target == null || target == this || item == null)
            return 0;

        amount = Mathf.Min(amount, Count(item));
        if (amount <= 0) return 0;

        int leftover = target.Add(item, amount);
        int moved = amount - leftover;

        if (moved > 0)
            Remove(item, moved);

        return moved;
    }

    public void TransferAllTo(InventoryContainer target)
    {
        if (target == null || target == this) return;

        var distinct = new List<ItemData>();

        foreach (ItemEntry e in items)
            if (e.itemData != null && !distinct.Contains(e.itemData))
                distinct.Add(e.itemData);

        foreach (ItemData item in distinct)
            TransferTo(target, item, Count(item));
    }

    // ---------------- Helpers ----------------

    /// <summary>Fills 'results' with one combined row per item (stacks merged).</summary>
    public void GetTotals(List<ItemEntry> results)
    {
        results.Clear();

        foreach (ItemEntry e in items)
        {
            if (e.itemData == null || e.amount <= 0) continue;

            ItemEntry row = results.Find(r => r.itemData == e.itemData);

            if (row == null)
            {
                results.Add(new ItemEntry
                {
                    name = e.itemData.displayName,
                    itemData = e.itemData,
                    amount = e.amount
                });
            }
            else
            {
                row.amount += e.amount;
            }
        }
    }

    private int StackLimit(ItemData item)
    {
        if (!useItemStackLimit)
            return int.MaxValue;

        return item.stackable ? Mathf.Max(1, item.maxStack) : 1;
    }

    private void Recount()
    {
        usedSlots = items.Count;
        totalItems = 0;

        foreach (ItemEntry e in items)
        {
            if (e == null) continue;

            e.name = e.itemData != null ? e.itemData.displayName : "(empty)";
            totalItems += Mathf.Max(0, e.amount);
        }
    }

    public void NotifyItemRejected(ItemData item, int amount)
    {
        ItemRejected?.Invoke(item, amount);
    }
}

/// <summary>Points at a container by id (survives scene changes) or by direct reference.</summary>
[Serializable]
public class InventoryLink
{
    [SerializeField] private string containerId;
    [SerializeField] private InventoryContainer container;

    public InventoryLink() { }
    public InventoryLink(string id) { containerId = id; }

    public InventoryContainer Value
    {
        get
        {
            if (!string.IsNullOrEmpty(containerId))
            {
                InventoryContainer byId = InventoryContainer.Get(containerId);
                if (byId != null) return byId;
            }

            return container != null ? container : null;
        }
    }
}
