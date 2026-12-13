using System;
using System.Collections.Generic;
using UnityEngine;

public class ModularProceduralMapGenerator : MonoBehaviour
{
    [Serializable]
    public class RoomModule
    {
        public string roomName;
        public GameObject prefab;

        [Min(1)] public int width = 1;
        [Min(1)] public int depth = 1;

        [Min(0)] public int weight = 1;
    }

    private class PlacedRoom
    {
        public GameObject instance;
        public RoomModule module;
        public int x;
        public int z;
    }

    private struct Connection
    {
        public int a;
        public int b;
        public RoomDoors.Direction dirAToB;
    }

    public class RoomArea
    {
        public GameObject instance;
        public Bounds bounds;
        public bool isStart;

        public int gridX;
        public int gridZ;

        public int gridWidth;
        public int gridDepth;
    }

    public event Action<IReadOnlyList<RoomArea>> MapGenerated;
    private readonly List<RoomArea> generatedRoomAreas =
    new List<RoomArea>();

    public IReadOnlyList<RoomArea> GeneratedRoomAreas =>
        generatedRoomAreas;

    [Header("Start Room")]
    [Tooltip("Dedicated prefab for the first room. Leave the prefab empty to use a random module instead. Weight is ignored.")]
    [SerializeField]
    private RoomModule startRoomModule = new RoomModule
    {
        roomName = "StartRoom"
    };

    [Tooltip("ON: the start room has exactly one exit. OFF: every side that has a neighbouring room gets a door.")]
    [SerializeField]
    private bool startRoomSingleExit = true;

    [Tooltip("Single player only. In Photon games leave this OFF: MultiPlayerSpawner places the players.")]
    [SerializeField]
    private bool spawnPlayerInStartRoom = false;

    [SerializeField]
    private Transform player;

    [Tooltip("Layers used to find the floor of the start room.")]
    [SerializeField]
    private LayerMask startRoomGroundMask = ~0;

    [SerializeField]
    private float spawnHeightOffset = 1f;

    [Header("Room Prefabs")]
    [SerializeField]
    private List<RoomModule> roomModules =
        new List<RoomModule>();

    [Header("Grid Settings")]
    [SerializeField, Min(1)]
    private int gridWidth = 20;

    [SerializeField, Min(1)]
    private int gridDepth = 20;

    [SerializeField]
    private Vector2 cellSize = new Vector2(10f, 10f);

    [SerializeField]
    private Transform mapOrigin;

    [Header("Generation Settings")]
    [SerializeField, Min(1)]
    private int targetRoomCount = 30;

    [SerializeField, Min(1)]
    private int attemptsPerRoom = 200;

    [Tooltip("In multiplayer NetworkedMapStarter overrides this with the room's shared seed.")]
    [SerializeField]
    private int randomSeed = 12345;

    [Tooltip("Turn OFF in multiplayer: NetworkedMapStarter starts the generation.")]
    [SerializeField]
    private bool generateOnStart = true;

    [Header("Connection Settings")]
    [SerializeField, Range(0f, 1f)]
    private float extraConnectionChance = 0.15f;

    [Tooltip("ON: the door objects in every room are blockers that plug the openings (see RoomDoors).")]
    [SerializeField]
    private bool doorsBlockOpenings = false;

    [Header("Generated Objects")]
    [SerializeField]
    private Transform generatedRoomsParent;

    private bool[,] occupied;

    private readonly List<GameObject> generatedRooms =
        new List<GameObject>();

    private readonly List<PlacedRoom> placedRooms =
        new List<PlacedRoom>();

    private readonly List<Vector2Int> frontier =
        new List<Vector2Int>();

    private readonly List<Connection> connections =
        new List<Connection>();

    private System.Random random;
    private bool isGenerating;

    private void Start()
    {
        if (generateOnStart)
            GenerateMap();
    }

    /// <summary>Sets the seed and generates. Used by NetworkedMapStarter.</summary>
    public void GenerateWithSeed(int seed)
    {
        randomSeed = seed;
        GenerateMap();
    }

    [ContextMenu("Generate Map")]
    public void GenerateMap()
    {
        if (isGenerating)
            return;

        isGenerating = true;

        try
        {
            GenerateMapInternal();
        }
        finally
        {
            isGenerating = false;
        }
    }

