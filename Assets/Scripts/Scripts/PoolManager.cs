//using System.Collections.Generic;
//using Photon.Pun;
//using UnityEngine;

///// <summary>
///// Optional: implement on any component of a pooled object to reset its own state.
///// Both methods are called for every component of the object (and its children).
///// </summary>
//public interface IPoolable
//{
//    /// <summary>The object was taken out of the pool and is about to be used again.</summary>
//    void OnSpawnedFromPool();

//    /// <summary>The object is going back into the pool. Clear everything from its last life.</summary>
//    void OnReturnedToPool();
//}

///// <summary>
///// Object pooling for the two kinds of objects this game spawns over and over:
/////
/////  1) MAP OBJECTS (MapObjectSpawner) and offline enemies: a plain local pool.
/////       PoolManager.Spawn(prefab, position, rotation, parent)  /  PoolManager.Despawn(instance)
/////
/////  2) ENEMIES in a Photon room: installed as PhotonNetwork.PrefabPool, so PhotonNetwork.InstantiateRoomObject
/////     and PhotonNetwork.Destroy reuse enemy instances instead of creating and destroying them.
/////     Nothing in the spawner changes: it keeps calling the same Photon methods.
/////
///// Put ONE of these on a scene object in the Gameplay scene (on every client, so every client pools the same way).
///// If there is none, Spawn / Despawn fall back to Instantiate / Destroy, so nothing breaks.
///// </summary>
//public class PoolManager : MonoBehaviour
//{
//    public static PoolManager Instance { get; private set; }

//    [Header("Local pool (map objects, offline enemies)")]
//    [Tooltip("How many unused objects of one prefab are kept. Extra ones are destroyed.")]
//    [SerializeField, Min(0)] private int maxPooledPerPrefab = 64;

//    [Header("Photon enemy pool (online)")]
//    [SerializeField] private bool poolPhotonEnemies = true;

//    [Tooltip("The same enemy assets as in EnemySpawner. Their Resources path (or prefab name) is what gets pooled.")]
//    [SerializeField] private List<EnemyDataSO> enemies = new List<EnemyDataSO>();

//    [Tooltip("How many unused enemies of one type are kept.")]
//    [SerializeField, Min(0)] private int maxPooledEnemiesPerPrefab = 16;

//    [Header("Debug")]
//    [SerializeField] private bool verbose = false;

//    // prefab -> unused instances
//    private readonly Dictionary<GameObject, Stack<GameObject>> available =
//        new Dictionary<GameObject, Stack<GameObject>>();

//    // instance -> the prefab it came from (only objects made by this pool)
//    private readonly Dictionary<GameObject, GameObject> prefabOf =
//        new Dictionary<GameObject, GameObject>();

//    // instances that are currently sitting in the pool (guards against releasing twice)
//    private readonly HashSet<GameObject> inPool = new HashSet<GameObject>();

//    private Transform poolRoot;
//    private IPunPrefabPool previousPrefabPool;
//    private PhotonEnemyPool photonPool;

//    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
//    private static void ResetStatics() => Instance = null;

//    // ---------------- Lifecycle ----------------

//    private void Awake()
//    {
//        if (Instance != null && Instance != this)
//        {
//            Debug.LogWarning("[PoolManager] There is more than one PoolManager. Extra one removed.", this);
//            Destroy(this);
//            return;
//        }

//        Instance = this;

//        poolRoot = new GameObject("PoolRoot").transform;
//        poolRoot.SetParent(transform, false);

//        InstallPhotonPool();
//    }

//    private void OnDestroy()
//    {
//        if (Instance != this)
//            return;

//        // Hand the Photon pool back, so other scenes are not left with a pool of destroyed objects.
//        if (photonPool != null && ReferenceEquals(PhotonNetwork.PrefabPool, photonPool))
//            PhotonNetwork.PrefabPool = previousPrefabPool ?? new DefaultPool();

//        Instance = null;
//    }

//    private void InstallPhotonPool()
//    {
//        if (!poolPhotonEnemies)
//            return;

//        HashSet<string> ids = new HashSet<string>();

//        foreach (EnemyDataSO enemy in enemies)
//        {
//            if (enemy == null || enemy.prefab == null)
//                continue;

