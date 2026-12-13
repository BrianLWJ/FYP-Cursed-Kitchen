using System.Collections;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

/// <summary>
/// Syncs world items between players (Photon events, no PhotonView needed on the items).
///
///  * Map items are spawned locally from the shared seed, so each one has the same id on every client.
///  * Picking up: the player asks the master, the master decides who gets it (no duplicates).
///  * Dropping: spawned on every client with a unique id.
///  * Late joiners get a snapshot from the master (what was picked up, what is lying around).
///
/// Put ONE of these on a scene object in the Gameplay scene.
/// </summary>
public class NetworkItems : MonoBehaviourPunCallbacks, IOnEventCallback
{
    private const byte PickupRequestEvent = 120;   // client -> master
    private const byte PickupGrantEvent = 121;     // master -> requester
    private const byte PickupDeniedEvent = 122;    // master -> requester
    private const byte ItemAmountEvent = 123;      // master -> everyone
    private const byte ItemDroppedEvent = 124;     // dropper -> everyone
    private const byte SnapshotRequestEvent = 125; // new client -> master
    private const byte SnapshotEvent = 126;        // master -> new client

    public static NetworkItems Instance { get; private set; }

    /// <summary>True when we are in a Photon room and this scene has a NetworkItems.</summary>
    public static bool IsOnline => Instance != null && PhotonNetwork.InRoom;

    private static readonly Dictionary<string, WorldItem> Registry =
        new Dictionary<string, WorldItem>();

    [Header("References")]
    [SerializeField] private ModularProceduralMapGenerator generator;
    [SerializeField] private InventoryLink carried = new InventoryLink("Player");

    [Tooltip("Seconds after the map is generated before a joining player asks for the item snapshot.")]
    [SerializeField, Min(0f)] private float snapshotDelay = 1f;

    [Header("Pickup")]
    [Tooltip("A picked-up item is hidden at once. If the master does not answer within this time it comes back.")]
    [SerializeField, Min(0.5f)] private float pickupTimeout = 2f;

    [Header("Debug")]
    [Tooltip("Writes every step (request, grant, remove, drop) to the Console. Turn OFF when everything works.")]
    [SerializeField] private bool verbose = true;

    // State every client keeps, so ANY client can become master and still serve snapshots.
    private readonly HashSet<string> removed = new HashSet<string>();
    private readonly Dictionary<string, int> amountOverrides = new Dictionary<string, int>();
    private int dropCounter;

    private int pendingChecksum;
    private bool hasPendingChecksum;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Registry.Clear();