    private void GenerateMapInternal()
    {
        ClearGeneratedRooms();

        if (gridWidth < 1 || gridDepth < 1)
        {
            Debug.LogError(
                "Map generator: Grid dimensions must be positive.",
                this
            );
            return;
        }

        if (cellSize.x <= 0f || cellSize.y <= 0f)
        {
            Debug.LogError(
                "Map generator: Cell size must be positive.",
                this
            );
            return;
        }

        if (!HasValidModule())
        {
            Debug.LogError(
                "Map generator: Assign at least one valid room prefab " +
                "(a Start Room prefab or a room in the Room Prefabs list).",
                this
            );
            return;
        }

        if (mapOrigin == null)
            mapOrigin = transform;

        if (generatedRoomsParent == null)
        {
            GameObject parentObject =
                new GameObject("GeneratedRooms");

            generatedRoomsParent = parentObject.transform;
            generatedRoomsParent.SetParent(transform, false);
        }

        occupied = new bool[gridWidth, gridDepth];
        frontier.Clear();

        random = randomSeed == 0
            ? new System.Random()
            : new System.Random(randomSeed);

        if (!PlaceStartingRoom())
        {
            Debug.LogError(
                "Map generator: Could not place the starting room. " +
                "Check its prefab, size and the grid dimensions.",
                this
            );
            return;
        }

        int placedCount = generatedRooms.Count;

        while (placedCount < targetRoomCount)
        {
            bool placed = false;

            for (int attempt = 0;
                 attempt < attemptsPerRoom;
                 attempt++)
            {
                RefreshFrontier();

                if (frontier.Count == 0)
                    break;

                Vector2Int cell =
                    frontier[random.Next(frontier.Count)];

                RoomModule module = GetRandomModule();

                if (module == null)
                    break;

                if (!CanPlace(module, cell.x, cell.y))
                    continue;

                // Never spawn rooms directly North of the Start Room.
                if (IsNorthOfStartRoom(module, cell.x, cell.y))
                    continue;

                // Only place a room if its doorway can align with
                // an existing room's doorway.
                if (!HasAlignedNeighbour(module, cell.x, cell.y))
                    continue;

                PlaceRoom(module, cell.x, cell.y);

                placedCount++;
                placed = true;
                break;
            }

            if (!placed)
            {
                Debug.LogWarning(
                    $"Map generator placed {placedCount}/" +
                    $"{targetRoomCount} rooms. No valid adjacent " +
                    "placement was found. Check room dimensions, " +
                    "doorway alignment, grid size, and room modules.",
                    this
                );
                break;
            }
        }

        ConfigureRoomDoors();
        NotifyMapGenerated();

        if (spawnPlayerInStartRoom)
            PlacePlayerInStartRoom();

        Debug.Log(
            $"Map generation finished: {placedCount} rooms placed.",
            this
        );
    }

    // ---------------------------------------------------------------
    // Module validation
    // ---------------------------------------------------------------

    private bool HasValidModule()
    {
        if (IsValidStartModule(startRoomModule))
            return true;

        if (roomModules == null)
            return false;

        foreach (RoomModule module in roomModules)
        {
            if (IsValidModule(module))
                return true;
        }

        return false;
    }

    private bool IsValidModule(RoomModule module)
    {
        return module != null &&
               module.prefab != null &&
               module.width >= 1 &&
               module.depth >= 1 &&
               module.width <= gridWidth &&
               module.depth <= gridDepth &&
               module.weight > 0;
    }

    // The start room ignores weight: it is always placed once.
    private bool IsValidStartModule(RoomModule module)
    {
        return module != null &&
               module.prefab != null &&
               module.width >= 1 &&
               module.depth >= 1 &&
               module.width <= gridWidth &&
               module.depth <= gridDepth;
    }

    // ---------------------------------------------------------------
    // Placement
    // ---------------------------------------------------------------

    private bool PlaceStartingRoom()
    {
        // Use the dedicated start room prefab if assigned,
        // otherwise fall back to a random module.
        RoomModule module = IsValidStartModule(startRoomModule)
            ? startRoomModule
            : GetRandomModule();

        if (module == null)
            return false;

        int startX = (gridWidth - module.width) / 2;
        int startZ = (gridDepth - module.depth) / 2;

        if (!CanPlace(module, startX, startZ))
            return false;

        PlaceRoom(module, startX, startZ);
        return true;
    }

