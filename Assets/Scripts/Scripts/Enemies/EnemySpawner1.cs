using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

public class EnemySpawner : MonoBehaviour
{
    [Header("Generator")]
    [SerializeField] private ModularProceduralMapGenerator generator;

    [Header("Order Evaluation")]
    [SerializeField] private OrderEvaluation orderEvaluation;

    [Header("Enemies")]
    [SerializeField] private List<EnemyDataSO> enemies = new();

    [Header("Spawn Settings")]
    [SerializeField, Min(0)] private int minEnemiesPerMap = 2;
    [SerializeField, Min(0)] private int maxEnemiesPerMap = 6;
    [SerializeField, Min(1)] private int maxInstancesPerEnemy = 3;
    [SerializeField, Min(0f)] private float edgeMargin = 2f;

    [Header("Retry Settings")]
    [SerializeField, Min(1)] private int roomAttemptsPerSpawn = 6;
    [SerializeField, Min(1)] private int pointAttemptsPerRoom = 15;
    [SerializeField, Min(1)] private int extraMinimumAttempts = 10;

    [Header("NavMesh")]
    [SerializeField] private RuntimeNavMeshBaker navMeshBaker;
    [SerializeField] private float navMeshTimeout = 30f;

    [Header("Random")]
    [SerializeField] private int randomSeed = 0;

    private bool subscribed;
    private bool spawning;
    private bool spawned;

    private Coroutine spawnCoroutine;

    // Stats for logging.
    private int totalAttempts;
    private int totalFailures;

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        if (generator == null)
            return;

