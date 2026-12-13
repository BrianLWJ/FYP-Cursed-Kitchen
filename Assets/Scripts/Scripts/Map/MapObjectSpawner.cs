
using System;
using System.Collections.Generic;
using UnityEngine;

public class MapObjectSpawner : MonoBehaviour
{
    [Serializable]
    public class SpawnableObject
    {
        public string objectName;
        public GameObject prefab;

        [Min(0)]
        public int weight = 1;

        [Min(0f)]
        public float clearRadius = 0.5f;

        public float yOffset = 0f;
        public bool randomYRotation = true;

        [Header("Ingredient Balancing")]
        public ItemData itemData;

        [Min(1)]
        public int targetStock = 10;
    }

    [Header("References")]
    [SerializeField]
    private ModularProceduralMapGenerator generator;

    [SerializeField]
    private InventoryContainer permanentInventory;

    [Header("Objects")]
    [SerializeField]
    private List<SpawnableObject> spawnables =
        new List<SpawnableObject>();

    [Header("Amount Per Room")]
    [SerializeField, Min(0)]
    private int minPerRoom = 1;

    [SerializeField, Min(0)]
    private int maxPerRoom = 4;

    [SerializeField, Range(0f, 1f)]
    private float emptyRoomChance = 0.1f;

    [SerializeField]
    private bool skipStartRoom = true;

    [Header("Placement")]
    [SerializeField]
    private float edgeMargin = 1.5f;

    [SerializeField, Min(1)]
    private int attemptsPerObject = 20;

    [SerializeField]
    private LayerMask groundMask = ~0;

    [SerializeField]
    private float raycastHeight = 5f;

    [Header("Ingredient Balancing")]
    [Tooltip("Maximum boost for ingredients with low stock.")]
    [SerializeField, Min(1f)]
    private float maxScarcityMultiplier = 4f;

    [Tooltip("Minimum weight multiplier for overstocked ingredients.")]
    [SerializeField, Range(0.01f, 1f)]
    private float minScarcityMultiplier = 0.25f;

    [Header("Seed (0 = random). In multiplayer NetworkedMapStarter sets this.")]
    [SerializeField]
    private int randomSeed = 0;

    private System.Random random;
    private int spawnCounter;

    // Tracks items already spawned during this map generation.
    private Dictionary<ItemData, int> plannedSpawnAmounts =
        new Dictionary<ItemData, int>();

    private struct Placed
    {
        public Vector3 position;
        public float radius;
    }

    /// <summary>
    /// Called by NetworkedMapStarter so every client
    /// scatters the same items.
    /// </summary>
    public void SetSeed(int seed)
    {
        randomSeed = seed;
    }

    private void OnEnable()
    {
        if (generator != null)
            generator.MapGenerated += OnMapGenerated;
    }

    private void OnDisable()
    {
        if (generator != null)
            generator.MapGenerated -= OnMapGenerated;
    }

    private void OnMapGenerated(
        IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        if (!HasValidSpawnable())
        {
            Debug.LogWarning(
                "Object spawner: no valid spawnable assigned.", this);
            return;
        }

        if (groundMask.value == 0)
        {
            Debug.LogWarning(
                "Object spawner: Ground Mask is set to Nothing. " +
                "Select your Ground layer.", this);
            return;
        }

        // Find Permanent inventory if not assigned.
        if (permanentInventory == null)
        {
            permanentInventory =
                InventoryContainer.Get("Permanent");
        }

        if (permanentInventory == null)
        {
            Debug.LogWarning(
                "Object spawner: Permanent inventory not found. " +
                "Using normal weighted spawning.", this);
        }

        // Reset projected stock for the new map.
        plannedSpawnAmounts.Clear();

        // Make freshly spawned room colliders visible to raycasts.
        Physics.SyncTransforms();

        random = randomSeed == 0
            ? new System.Random()
            : new System.Random(randomSeed);

        spawnCounter = 0;

        int total = 0;

        foreach (var room in rooms)
        {
            if (room.instance == null)
                continue;

            if (skipStartRoom && room.isStart)
                continue;

            if (random.NextDouble() < emptyRoomChance)
                continue;

            total += SpawnInRoom(room);
        }

        Debug.Log(
            $"Object spawner: spawned {total} objects.", this);
    }