    private RoomModule GetRandomModule()
    {
        int totalWeight = 0;

        foreach (RoomModule module in roomModules)
        {
            if (!IsValidModule(module))
                continue;

            totalWeight += module.weight;
        }

        if (totalWeight <= 0)
            return null;

        int choice = random.Next(0, totalWeight);

        foreach (RoomModule module in roomModules)
        {
            if (!IsValidModule(module))
                continue;

            choice -= module.weight;

            if (choice < 0)
                return module;
        }

        return null;
    }

    private void RefreshFrontier()
    {
        frontier.Clear();

        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                if (occupied[x, z])
                    continue;

                bool touchesRoom =
                    (x > 0 && occupied[x - 1, z]) ||
                    (x < gridWidth - 1 && occupied[x + 1, z]) ||
                    (z > 0 && occupied[x, z - 1]) ||
                    (z < gridDepth - 1 && occupied[x, z + 1]);

                if (touchesRoom)
                    frontier.Add(new Vector2Int(x, z));
            }
        }
    }

    private bool CanPlace(
        RoomModule module,
        int startX,
        int startZ)
    {
        if (module == null)
            return false;

        if (startX < 0 || startZ < 0)
            return false;

        if (startX + module.width > gridWidth ||
            startZ + module.depth > gridDepth)
            return false;

        for (int x = startX;
             x < startX + module.width;
             x++)
        {
            for (int z = startZ;
                 z < startZ + module.depth;
                 z++)
            {
                if (occupied[x, z])
                    return false;
            }
        }

        return true;
    }

    private bool IsNorthOfStartRoom(
    RoomModule candidate,
    int startX,
    int startZ)
    {
        if (placedRooms.Count == 0)
            return false;

        PlacedRoom start = placedRooms[0];

        int startRight = start.x + start.module.width;
        int startTop = start.z + start.module.depth;

        int candidateRight = startX + candidate.width;

        // Candidate must be directly North of the start room,
        // with matching horizontal centre.
        bool north =
            startZ == startTop &&
            Mathf.Approximately(
                startX + candidate.width / 2f,
                start.x + start.module.width / 2f
            );

        return north;
    }

    private void PlaceRoom(
        RoomModule module,
        int startX,
        int startZ)
    {
        Vector3 position =
            mapOrigin.position +
            new Vector3(
                startX * cellSize.x,
                0f,
                startZ * cellSize.y
            );

        GameObject room = Instantiate(
            module.prefab,
            position,
            Quaternion.identity,
            generatedRoomsParent
        );

        room.name = $"{module.roomName}_{startX}_{startZ}";

        generatedRooms.Add(room);

        placedRooms.Add(new PlacedRoom
        {
            instance = room,
            module = module,
            x = startX,
            z = startZ
        });

        for (int x = startX;
             x < startX + module.width;
             x++)
        {
            for (int z = startZ;
                 z < startZ + module.depth;
                 z++)
            {
                occupied[x, z] = true;
            }
        }
    }

    private bool HasAlignedNeighbour(
        RoomModule candidate,
        int x,
        int z)
    {
        float candidateCenterX = x + candidate.width / 2f;
        float candidateCenterZ = z + candidate.depth / 2f;

        foreach (PlacedRoom other in placedRooms)
        {
            RoomModule existing = other.module;

            float otherCenterX = other.x + existing.width / 2f;
            float otherCenterZ = other.z + existing.depth / 2f;

            bool north =
                z + candidate.depth == other.z &&
                Mathf.Approximately(candidateCenterX, otherCenterX);

            bool south =
                z == other.z + existing.depth &&
                Mathf.Approximately(candidateCenterX, otherCenterX);

            bool east =
                x + candidate.width == other.x &&
                Mathf.Approximately(candidateCenterZ, otherCenterZ);

            bool west =
                x == other.x + existing.width &&
                Mathf.Approximately(candidateCenterZ, otherCenterZ);

            if (north || south || east || west)
                return true;
        }

        return false;
    }

    // ---------------------------------------------------------------
    // Doors / connections
    // ---------------------------------------------------------------

    private void ConfigureRoomDoors()
    {
        BuildConnections();

        // Close all doors first. Skip rooms that are null / have no RoomDoors.
        foreach (PlacedRoom room in placedRooms)
        {
            if (room.instance == null)
                continue;

            RoomDoors doors = room.instance.GetComponent<RoomDoors>();

            if (doors == null)
            {
                Debug.LogWarning(
                    $"Room '{room.instance.name}' has no RoomDoors component.",
                    room.instance
                );
                continue;
            }

            if (doorsBlockOpenings)
                doors.SetBlockerMode(true);

            doors.CloseAllDoors();
        }

        // Re-enable only the connected exits, and only if BOTH rooms exist.
        foreach (Connection c in connections)
        {
            PlacedRoom roomA = placedRooms[c.a];
            PlacedRoom roomB = placedRooms[c.b];

            if (roomA.instance == null || roomB.instance == null)
                continue;

            OpenDoor(roomA, c.dirAToB);
            OpenDoor(roomB, Opposite(c.dirAToB));
        }
    }

    private void OpenDoor(PlacedRoom room, RoomDoors.Direction dir)
    {
        if (room.instance == null) return;

        RoomDoors doors = room.instance.GetComponent<RoomDoors>();
        if (doors != null)
            doors.SetDoor(dir, true);
    }

    private static RoomDoors.Direction Opposite(RoomDoors.Direction d)
    {
        switch (d)
        {
            case RoomDoors.Direction.North: return RoomDoors.Direction.South;
            case RoomDoors.Direction.South: return RoomDoors.Direction.North;
            case RoomDoors.Direction.East: return RoomDoors.Direction.West;
            default: return RoomDoors.Direction.East;
        }
    }

    // Is room b an aligned neighbour of room a? If so, which side of a?
    private bool TryGetAlignedDirection(
        PlacedRoom a,
        PlacedRoom b,
        out RoomDoors.Direction dir)
    {
        float aCenterX = a.x + a.module.width / 2f;
        float aCenterZ = a.z + a.module.depth / 2f;
        float bCenterX = b.x + b.module.width / 2f;
        float bCenterZ = b.z + b.module.depth / 2f;

        bool sameCenterX = Mathf.Approximately(aCenterX, bCenterX);
        bool sameCenterZ = Mathf.Approximately(aCenterZ, bCenterZ);

        if (a.z + a.module.depth == b.z && sameCenterX)
        { dir = RoomDoors.Direction.North; return true; }

        if (a.z == b.z + b.module.depth && sameCenterX)
        { dir = RoomDoors.Direction.South; return true; }

        if (a.x + a.module.width == b.x && sameCenterZ)
        { dir = RoomDoors.Direction.East; return true; }

        if (a.x == b.x + b.module.width && sameCenterZ)
        { dir = RoomDoors.Direction.West; return true; }

        dir = default;
        return false;
    }


    private void BuildConnections()
    {
        connections.Clear();

        if (placedRooms.Count == 0)
            return;

        const int startIndex = 0;

        List<Connection> normal = new List<Connection>();
        List<Connection> startEdges = new List<Connection>();

        for (int i = 0; i < placedRooms.Count; i++)
        {
            for (int j = i + 1; j < placedRooms.Count; j++)
            {
                if (!TryGetAlignedDirection(
                        placedRooms[i], placedRooms[j], out var dir))
                    continue;

                Connection c = new Connection
                {
                    a = i,
                    b = j,
                    dirAToB = dir
                };

                if (i == startIndex || j == startIndex)
                    startEdges.Add(c);
                else
                    normal.Add(c);
            }
        }

        Shuffle(normal);

        int[] parent = new int[placedRooms.Count];

        for (int i = 0; i < parent.Length; i++)
            parent[i] = i;

        int Find(int n)
        {
            while (parent[n] != n)
            {
                parent[n] = parent[parent[n]];
                n = parent[n];
            }

            return n;
        }

        // Connect all non-start rooms.
        foreach (Connection c in normal)
        {
            int rootA = Find(c.a);
            int rootB = Find(c.b);

            if (rootA != rootB)
            {
                parent[rootA] = rootB;
                connections.Add(c);
            }
            else if (random.NextDouble() < extraConnectionChance)
            {
                connections.Add(c);
            }
        }

        // Configure start room connections.
        if (startRoomSingleExit)
        {
            // Only allow the SOUTH door of the start room.
            foreach (Connection c in startEdges)
            {
                bool isSouthDoor =
                    (c.a == startIndex &&
                     c.dirAToB == RoomDoors.Direction.South) ||
                    (c.b == startIndex &&
                     Opposite(c.dirAToB) == RoomDoors.Direction.South);

                if (!isSouthDoor)
                    continue;

                connections.Add(c);
                break;
            }
        }
        else
        {
            // Allow all valid neighbouring doors.
            foreach (Connection c in startEdges)
            {
                connections.Add(c);
            }
        }
    }


    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ---------------------------------------------------------------
    // Player spawn (single player only)
    // ---------------------------------------------------------------

    private void PlacePlayerInStartRoom()
    {
        if (player == null)
        {
            Debug.LogWarning(
                "Map generator: Assign the Player to spawn in the start room.",
                this
            );
            return;
        }

        if (placedRooms.Count == 0 || placedRooms[0].instance == null)
            return;

        PlacedRoom start = placedRooms[0];
        Bounds b = GetRoomBounds(start);

        // Fallback if no floor is found.
        Vector3 position = new Vector3(
            b.center.x,
            b.min.y + spawnHeightOffset,
            b.center.z
        );

        // Make sure the new room colliders are visible to raycasts.
        Physics.SyncTransforms();

        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(b.center.x, b.max.y + 5f, b.center.z),
            Vector3.down,
            b.size.y + 10f,
            startRoomGroundMask,
            QueryTriggerInteraction.Ignore
        );

        float lowestY = float.PositiveInfinity;

        foreach (RaycastHit hit in hits)
        {
            if (!hit.collider.transform.IsChildOf(start.instance.transform))
                continue;

            if (hit.point.y < lowestY)
                lowestY = hit.point.y;
        }

        if (!float.IsInfinity(lowestY))
            position.y = lowestY + spawnHeightOffset;

        // A CharacterController overrides direct transform changes,
        // so it has to be switched off while teleporting.
        CharacterController cc = player.GetComponent<CharacterController>();

        if (cc != null)
            cc.enabled = false;

        player.position = position;

        if (cc != null)
            cc.enabled = true;

        Physics.SyncTransforms();
    }

    // ---------------------------------------------------------------
    // Clear
    // ---------------------------------------------------------------

    [ContextMenu("Clear Generated Map")]
    public void ClearGeneratedRooms()
    {
        for (int i = generatedRooms.Count - 1; i >= 0; i--)
        {
            GameObject room = generatedRooms[i];

            if (room == null)
                continue;

            if (Application.isPlaying)
                Destroy(room);
            else
                DestroyImmediate(room);
        }

        generatedRooms.Clear();
        generatedRoomAreas.Clear();
        placedRooms.Clear();
        connections.Clear();

        if (occupied != null)
            Array.Clear(occupied, 0, occupied.Length);

        frontier.Clear();

        if (generatedRoomsParent != null)
        {
            for (int i = generatedRoomsParent.childCount - 1;
                 i >= 0;
                 i--)
            {
                Transform child = generatedRoomsParent.GetChild(i);

                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }
    }

    // ---------------------------------------------------------------
    // Notify listeners (object spawner, enemy spawner, player spawner)
    // ---------------------------------------------------------------


    private void NotifyMapGenerated()
    {
        generatedRoomAreas.Clear();

        for (int i = 0; i < placedRooms.Count; i++)
        {
            PlacedRoom room = placedRooms[i];

            if (room.instance == null)
                continue;

            Bounds bounds = GetRoomBounds(room);

            generatedRoomAreas.Add(new RoomArea
            {
                instance = room.instance,
                bounds = bounds,
                isStart = i == 0,

                gridX = room.x,
                gridZ = room.z,

                gridWidth = room.module.width,
                gridDepth = room.module.depth
            });
        }

        Debug.Log(
            $"[MapGenerator] Sending {generatedRoomAreas.Count} rooms."
        );

        MapGenerated?.Invoke(generatedRoomAreas);
    }

    private Bounds GetRoomBounds(PlacedRoom room)
    {
        // Measure the actual room so it works with any pivot.
        Renderer[] renderers =
            room.instance.GetComponentsInChildren<Renderer>();

        if (renderers.Length > 0)
        {
            Bounds b = renderers[0].bounds;

            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            return b;
        }

        // Fallback if the prefab has no renderers (assumes corner pivot).
        Vector3 size = new Vector3(
            room.module.width * cellSize.x,
            0.1f,
            room.module.depth * cellSize.y
        );

        return new Bounds(
            room.instance.transform.position + size / 2f,
            size
        );
    }
}