//            // The same id EnemySpawner passes to PhotonNetwork.InstantiateRoomObject.
//            ids.Add(string.IsNullOrEmpty(enemy.resourcePath) ? enemy.prefab.name : enemy.resourcePath);
//        }

//        if (ids.Count == 0)
//        {
//            Debug.LogWarning("[PoolManager] Photon enemy pooling is ON but the Enemies list is empty.", this);
//            return;
//        }

//        previousPrefabPool = PhotonNetwork.PrefabPool;

//        photonPool = new PhotonEnemyPool(
//            previousPrefabPool ?? new DefaultPool(),
//            ids,
//            poolRoot,
//            maxPooledEnemiesPerPrefab,
//            verbose);

//        PhotonNetwork.PrefabPool = photonPool;

//        Log($"Photon enemy pool installed for {ids.Count} enemy type(s).");
//    }

//    // ---------------- Local pool: public API ----------------

//    /// <summary>Takes an object from the pool (or creates one). Use instead of Instantiate.</summary>
//    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
//    {
//        if (prefab == null)
//            return null;

//        if (Instance == null)
//            return Instantiate(prefab, position, rotation, parent);

//        return Instance.SpawnInternal(prefab, position, rotation, parent);
//    }

//    /// <summary>Puts an object back into the pool. Use instead of Destroy. Objects that did not come from the pool are destroyed.</summary>
//    public static void Despawn(GameObject instance)
//    {
//        if (instance == null)
//            return;

//        if (Instance == null || !Instance.prefabOf.ContainsKey(instance))
//        {
//            Destroy(instance);
//            return;
//        }

//        Instance.DespawnInternal(instance);
//    }

//    /// <summary>Creates unused objects ahead of time, so the first spawns do not cost a frame spike.</summary>
//    public static void Prewarm(GameObject prefab, int count)
//    {
//        if (Instance == null || prefab == null)
//            return;

//        for (int i = 0; i < count; i++)
//        {
//            GameObject instance = Instantiate(prefab, Instance.poolRoot);
//            Instance.prefabOf[instance] = prefab;
//            Instance.DespawnInternal(instance);
//        }
//    }

//    // ---------------- Local pool: internals ----------------

//    private GameObject SpawnInternal(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
//    {
//        GameObject instance = null;

//        if (available.TryGetValue(prefab, out Stack<GameObject> stack))
//        {
//            while (stack.Count > 0)
//            {
//                GameObject candidate = stack.Pop();

//                // Skip objects that were destroyed behind our back (scene change, picked up with Destroy...).
//                if (candidate != null)
//                {
//                    instance = candidate;
//                    break;
//                }
//            }
//        }

//        if (instance != null)
//        {
//            inPool.Remove(instance);

//            Transform t = instance.transform;
//            t.SetParent(parent, false);
//            t.localScale = prefab.transform.localScale;
//            t.SetPositionAndRotation(position, rotation);

//            instance.SetActive(true);
//            Notify(instance, true);

//            return instance;
//        }

//        instance = Instantiate(prefab, position, rotation, parent);
//        prefabOf[instance] = prefab;

//        return instance;
//    }

//    private void DespawnInternal(GameObject instance)
//    {
//        if (!prefabOf.TryGetValue(instance, out GameObject prefab))
//        {
//            Destroy(instance);
//            return;
//        }

//        if (inPool.Contains(instance))
//            return; // already in the pool

//        if (!available.TryGetValue(prefab, out Stack<GameObject> stack))
//        {
//            stack = new Stack<GameObject>();
//            available[prefab] = stack;
//        }

//        if (stack.Count >= maxPooledPerPrefab)
//        {
//            prefabOf.Remove(instance);
//            Destroy(instance);
//            return;
//        }

//        Notify(instance, false);
//        ResetPhysics(instance);

//        instance.SetActive(false);
//        instance.transform.SetParent(poolRoot, false);

//        inPool.Add(instance);
//        stack.Push(instance);
//    }

//    // ---------------- Shared helpers ----------------

//    private static void Notify(GameObject go, bool spawned)
//    {
//        foreach (IPoolable poolable in go.GetComponentsInChildren<IPoolable>(true))
//        {
//            try
//            {
//                if (spawned) poolable.OnSpawnedFromPool();
//                else poolable.OnReturnedToPool();
//            }
//            catch (System.Exception exception)
//            {
//                Debug.LogException(exception);
//            }
//        }
//    }