    private int SpawnInRoom(
        ModularProceduralMapGenerator.RoomArea room)
    {
        int count = random.Next(
            minPerRoom,
            Mathf.Max(minPerRoom, maxPerRoom) + 1);

        List<Placed> placed = new List<Placed>();

        int spawned = 0;

        for (int i = 0; i < count; i++)
        {
            // Choose ingredient based on Permanent inventory stock.
            SpawnableObject choice = GetRandomSpawnable();

            if (choice == null)
                break;

            for (int attempt = 0;
                 attempt < attemptsPerObject;
                 attempt++)
            {
                if (!TryGetPoint(
                    room.bounds,
                    room.instance.transform,
                    out Vector3 point))
                    continue;

                if (Overlaps(
                    point,
                    choice.clearRadius,
                    placed))
                    continue;

                Quaternion rotation = choice.randomYRotation
                    ? Quaternion.Euler(
                        0f,
                        (float)(random.NextDouble() * 360.0),
                        0f)
                    : Quaternion.identity;

                GameObject spawnedObject = Instantiate(
                    choice.prefab,
                    point + Vector3.up * choice.yOffset,
                    rotation,
                    room.instance.transform
                );

                WorldItem worldItem =
                    spawnedObject.GetComponent<WorldItem>();

                int spawnedAmount = 1;

                if (worldItem != null)
                {
                    worldItem.SetNetworkId("m" + spawnCounter);

                    spawnedAmount =
                        worldItem.RollAmount(random);

                    worldItem.SetAmount(spawnedAmount);
                }

                // Track projected ingredient stock.
                // This prevents repeated selection of the same
                // ingredient throughout map generation.
                if (choice.itemData != null)
                {
                    if (!plannedSpawnAmounts.ContainsKey(
                        choice.itemData))
                    {
                        plannedSpawnAmounts[choice.itemData] = 0;
                    }

                    plannedSpawnAmounts[choice.itemData] +=
                        spawnedAmount;
                }

                spawnCounter++;

                placed.Add(new Placed
                {
                    position = point,
                    radius = choice.clearRadius
                });

                spawned++;
                break;
            }
        }

        return spawned;
    }

    private bool TryGetPoint(
        Bounds bounds,
        Transform roomTransform,
        out Vector3 point)
    {
        point = default;

        float margin = Mathf.Min(
            edgeMargin,
            Mathf.Min(
                bounds.extents.x,
                bounds.extents.z) - 0.01f);

        margin = Mathf.Max(0f, margin);

        float x = Mathf.Lerp(
            bounds.min.x + margin,
            bounds.max.x - margin,
            (float)random.NextDouble());

        float z = Mathf.Lerp(
            bounds.min.z + margin,
            bounds.max.z - margin,
            (float)random.NextDouble());

        Vector3 origin = new Vector3(
            x,
            bounds.max.y + raycastHeight,
            z);

        float distance =
            bounds.size.y + raycastHeight * 2f;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            distance,
            groundMask,
            QueryTriggerInteraction.Ignore);

        // Take the lowest ground hit belonging to THIS room.
        bool found = false;

        float lowestY = float.PositiveInfinity;

        foreach (RaycastHit hit in hits)
        {
            if (!hit.collider.transform.IsChildOf(roomTransform))
                continue;

            if (hit.point.y < lowestY)
            {
                lowestY = hit.point.y;
                point = hit.point;
                found = true;
            }
        }

        return found;
    }

    private static bool Overlaps(
        Vector3 point,
        float radius,
        List<Placed> placed)
    {
        foreach (Placed p in placed)
        {
            float min = p.radius + radius;

            if ((p.position - point).sqrMagnitude < min * min)
                return true;
        }

        return false;
    }

    private bool HasValidSpawnable()
    {
        foreach (SpawnableObject s in spawnables)
        {
            if (s != null &&
                s.prefab != null &&
                s.weight > 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Selects an ingredient using its base weight
    /// multiplied by its current scarcity.
    /// </summary>
    private SpawnableObject GetRandomSpawnable()
    {
        double totalWeight = 0;

        List<double> effectiveWeights =
            new List<double>();

        foreach (SpawnableObject s in spawnables)
        {
            if (s == null ||
                s.prefab == null ||
                s.weight <= 0)
            {
                effectiveWeights.Add(0);
                continue;
            }

            double finalWeight = s.weight;

            if (permanentInventory != null &&
                s.itemData != null)
            {
                // Actual Permanent inventory stock.
                int currentStock =
                    permanentInventory.Count(s.itemData);

                // Items already spawned in this map.
                int plannedStock = 0;

                plannedSpawnAmounts.TryGetValue(
                    s.itemData,
                    out plannedStock);

                int totalStock =
                    currentStock + plannedStock;

                // Calculate ingredient scarcity.
                float scarcityMultiplier =
                    (float)s.targetStock /
                    (totalStock + 1f);

                scarcityMultiplier = Mathf.Clamp(
                    scarcityMultiplier,
                    minScarcityMultiplier,
                    maxScarcityMultiplier);

                finalWeight *= scarcityMultiplier;
            }

            effectiveWeights.Add(finalWeight);
            totalWeight += finalWeight;
        }

        if (totalWeight <= 0)
            return null;

        // Weighted random selection.
        double roll =
            random.NextDouble() * totalWeight;

        for (int i = 0; i < spawnables.Count; i++)
        {
            roll -= effectiveWeights[i];

            if (roll < 0)
                return spawnables[i];
        }

        return null;
    }
}
