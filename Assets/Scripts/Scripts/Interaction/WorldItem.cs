using UnityEngine;

public class WorldItem : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData item;

    [Tooltip("Random amount range. The map spawner rolls it from the shared seed, so everyone sees the same amount.")]
    [SerializeField] private Vector2Int amountRange = new Vector2Int(1, 1);

    [Header("Which container receives picked-up items?")]
    [SerializeField] private InventoryLink carried = new InventoryLink("Player");

    private string networkId;
    private Renderer[] renderers;
    private bool pending;

    public ItemData Item => item;
    public int Amount { get; private set; } = 1;
    public string NetworkId => networkId;

    /// <summary>True while we wait for the master to answer a pickup request.</summary>
    public bool IsPending => pending;

    private void Awake()
    {
        // Reuse the FoodSO already set on FoodSOHolder if Item wasn't assigned.
        if (item == null)
        {
            FoodSOHolder holder = GetComponent<FoodSOHolder>();

            if (holder != null)
                item = holder.foodData;
        }

        // Same on every client. The spawner / drop code sets the real amount.
        Amount = Mathf.Max(1, amountRange.x);
    }

    private void Start()
    {
        // Items placed by hand in the scene get an id from their position (same on every client).
        if (string.IsNullOrEmpty(networkId))
        {
            Vector3 p = transform.position;

            networkId = "s" +
                Mathf.RoundToInt(p.x * 100f) + "_" +
                Mathf.RoundToInt(p.y * 100f) + "_" +
                Mathf.RoundToInt(p.z * 100f);
        }

        // A late joiner: this item was already taken (or reduced) before we got here.
        if (NetworkItems.WasRemoved(networkId))
        {
            Destroy(gameObject);
            return;
        }

        if (NetworkItems.TryGetOverride(networkId, out int knownAmount))
            Amount = knownAmount;

        NetworkItems.Register(this);
    }

    private void OnDestroy()
    {
        NetworkItems.Unregister(this);
    }

    public void SetNetworkId(string id)
    {
        networkId = id;
    }

    /// <summary>Rolls an amount in the Amount Range using the given (seeded) random.</summary>
    public int RollAmount(System.Random random)
    {
        int min = Mathf.Max(1, amountRange.x);
        int max = Mathf.Max(min, amountRange.y);
        return random.Next(min, max + 1);
    }

    public void Setup(ItemData newItem, int amount)
    {
        item = newItem;
        Amount = amount;
    }

    public void SetAmount(int amount)
    {
        Amount = amount;
    }

    /// <summary>Hides the item while a pickup is waiting for the master's answer.</summary>
    public void SetPending(bool value)
    {
        if (pending == value) return;
        pending = value;

        if (renderers == null)
            renderers = GetComponentsInChildren<Renderer>(true);

        foreach (Renderer r in renderers)
            if (r != null) r.enabled = !value;
    }

    public void Interact()
    {
        if (item == null || pending) return;

        InventoryContainer inventory = carried.Value;

        if (inventory == null)
        {
            Debug.LogWarning("WorldItem: no 'Player' container found.", this);
            return;
        }

        // In a Photon room the master decides who gets the item (no duplicates).
        if (NetworkItems.IsOnline)
        {
            NetworkItems.RequestPickup(this, inventory);
            return;
        }

        int leftover = inventory.Add(item, Amount);

        if (leftover <= 0)
        {
            // SUCCESS: item fully picked up offline, play sound
            var pickupAudio = GetComponent<PickupAudio>();
            if (pickupAudio != null)
                pickupAudio.PlayPickupSound();

            Destroy(gameObject);
        }
        else
        {
            // Partial pickup: only part fit, but still a success for that part.
            Amount = leftover;

            var pickupAudio = GetComponent<PickupAudio>();
            if (pickupAudio != null)
                pickupAudio.PlayPickupSound();
        }
    }
}