//    private static void ResetPhysics(GameObject go)
//    {
//        foreach (Rigidbody body in go.GetComponentsInChildren<Rigidbody>(true))
//        {
//            if (body.isKinematic)
//                continue;

//            body.linearVelocity = Vector3.zero;
//            body.angularVelocity = Vector3.zero;
//        }
//    }

//    private void Log(string message)
//    {
//        if (verbose)
//            Debug.Log("[PoolManager] " + message, this);
//    }

//    [ContextMenu("Log pool contents")]
//    private void LogContents()
//    {
//        foreach (var pair in available)
//            Debug.Log($"[PoolManager] {pair.Key.name}: {pair.Value.Count} unused.", this);
//    }

//    // ---------------- Photon prefab pool (enemies) ----------------

//    /// <summary>
//    /// PhotonNetwork.PrefabPool that reuses enemy instances. Every prefab that is not an enemy
//    /// goes to the pool that was installed before (the normal DefaultPool).
//    /// Photon expects the returned object to be INACTIVE: it activates it after setting up the PhotonView.
//    /// </summary>
//    private sealed class PhotonEnemyPool : IPunPrefabPool
//    {
//        private readonly IPunPrefabPool fallback;
//        private readonly HashSet<string> pooledIds;
//        private readonly Transform root;
//        private readonly int maxPerPrefab;
//        private readonly bool verbose;

//        private readonly Dictionary<string, Stack<GameObject>> unused =
//            new Dictionary<string, Stack<GameObject>>();

//        private readonly Dictionary<GameObject, string> idOf =
//            new Dictionary<GameObject, string>();

//        public PhotonEnemyPool(
//            IPunPrefabPool fallback,
//            HashSet<string> pooledIds,
//            Transform root,
//            int maxPerPrefab,
//            bool verbose)
//        {
//            this.fallback = fallback;
//            this.pooledIds = pooledIds;
//            this.root = root;
//            this.maxPerPrefab = maxPerPrefab;
//            this.verbose = verbose;
//        }

//        public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation)
//        {
//            if (!pooledIds.Contains(prefabId))
//                return fallback.Instantiate(prefabId, position, rotation);

//            GameObject instance = null;

//            if (unused.TryGetValue(prefabId, out Stack<GameObject> stack))
//            {
//                while (stack.Count > 0)
//                {
//                    GameObject candidate = stack.Pop();

//                    if (candidate != null)
//                    {
//                        instance = candidate;
//                        break;
//                    }
//                }
//            }

//            if (instance != null)
//            {
//                instance.transform.SetParent(null, false);
//                instance.transform.SetPositionAndRotation(position, rotation);

//                // Still inactive: Photon activates it. Clear the previous life first.
//                Notify(instance, true);

//                if (verbose)
//                    Debug.Log($"[PoolManager] Reused enemy '{prefabId}'.");

//                return instance;
//            }

//            // Nothing to reuse: create a new (inactive) one the normal way, and remember what it is.
//            instance = fallback.Instantiate(prefabId, position, rotation);

//            if (instance != null)
//                idOf[instance] = prefabId;

//            return instance;
//        }

//        public void Destroy(GameObject gameObject)
//        {
//            if (gameObject == null)
//                return;

//            if (!idOf.TryGetValue(gameObject, out string prefabId))
//            {
//                fallback.Destroy(gameObject);
//                return;
//            }

//            if (!unused.TryGetValue(prefabId, out Stack<GameObject> stack))
//            {
//                stack = new Stack<GameObject>();
//                unused[prefabId] = stack;
//            }

//            if (stack.Count >= maxPerPrefab)
//            {
//                idOf.Remove(gameObject);
//                fallback.Destroy(gameObject);
//                return;
//            }

//            Notify(gameObject, false);
//            ResetPhysics(gameObject);

//            gameObject.SetActive(false);
//            gameObject.transform.SetParent(root, false);

//            stack.Push(gameObject);

//            if (verbose)
//                Debug.Log($"[PoolManager] Enemy '{prefabId}' returned to the pool.");
//        }
//    }
//}