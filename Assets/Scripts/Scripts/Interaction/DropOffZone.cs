using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class DropOffZone : MonoBehaviour
{
    [Header("Containers")]
    [SerializeField] private InventoryLink player = new InventoryLink("Player");
    [SerializeField] private InventoryLink temporary = new InventoryLink("Temporary");

    [Header("Detection")]
    [Tooltip("Objects (WorldItem) placed or dropped inside the box are absorbed.")]
    [SerializeField] private bool detectDroppedObjects = true;

    [Tooltip("Walking into the box also moves your whole backpack into Temporary.")]
    [SerializeField] private bool depositCarriedWhenPlayerInside = false;

    [SerializeField] private LayerMask detectMask = ~0;
    [SerializeField, Min(0.05f)] private float scanInterval = 0.2f;

    [Header("Visual pile (display only)")]
    [SerializeField] private bool showPile = true;
    [SerializeField, Min(1)] private int maxPileObjects = 30;

    private BoxCollider box;
    private readonly Collider[] buffer = new Collider[64];
    private readonly HashSet<WorldItem> seen = new HashSet<WorldItem>();
    private readonly List<GameObject> pile = new List<GameObject>();
    private InventoryContainer subscribedTo;
    private float nextScan;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true; // the collider only defines the size of the zone
    }

    private void OnEnable() => Subscribe();
    private void OnDisable() => Unsubscribe();

    private void Update()
    {
        if (Time.time < nextScan) return;
        nextScan = Time.time + scanInterval;

        Subscribe();
        Scan();
    }

    // ---------------- Detection ----------------

    private void Scan()
    {
        InventoryContainer temp = temporary.Value;
        if (temp == null) return;

        Vector3 center = transform.TransformPoint(box.center);
        Vector3 scale = transform.lossyScale;
        Vector3 half = new Vector3(
            box.size.x * Mathf.Abs(scale.x),
            box.size.y * Mathf.Abs(scale.y),
            box.size.z * Mathf.Abs(scale.z)) * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(
            center,
            half,
            buffer,
            transform.rotation,
            detectMask,
            QueryTriggerInteraction.Collide);

        seen.Clear();
        bool playerInside = false;

        // In a Photon room only the master absorbs dropped objects,
        // otherwise every player would add the same item to the shared box.
        bool absorbDropped = detectDroppedObjects &&
                             (!NetworkItems.IsOnline || PhotonNetwork.IsMasterClient);

        for (int i = 0; i < count; i++)
        {
            Collider col = buffer[i];

            if (depositCarriedWhenPlayerInside)
            {
                // Only MY player counts (teammates' copies are in the scene too).
                PlayerLife life = col.GetComponentInParent<PlayerLife>();
                if (life != null && life.IsLocal) playerInside = true;
            }

            if (!absorbDropped) continue;

            WorldItem worldItem = col.GetComponentInParent<WorldItem>();

            if (worldItem == null || worldItem.Item == null) continue;
            if (!seen.Add(worldItem)) continue; // several colliders, one item

            int amount = worldItem.Amount;
            int leftover = temp.Add(worldItem.Item, amount);
            int taken = amount - leftover;

            if (taken <= 0) continue;

            if (NetworkItems.IsOnline)
                NetworkItems.ConsumeAsMaster(worldItem, taken);   // removed for every player
            else if (leftover <= 0)
                Destroy(worldItem.gameObject);
            else
                worldItem.SetAmount(leftover);                    // Temporary full: leave the rest
        }

        if (playerInside)
        {
            InventoryContainer carried = player.Value;
            if (carried != null) carried.TransferAllTo(temp);
        }
    }

    // ---------------- Visual pile ----------------

    private void Subscribe()
    {
        InventoryContainer container = temporary.Value;

        if (container == null || container == subscribedTo) return;

        Unsubscribe();
        subscribedTo = container;
        subscribedTo.Changed += RebuildPile;
        RebuildPile();
    }

    private void Unsubscribe()
    {
        if (subscribedTo != null)
            subscribedTo.Changed -= RebuildPile;

        subscribedTo = null;
    }

    private void RebuildPile()
    {
        foreach (GameObject p in pile)
            if (p != null) Destroy(p);

        pile.Clear();

        if (!showPile || subscribedTo == null || box == null) return;

        foreach (ItemEntry entry in subscribedTo.Items)
        {
            if (entry.itemData == null || entry.itemData.worldPrefab == null)
                continue;

            for (int i = 0; i < entry.amount; i++)
            {
                if (pile.Count >= maxPileObjects) return;

                Vector3 local = box.center + new Vector3(
                    Random.Range(-box.size.x / 2f, box.size.x / 2f) * 0.9f,
                    -box.size.y / 2f,
                    Random.Range(-box.size.z / 2f, box.size.z / 2f) * 0.9f);

                GameObject visual = Instantiate(
                    entry.itemData.worldPrefab,
                    transform.TransformPoint(local),
                    Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                    transform);

                // Display only: no pickup, no physics, never re-detected.
                WorldItem pickup = visual.GetComponent<WorldItem>();
                if (pickup != null) Destroy(pickup);

                Rigidbody rb = visual.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;

                pile.Add(visual);
            }
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider b = GetComponent<BoxCollider>();
        if (b == null) return;

        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