    // ---------------- Lifecycle ----------------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        if (generator != null)
            generator.MapGenerated += OnMapGenerated;
    }

    private void OnDestroy()
    {
        if (generator != null)
            generator.MapGenerated -= OnMapGenerated;

        if (Instance == this)
            Instance = null;
    }

    private void OnMapGenerated(IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        StartCoroutine(RequestSnapshotLater());
    }

    private IEnumerator RequestSnapshotLater()
    {
        // Wait for the spawners to finish creating the map items.
        yield return new WaitForSeconds(snapshotDelay);

        pendingChecksum = ComputeChecksum(out int count);
        hasPendingChecksum = true;

        Log($"Map items ready: {count} items, checksum {pendingChecksum}. " +
            "Every player should log the SAME two numbers.");

        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
        {
            Raise(
                SnapshotRequestEvent,
                null,
                new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient });
        }
    }

    // ---------------- Registry (used by WorldItem) ----------------

    public static void Register(WorldItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.NetworkId)) return;

        if (Registry.TryGetValue(item.NetworkId, out WorldItem existing) &&
            existing != null && existing != item)
        {
            Debug.LogError(
                $"[NetworkItems] Two items share the id '{item.NetworkId}': '{existing.name}' and '{item.name}'. " +
                "Only one of them can be picked up correctly. Is there more than one item spawner?", item);
        }

        Registry[item.NetworkId] = item;
    }

    public static void Unregister(WorldItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.NetworkId)) return;

        if (Registry.TryGetValue(item.NetworkId, out WorldItem existing) && existing == item)
            Registry.Remove(item.NetworkId);
    }

    /// <summary>Was this item already picked up before it even registered? (late joiners)</summary>
    public static bool WasRemoved(string id)
    {
        return Instance != null && Instance.removed.Contains(id);
    }

    public static bool TryGetOverride(string id, out int amount)
    {
        amount = 0;
        return Instance != null && Instance.amountOverrides.TryGetValue(id, out amount);
    }

    // ---------------- Pickup ----------------

    public static void RequestPickup(WorldItem item, InventoryContainer inventory)
    {
        if (!IsOnline || item == null || inventory == null) return;
        Instance.DoRequestPickup(item, inventory);
    }

    private void DoRequestPickup(WorldItem item, InventoryContainer inventory)
    {
        if (item.IsPending) return;   // already asked, waiting for the answer

        int fit = inventory.FitCount(item.Item, item.Amount);

        if (fit <= 0)
        {
            Log($"Pickup of '{item.Item.displayName}' refused: no room in '{inventory.Id}' " +
                $"({inventory.UsedSlots}/{inventory.MaxSlots} slots).");
            return;
        }

        Log($"Requesting {fit}x {item.Item.displayName} (id {item.NetworkId}).");

        // Hide it right away so it never looks like nothing happened. It comes back if nobody answers.
        item.SetPending(true);
        StartCoroutine(PickupTimeout(item));

        if (PhotonNetwork.IsMasterClient)
        {
            HandlePickup(PhotonNetwork.LocalPlayer.ActorNumber, item.NetworkId, fit);
            return;
        }

        Raise(
            PickupRequestEvent,
            new object[] { item.NetworkId, fit },
            new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient });
    }

    private IEnumerator PickupTimeout(WorldItem item)
    {
        yield return new WaitForSeconds(pickupTimeout);

        if (item != null && item.IsPending)
        {
            item.SetPending(false);

            Debug.LogWarning(
                $"[NetworkItems] The master did not answer for item '{item.NetworkId}'. " +
                "Is NetworkItems in the scene on EVERY player? Do all players have the same map (see the checksum log)?", this);
        }
    }

    /// <summary>Runs on the master only: decides who gets the item.</summary>
    private void HandlePickup(int requesterActor, string id, int wanted)
    {
        if (removed.Contains(id) ||
            !Registry.TryGetValue(id, out WorldItem world) ||
            world == null || world.Item == null || world.Amount <= 0)
        {
            Log($"Master: pickup of '{id}' denied (already taken, or the master has no item with this id).");
            SendDenied(requesterActor, id);
            return;
        }

        int granted = Mathf.Min(wanted, world.Amount);
        int remaining = world.Amount - granted;
        string itemId = world.Item.Id;
        string itemName = world.Item.displayName;

        ApplyAmount(id, remaining, true);   // updates every client
        SendGrant(requesterActor, itemId, granted);

        Log($"Master: gave {granted}x {itemName} ('{id}') to actor {requesterActor}, {remaining} left.");
    }

    private void SendGrant(int actor, string itemId, int granted)
    {
        if (actor == PhotonNetwork.LocalPlayer.ActorNumber)
        {
            ApplyGrant(itemId, granted);
            return;
        }

        Raise(
            PickupGrantEvent,
            new object[] { itemId, granted },
            new RaiseEventOptions { TargetActors = new[] { actor } });
    }

    private void SendDenied(int actor, string id)
    {
        if (actor == PhotonNetwork.LocalPlayer.ActorNumber)
        {
            RemoveGhost(id);
            return;
        }

        Raise(
            PickupDeniedEvent,
            new object[] { id },
            new RaiseEventOptions { TargetActors = new[] { actor } });
    }

    /// <summary>Runs on the player who asked: the item is theirs now.</summary>
    private void ApplyGrant(string itemId, int granted)
    {
        ItemData item = ItemDatabase.Get(itemId);
        InventoryContainer inventory = carried.Value;

        if (item == null || inventory == null)
        {
            Debug.LogWarning(
                $"[NetworkItems] Got {granted}x '{itemId}' but could not add it " +
                "(is the item in the ItemDatabase? is there a 'Player' container?).", this);
            return;
        }

        int leftover = inventory.Add(item, granted);
        Log($"You received {granted - leftover}x {item.displayName}.");

        // The backpack filled up while we waited: put the rest back on the floor.
        if (leftover > 0)
        {
            Vector3 position = transform.position;

            foreach (PlayerLife p in PlayerLife.Players)
            {
                if (p != null && p.IsLocal)
                {
                    position = p.transform.position + Vector3.up;
                    break;
                }
            }

            Drop(item, leftover, position, Vector3.zero);
        }
    }

    private void RemoveGhost(string id)
    {
        removed.Add(id);

        if (Registry.TryGetValue(id, out WorldItem ghost))
        {
            Registry.Remove(id);
            if (ghost != null) Destroy(ghost.gameObject);
        }
    }

    // ---------------- Amount changes ----------------

    /// <summary>Master only: an item was taken by code (e.g. the drop-off box absorbed it).</summary>
    public static void ConsumeAsMaster(WorldItem item, int taken)
    {
        if (!IsOnline || !PhotonNetwork.IsMasterClient || item == null) return;
        Instance.ApplyAmount(item.NetworkId, item.Amount - taken, true);
    }

    private void ApplyAmount(string id, int remaining, bool broadcast)
    {
        if (remaining <= 0)
        {
            removed.Add(id);
            amountOverrides.Remove(id);
        }
        else
        {
            amountOverrides[id] = remaining;
        }

        if (Registry.TryGetValue(id, out WorldItem world))
        {
            if (remaining <= 0)
            {
                // Remove from the registry right away so nobody else can take it this frame.
                Registry.Remove(id);

                if (world != null)
                {
                    world.SetAmount(0);
                    Destroy(world.gameObject);
                }
            }
            else if (world != null)
            {
                world.SetAmount(remaining);
                world.SetPending(false);   // a partial pickup: show what is left
            }
        }
        else if (remaining <= 0)
        {
            Log($"Item '{id}' was removed, but this player has no item with that id.");
        }

        if (broadcast && PhotonNetwork.InRoom)
        {
            Raise(
                ItemAmountEvent,
                new object[] { id, remaining },
                new RaiseEventOptions { Receivers = ReceiverGroup.Others });
        }
    }

    // ---------------- Dropping ----------------

    /// <summary>Drops items into the world. Everyone sees them when you are in a Photon room.</summary>
    public static void Drop(ItemData item, int amount, Vector3 position, Vector3 velocity)
    {
        if (item == null || amount <= 0) return;

        if (item.worldPrefab == null)
        {
            Debug.LogWarning($"[NetworkItems] '{item.displayName}' has no World Prefab to drop.");
            return;
        }

        if (IsOnline) Instance.DoDrop(item, amount, position, velocity);
        else SpawnWorldItem(item, amount, position, velocity, null);
    }

    private void DoDrop(ItemData item, int amount, Vector3 position, Vector3 velocity)
    {
        string id = $"d{PhotonNetwork.LocalPlayer.ActorNumber}_{dropCounter++}";

        // Right away on my screen, even if sending to the others fails.
        SpawnWorldItem(item, amount, position, velocity, id);
        Log($"Dropped {amount}x {item.displayName} as '{id}'.");

        try
        {
            Raise(
                ItemDroppedEvent,
                new object[]
                {
                    id,
                    item.Id,
                    amount,
                    new[] { position.x, position.y, position.z },
                    new[] { velocity.x, velocity.y, velocity.z }
                },
                new RaiseEventOptions { Receivers = ReceiverGroup.Others });
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[NetworkItems] Could not tell the other players about the drop: {e.Message}", this);
        }
    }

    private void ApplyDrop(string id, ItemData item, int amount, Vector3 position, Vector3 velocity)
    {
        if (item == null || item.worldPrefab == null)
        {
            Debug.LogWarning(
                $"[NetworkItems] A dropped item '{id}' could not be shown: unknown item or no World Prefab " +
                "(is it in the ItemDatabase?).", this);
            return;
        }

        if (removed.Contains(id) || Registry.ContainsKey(id)) return;

        SpawnWorldItem(item, amount, position, velocity, id);
        Log($"Another player dropped {amount}x {item.displayName} as '{id}'.");
    }

    private static WorldItem SpawnWorldItem(
        ItemData item, int amount, Vector3 position, Vector3 velocity, string id)
    {
        GameObject go = Instantiate(item.worldPrefab, position, Quaternion.identity);
        WorldItem world = go.GetComponent<WorldItem>();

        if (world == null)
        {
            // The World Prefab has no WorldItem: add what a pickup needs, so the drop still works.
            Debug.LogWarning(
                $"[NetworkItems] The World Prefab of '{item.displayName}' has no WorldItem component. " +
                "Adding one at runtime. (Add WorldItem to that prefab to remove this warning.)", go);

            world = go.AddComponent<WorldItem>();
        }

        // A pickup needs a Collider (to be looked at) and a Rigidbody (to fall to the floor).
        if (go.GetComponentInChildren<Collider>() == null)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();

            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;

                for (int i = 1; i < renderers.Length; i++)
                    b.Encapsulate(renderers[i].bounds);

                BoxCollider box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center);

                Vector3 size = go.transform.InverseTransformVector(b.size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            else
            {
                go.AddComponent<SphereCollider>().radius = 0.3f;
            }
        }

        if (go.GetComponent<Rigidbody>() == null)
            go.AddComponent<Rigidbody>();

        world.Setup(item, amount);

        if (!string.IsNullOrEmpty(id))
        {
            world.SetNetworkId(id);
            Register(world);
        }

        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
            rb.linearVelocity = velocity;

        return world;
    }

    // ---------------- Snapshot (late joiners) ----------------

    private void SendSnapshot(int actor)
    {
        List<string> changeIds = new List<string>();
        List<int> changeAmounts = new List<int>();

        foreach (var pair in amountOverrides)
        {
            if (removed.Contains(pair.Key)) continue;

            changeIds.Add(pair.Key);
            changeAmounts.Add(pair.Value);
        }

        List<string> dropIds = new List<string>();
        List<string> dropItems = new List<string>();
        List<int> dropAmounts = new List<int>();
        List<float> dropPositions = new List<float>();

        foreach (var pair in Registry)
        {
            WorldItem world = pair.Value;

            if (world == null || world.Item == null) continue;
            if (!pair.Key.StartsWith("d")) continue;   // only dropped items. Map items already exist there

            dropIds.Add(pair.Key);
            dropItems.Add(world.Item.Id);
            dropAmounts.Add(world.Amount);

            Vector3 p = world.transform.position;
            dropPositions.Add(p.x);
            dropPositions.Add(p.y);
            dropPositions.Add(p.z);
        }

        // Nothing taken or dropped yet = the master's map items are still the original ones,
        // so the new player can compare them with its own.
        bool unchanged = removed.Count == 0 && amountOverrides.Count == 0 && dropIds.Count == 0;
        int masterChecksum = ComputeChecksum(out int masterCount);

        object[] data =
        {
            new List<string>(removed).ToArray(),
            changeIds.ToArray(),
            changeAmounts.ToArray(),
            dropIds.ToArray(),
            dropItems.ToArray(),
            dropAmounts.ToArray(),
            dropPositions.ToArray(),
            unchanged ? 1 : 0,
            masterChecksum
        };

        Raise(
            SnapshotEvent,
            data,
            new RaiseEventOptions { TargetActors = new[] { actor } });

        Log($"Master: sent the item snapshot to actor {actor} ({masterCount} map items, checksum {masterChecksum}).");
    }

    private void ApplySnapshot(object[] data)
    {
        // Is this player's map the same as the master's? (before any removal is applied)
        bool masterUnchanged = data.Length > 7 && (int)data[7] == 1;
        int masterChecksum = data.Length > 8 ? (int)data[8] : 0;

        if (masterUnchanged && hasPendingChecksum)
        {
            if (masterChecksum == pendingChecksum)
            {
                Log("Map items match the master's.");
            }
            else
            {
                Debug.LogError(
                    $"[NetworkItems] ITEMS OUT OF SYNC with the master (yours {pendingChecksum}, master {masterChecksum}). " +
                    "Picked-up items will vanish for the wrong players. Check: every player generates the map from the " +
                    "same seed (NetworkedMapStarter), there is only ONE MapObjectSpawner, and everyone runs the same build.", this);
            }
        }

        string[] removedIds = (string[])data[0];
        string[] changeIds = (string[])data[1];
        int[] changeAmounts = (int[])data[2];
        string[] dropIds = (string[])data[3];
        string[] dropItems = (string[])data[4];
        int[] dropAmounts = (int[])data[5];
        float[] dropPositions = (float[])data[6];

        foreach (string id in removedIds)
            ApplyAmount(id, 0, false);

        for (int i = 0; i < changeIds.Length; i++)
            ApplyAmount(changeIds[i], changeAmounts[i], false);

        for (int i = 0; i < dropIds.Length; i++)
        {
            Vector3 position = new Vector3(
                dropPositions[i * 3], dropPositions[i * 3 + 1], dropPositions[i * 3 + 2]);

            ApplyDrop(dropIds[i], ItemDatabase.Get(dropItems[i]), dropAmounts[i], position, Vector3.zero);
        }
    }

    // ---------------- Receiving ----------------

    public void OnEvent(EventData photonEvent)
    {
        switch (photonEvent.Code)
        {
            case PickupRequestEvent:
                if (PhotonNetwork.IsMasterClient)
                {
                    object[] d = (object[])photonEvent.CustomData;
                    HandlePickup(photonEvent.Sender, (string)d[0], (int)d[1]);
                }
                break;

            case PickupGrantEvent:
                {
                    object[] d = (object[])photonEvent.CustomData;
                    ApplyGrant((string)d[0], (int)d[1]);
                    break;
                }

            case PickupDeniedEvent:
                {
                    object[] d = (object[])photonEvent.CustomData;
                    RemoveGhost((string)d[0]);
                    break;
                }

            case ItemAmountEvent:
                {
                    object[] d = (object[])photonEvent.CustomData;
                    ApplyAmount((string)d[0], (int)d[1], false);
                    break;
                }

            case ItemDroppedEvent:
                {
                    object[] d = (object[])photonEvent.CustomData;
                    float[] p = (float[])d[3];
                    float[] v = (float[])d[4];

                    ApplyDrop(
                        (string)d[0],
                        ItemDatabase.Get((string)d[1]),
                        (int)d[2],
                        new Vector3(p[0], p[1], p[2]),
                        new Vector3(v[0], v[1], v[2]));
                    break;
                }

            case SnapshotRequestEvent:
                if (PhotonNetwork.IsMasterClient)
                    SendSnapshot(photonEvent.Sender);
                break;

            case SnapshotEvent:
                ApplySnapshot((object[])photonEvent.CustomData);
                break;
        }
    }

    // ---------------- Helpers ----------------

    private static bool Raise(byte code, object content, RaiseEventOptions options)
    {
        bool sent = PhotonNetwork.RaiseEvent(code, content, options, SendOptions.SendReliable);

        if (!sent)
            Debug.LogWarning($"[NetworkItems] Event {code} was not sent (not connected to the room?).");

        return sent;
    }

    private void Log(string message)
    {
        if (verbose)
            Debug.Log("[NetworkItems] " + message, this);
    }

    /// <summary>A number that is the same on every player when the map items are the same.</summary>
    private static int ComputeChecksum(out int count)
    {
        unchecked
        {
            int sum = 0;
            count = 0;

            foreach (var pair in Registry)
            {
                WorldItem world = pair.Value;

                if (world == null || world.Item == null) continue;
                if (!pair.Key.StartsWith("m")) continue;   // map items only

                int hash = StableHash(pair.Key);
                hash = hash * 31 + StableHash(world.Item.Id);
                hash = hash * 31 + world.Amount;

                sum += hash;   // adding makes the order of the items irrelevant
                count++;
            }

            return sum;
        }
    }

    private static int StableHash(string text)
    {
        unchecked
        {
            int hash = (int)2166136261;

            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return hash;
        }
    }
}