        Debug.Log("[EnemySpawner] Waiting for map generation.");
    }

    private void OnDisable()
    {
        Unsubscribe();

        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }

        spawning = false;
    }

    // ---------------- Events ----------------

    private void Subscribe()
    {
        if (subscribed)
            return;

        if (generator == null)
        {
            Debug.LogError("[EnemySpawner] Generator is not assigned!", this);
            return;
        }

        generator.MapGenerated += OnMapGenerated;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || generator == null)
            return;

        generator.MapGenerated -= OnMapGenerated;
        subscribed = false;
    }

    private void OnMapGenerated(
        IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        if (spawning || spawned)
            return;

        Debug.Log($"[EnemySpawner] Map generated. Rooms: {rooms.Count}");

        if (spawnCoroutine != null)
            StopCoroutine(spawnCoroutine);

        spawnCoroutine = StartCoroutine(
            SpawnRoutine(
                new List<ModularProceduralMapGenerator.RoomArea>(rooms)
            )
        );
    }

    // ---------------- Helpers ----------------

    private bool IsAllowedToSpawn()
    {
        return !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;
    }

    private void EndRoutine()
    {
        spawning = false;
        spawnCoroutine = null;
    }

    private float GetChance(EnemyDataSO enemy)
    {
        float chance = orderEvaluation != null
            ? orderEvaluation.GetSpawnChance(enemy.baseSpawnChance)
            : enemy.baseSpawnChance;

        return Mathf.Clamp01(chance);
    }

    /// <summary>
    /// Weighted pick using spawn chances as weights.
    /// If every weight is zero, falls back to a uniform pick so the
    /// minimum is still guaranteed.
    /// </summary>
    private static EnemyDataSO PickWeighted(
        List<EnemyDataSO> candidates,
        Dictionary<EnemyDataSO, float> chances,
        System.Random random)
    {
        float total = 0f;

        foreach (EnemyDataSO enemy in candidates)
            total += chances[enemy];

        if (total <= 0f)
            return candidates[random.Next(candidates.Count)];

        float roll = (float)(random.NextDouble() * total);

        foreach (EnemyDataSO enemy in candidates)
        {
            roll -= chances[enemy];

            if (roll <= 0f)
                return enemy;
        }

        return candidates[candidates.Count - 1];
    }

    // ---------------- Main Spawn Routine ----------------

    private IEnumerator SpawnRoutine(
        List<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        spawning = true;
        totalAttempts = 0;
        totalFailures = 0;

        yield return null;

        if (!IsAllowedToSpawn())
        {
            Debug.Log("[EnemySpawner] Not Master Client.");
            EndRoutine();
            yield break;
        }

        // Wait for NavMesh.
        if (navMeshBaker != null)
        {
            float timeout = navMeshTimeout;

            while (!navMeshBaker.IsReady && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (!navMeshBaker.IsReady)
            {
                Debug.LogError("[EnemySpawner] NavMesh timeout!", this);
                EndRoutine();
                yield break;
            }
        }

        if (!IsAllowedToSpawn())
        {
            EndRoutine();
            yield break;
        }

        System.Random random = randomSeed == 0
            ? new System.Random()
            : new System.Random(randomSeed);

        // Split rooms into start room and free rooms.
        Vector3 startCenter = Vector3.zero;
        List<ModularProceduralMapGenerator.RoomArea> free = new();

        foreach (var room in rooms)
        {
            if (room.bounds.size.x <= 0f || room.bounds.size.z <= 0f)
                continue;

            if (room.isStart)
                startCenter = room.bounds.center;
            else
                free.Add(room);
        }

        Debug.Log($"[EnemySpawner] Free rooms: {free.Count}");

        if (free.Count == 0)
        {
            Debug.LogWarning("[EnemySpawner] No available enemy rooms.");
            EndRoutine();
            yield break;
        }

        // Valid enemies + their chances.
        List<EnemyDataSO> validEnemies = new();
        Dictionary<EnemyDataSO, float> chances = new();

        foreach (EnemyDataSO enemy in enemies)
        {
            if (enemy == null || enemy.prefab == null)
                continue;

            if (chances.ContainsKey(enemy))
                continue; // ignore duplicates in the list

            validEnemies.Add(enemy);
            chances[enemy] = GetChance(enemy);
        }

        if (validEnemies.Count == 0)
        {
            Debug.LogWarning("[EnemySpawner] No valid enemy prefabs assigned.");
            EndRoutine();
            yield break;
        }

        // Limits. Rooms are NOT a hard cap: if rooms run out, they are reused.
        int capacity = validEnemies.Count * maxInstancesPerEnemy;

        int spawnLimit = orderEvaluation != null
            ? orderEvaluation.GetMaxEnemies(maxEnemiesPerMap)
            : maxEnemiesPerMap;

        spawnLimit = Mathf.Clamp(spawnLimit, 0, maxEnemiesPerMap);
        spawnLimit = Mathf.Min(spawnLimit, capacity);

        int minimumSpawn = Mathf.Min(minEnemiesPerMap, spawnLimit);

        if (spawnLimit == 0)
        {
            Debug.LogWarning("[EnemySpawner] Spawn limit is zero.");
            EndRoutine();
            yield break;
        }

        Debug.Log(
            $"[EnemySpawner] Enemy pool: {validEnemies.Count} types, " +
            $"capacity {capacity} | Minimum: {minimumSpawn} | Maximum: {spawnLimit}"
        );

        foreach (EnemyDataSO enemy in validEnemies)
        {
            Debug.Log(
                $"[EnemySpawner]   {enemy.name}: chance {chances[enemy]:0.00}"
            );
        }

        EnemyBase.DestroyAll();

        Dictionary<EnemyDataSO, int> spawnCounts = new();
        int[] roomUsage = new int[free.Count];
        int spawnedCount = 0;

        // ---------- Phase 1: guaranteed minimum (weighted pick) ----------
        int minimumAttempts = 0;
        int maxMinimumAttempts = minimumSpawn + extraMinimumAttempts;

        while (spawnedCount < minimumSpawn &&
               minimumAttempts < maxMinimumAttempts)
        {
            if (!IsAllowedToSpawn())
                break;

            List<EnemyDataSO> available = new();

            foreach (EnemyDataSO enemy in validEnemies)
            {
                spawnCounts.TryGetValue(enemy, out int count);

                if (count < maxInstancesPerEnemy)
                    available.Add(enemy);
            }

            if (available.Count == 0)
                break;

            EnemyDataSO selected = PickWeighted(available, chances, random);

            minimumAttempts++;

            if (TrySpawnEnemy(
                selected, free, roomUsage, startCenter, random))
            {
                spawnCounts.TryGetValue(selected, out int count);
                spawnCounts[selected] = count + 1;
                spawnedCount++;
            }

            yield return null;
        }

        // ---------- Phase 2: extra enemies (independent rolls) ----------
        List<EnemyDataSO> shuffledEnemies = new(validEnemies);
        Shuffle(shuffledEnemies, random);

        foreach (EnemyDataSO enemy in shuffledEnemies)
        {
            if (spawnedCount >= spawnLimit)
                break;

            spawnCounts.TryGetValue(enemy, out int count);

            for (int slot = count; slot < maxInstancesPerEnemy; slot++)
            {
                if (spawnedCount >= spawnLimit)
                    break;

                if (!IsAllowedToSpawn())
                    break;

                // A failed roll only skips this slot; everything else
                // keeps going.
                if (random.NextDouble() >= chances[enemy])
                    continue;

                if (TrySpawnEnemy(
                    enemy, free, roomUsage, startCenter, random))
                {
                    spawnCounts.TryGetValue(enemy, out int current);
                    spawnCounts[enemy] = current + 1;
                    spawnedCount++;
                }

                yield return null;
            }
        }

        Debug.Log(
            $"[EnemySpawner] Finished: {spawnedCount}/{spawnLimit} enemies | " +
            $"Minimum requested: {minimumSpawn} | " +
            $"Attempts: {totalAttempts} | Failures: {totalFailures}"
        );

        if (spawnedCount < minimumSpawn)
        {
            Debug.LogWarning(
                "[EnemySpawner] Could not reach minimum enemy count. " +
                "Check available rooms and valid NavMesh positions."
            );
        }

        spawned = spawnedCount > 0;
        EndRoutine();
    }

    // ---------------- Single Spawn ----------------

    /// <summary>
    /// Tries several rooms and several NavMesh points for one enemy.
    /// Returns true if an enemy was successfully spawned and initialised.
    /// </summary>
    private bool TrySpawnEnemy(
        EnemyDataSO enemy,
        List<ModularProceduralMapGenerator.RoomArea> free,
        int[] roomUsage,
        Vector3 startCenter,
        System.Random random)
    {
        totalAttempts++;

        if (!IsAllowedToSpawn())
        {
            totalFailures++;
            return false;
        }

        List<int> roomOrder = BuildRoomOrder(
            free,
            roomUsage,
            startCenter,
            enemy.minDistanceFromStart,
            random
        );

        int roomsToTry = Mathf.Min(roomAttemptsPerSpawn, roomOrder.Count);
        Vector3 position = Vector3.zero;
        int chosenRoom = -1;

        for (int i = 0; i < roomsToTry; i++)
        {
            int index = roomOrder[i];

            if (TryRandomPoint(free[index].bounds, random, out position))
            {
                chosenRoom = index;
                break;
            }
        }

        if (chosenRoom < 0)
        {
            totalFailures++;

            Debug.LogWarning(
                $"[EnemySpawner] No NavMesh position found for {enemy.name} " +
                $"after trying {roomsToTry} room(s)."
            );

            return false;
        }

        string prefabPath = string.IsNullOrEmpty(enemy.resourcePath)
            ? enemy.prefab.name
            : enemy.resourcePath;

        Quaternion rotation = Quaternion.Euler(0f, random.Next(360), 0f);
        GameObject instance = null;

        try
        {
            if (PhotonNetwork.InRoom)
            {
                instance = PhotonNetwork.InstantiateRoomObject(
                    prefabPath,
                    position,
                    rotation
                );
            }
            else
            {
                instance = Instantiate(enemy.prefab, position, rotation);
            }
        }
        catch (System.Exception exception)
        {
            totalFailures++;

            Debug.LogError(
                $"[EnemySpawner] Failed to spawn {enemy.name}.\n" + exception,
                this
            );

            return false;
        }

        if (instance == null)
        {
            totalFailures++;

            Debug.LogError(
                $"[EnemySpawner] Instantiation returned null: {prefabPath}",
                this
            );

            return false;
        }

        EnemyBase enemyBase = instance.GetComponent<EnemyBase>();

        if (enemyBase == null)
        {
            totalFailures++;

            Debug.LogError(
                $"[EnemySpawner] {enemy.name} has no EnemyBase!",
                instance
            );

            if (PhotonNetwork.InRoom)
                PhotonNetwork.Destroy(instance);
            else
                Destroy(instance);

            return false;
        }

        enemyBase.Init(enemy, orderEvaluation);
        roomUsage[chosenRoom]++;

        Debug.Log($"[EnemySpawner] Spawned {enemy.name} at {position}");

        return true;
    }

    // ---------------- Room Selection ----------------

    /// <summary>
    /// Returns room indices in the order they should be tried:
    /// rooms far enough from the start first, least-used rooms first,
    /// random among equals. Falls back to all rooms if none are far enough.
    /// </summary>
    private static List<int> BuildRoomOrder(
        List<ModularProceduralMapGenerator.RoomArea> rooms,
        int[] roomUsage,
        Vector3 startCenter,
        float minDistance,
        System.Random random)
    {
        List<int> far = new();
        List<int> near = new();

        for (int i = 0; i < rooms.Count; i++)
        {
            Vector3 flat = rooms[i].bounds.center - startCenter;
            flat.y = 0f;

            if (flat.magnitude >= minDistance)
                far.Add(i);
            else
                near.Add(i);
        }

        Shuffle(far, random);
        Shuffle(near, random);

        // OrderBy is stable, so the shuffle keeps ties random.
        List<int> result = far.OrderBy(i => roomUsage[i]).ToList();
        result.AddRange(near.OrderBy(i => roomUsage[i]));

        return result;
    }

    // ---------------- NavMesh Position ----------------

    private bool TryRandomPoint(
        Bounds bounds,
        System.Random random,
        out Vector3 result)
    {
        float margin = Mathf.Max(
            0f,
            Mathf.Min(
                edgeMargin,
                Mathf.Min(bounds.extents.x, bounds.extents.z) - 0.01f
            )
        );

        for (int attempt = 0; attempt < pointAttemptsPerRoom; attempt++)
        {
            Vector3 point = new Vector3(
                Mathf.Lerp(
                    bounds.min.x + margin,
                    bounds.max.x - margin,
                    (float)random.NextDouble()
                ),
                bounds.center.y,
                Mathf.Lerp(
                    bounds.min.z + margin,
                    bounds.max.z - margin,
                    (float)random.NextDouble()
                )
            );

            if (NavMesh.SamplePosition(
                point,
                out NavMeshHit hit,
                5f,
                NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }
        }

        result = Vector3.zero;
        return false;
    }

    // ---------------- Shuffle ----------------

    private static void Shuffle<T>(List<T> list, System.Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);

            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}