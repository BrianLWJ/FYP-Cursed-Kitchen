
using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

public class ProceduralMinimap : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ModularProceduralMapGenerator mapGenerator;
    [SerializeField] private Transform player;

    [Header("UI")]
    [SerializeField] private RectTransform minimapPanel;
    [SerializeField] private Image roomPrefab;
    [SerializeField] private Image connectionPrefab;
    [SerializeField] private Image playerIcon;

    [Header("Appearance")]
    [SerializeField] private Color startRoomColor = Color.green;
    [SerializeField] private Color normalRoomColor = Color.gray;
    [SerializeField] private Color connectionColor = Color.white;
    [SerializeField] private Color playerColor = Color.cyan;

    [Header("Room Borders")]
    [SerializeField] private Color roomBorderColor = Color.white;
    [SerializeField] private Color startRoomBorderColor = Color.yellow;
    [SerializeField] private float borderThickness = 2f;

    [Header("Minimap Settings")]
    [SerializeField] private float minimapPadding = 15f;
    [SerializeField] private float mapScaleMultiplier = 1.3f;
    [SerializeField] private bool rotateWithPlayer = false;

    [Header("Photon Settings")]
    [SerializeField] private bool automaticallyFindLocalPlayer = true;
    [SerializeField] private float searchInterval = 0.5f;

    [Header("Debug")]
    [SerializeField] private bool verbose = true;

    private readonly List<GameObject> generatedUI =
        new List<GameObject>();

    private Bounds mapBounds;
    private float pixelsPerWorldUnit;

    private bool hasMap;
    private bool subscribed;

    private Coroutine initializationRoutine;

    private PhotonView ownerPhotonView;

    public GameObject MinimapUI =>
        minimapPanel != null
            ? minimapPanel.gameObject
            : gameObject;

    // --------------------------------------------------
    // INITIALIZATION
    // --------------------------------------------------

    private void Awake()
    {
        // If this script is inside a Photon player prefab,
        // identify which player owns this minimap.

        ownerPhotonView = GetComponentInParent<PhotonView>();

        if (ownerPhotonView != null && !ownerPhotonView.IsMine)
        {
            if (verbose)
                Debug.Log("[Minimap] Remote player's minimap disabled.");

            enabled = false;
            return;
        }

        FindMapGenerator();
    }

    private void OnEnable()
    {
        if (ownerPhotonView != null && !ownerPhotonView.IsMine)
            return;

        initializationRoutine = StartCoroutine(
            InitializationRoutine());
    }

    private void Start()
    {
        if (playerIcon != null)
            playerIcon.color = playerColor;
    }

    private void OnDisable()
    {
        UnsubscribeFromGenerator();

        if (initializationRoutine != null)
        {
            StopCoroutine(initializationRoutine);
            initializationRoutine = null;
        }
    }

    // --------------------------------------------------
    // INITIALIZATION ROUTINE
    // --------------------------------------------------

    private IEnumerator InitializationRoutine()
    {
        while (true)
        {
            // Find the map generator.
            if (mapGenerator == null)
                FindMapGenerator();

            // Subscribe to map generation.
            if (mapGenerator != null && !subscribed)
                SubscribeToGenerator();

            // Find the local Photon player.
            if (player == null && automaticallyFindLocalPlayer)
                FindLocalPlayer();

            // IMPORTANT:
            // Retrieve map data even if generation already finished
            // before this minimap subscribed to the event.

            if (!hasMap && mapGenerator != null)
            {
                IReadOnlyList<ModularProceduralMapGenerator.RoomArea>
                    rooms = mapGenerator.GeneratedRoomAreas;

                if (rooms != null && rooms.Count > 0)
                {
                    if (verbose)
                        Debug.Log("[Minimap] Retrieved existing map data.");

                    OnMapGenerated(rooms);
                }
            }

            // Wait until the next check.
            yield return new WaitForSeconds(
                Mathf.Max(0.1f, searchInterval));
        }
    }

    // --------------------------------------------------
    // FIND MAP GENERATOR
    // --------------------------------------------------

    private void FindMapGenerator()
    {
        if (mapGenerator != null)
            return;

        mapGenerator =
            FindObjectOfType<ModularProceduralMapGenerator>();

        if (verbose)
        {
            Debug.Log(
                mapGenerator != null
                    ? "[Minimap] Map generator found."
                    : "[Minimap] Waiting for map generator.",
                this);
        }
    }

    // --------------------------------------------------
    // SUBSCRIBE
    // --------------------------------------------------

    private void SubscribeToGenerator()
    {
        if (mapGenerator == null || subscribed)
            return;

        mapGenerator.MapGenerated += OnMapGenerated;

        subscribed = true;

        if (verbose)
            Debug.Log("[Minimap] Subscribed to map generator.");
    }

    private void UnsubscribeFromGenerator()
    {
        if (mapGenerator == null || !subscribed)
            return;

        mapGenerator.MapGenerated -= OnMapGenerated;

        subscribed = false;
    }

    // --------------------------------------------------
    // FIND LOCAL PHOTON PLAYER
    // --------------------------------------------------

    private void FindLocalPlayer()
    {
        if (player != null)
            return;

        // If this script belongs to the local player prefab,
        // use that player's transform directly.

        if (ownerPhotonView != null && ownerPhotonView.IsMine)
        {
            player = ownerPhotonView.transform;

            if (verbose)
                Debug.Log("[Minimap] Using owning Photon player.");

            return;
        }

        // Otherwise search for the locally owned Photon player.

        PhotonView[] views = FindObjectsOfType<PhotonView>();

        foreach (PhotonView view in views)
        {
            if (view == null || !view.IsMine)
                continue;

            player = view.transform;

            if (verbose)
            {
                Debug.Log(
                    "[Minimap] Local player found: " + player.name);
            }

            return;
        }
    }

    // --------------------------------------------------
    // UPDATE
    // --------------------------------------------------

    private void Update()
    {
        if (hasMap && player != null)
            UpdatePlayerIcon();
    }

    // --------------------------------------------------
    // MAP GENERATION
    // --------------------------------------------------

    private void OnMapGenerated(
        IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        if (rooms == null || rooms.Count == 0)
        {
            if (verbose)
                Debug.LogWarning("[Minimap] Received empty room list.");

            return;
        }

        if (minimapPanel == null)
        {
            Debug.LogError("[Minimap] Minimap Panel is not assigned.");
            return;
        }

        ClearMinimap();

        // Calculate total map bounds.

        mapBounds = rooms[0].bounds;

        foreach (var room in rooms)
            mapBounds.Encapsulate(room.bounds);

        CalculateMapScale();

        // Draw connections behind rooms.

        DrawConnections(rooms);

        // Draw all rooms.

        foreach (var room in rooms)
            DrawRoom(room);

        hasMap = true;

        if (playerIcon != null)
            playerIcon.transform.SetAsLastSibling();

        UpdatePlayerIcon();

        if (verbose)
        {
            Debug.Log(
                "[Minimap] Successfully created minimap. Rooms: "
                + rooms.Count);
        }
    }

    // --------------------------------------------------
    // MAP SCALING
    // --------------------------------------------------

    private void CalculateMapScale()
    {
        float availableWidth =
            minimapPanel.rect.width - minimapPadding * 2f;

        float availableHeight =
            minimapPanel.rect.height - minimapPadding * 2f;

        availableWidth = Mathf.Max(1f, availableWidth);
        availableHeight = Mathf.Max(1f, availableHeight);

        float mapWidth = Mathf.Max(0.01f, mapBounds.size.x);
        float mapHeight = Mathf.Max(0.01f, mapBounds.size.z);

        float scaleX = availableWidth / mapWidth;
        float scaleY = availableHeight / mapHeight;

        pixelsPerWorldUnit =
            Mathf.Min(scaleX, scaleY) * mapScaleMultiplier;

        if (verbose)
        {
            Debug.Log(
                "[Minimap] Scale: " + pixelsPerWorldUnit);
        }
    }

    // --------------------------------------------------
    // DRAW ROOMS
    // --------------------------------------------------

    private void DrawRoom(
        ModularProceduralMapGenerator.RoomArea room)
    {
        if (roomPrefab == null)
            return;

        Image image = Instantiate(roomPrefab, minimapPanel);

        image.name = room.isStart
            ? "StartRoom_Minimap"
            : "Room_Minimap";

        RectTransform rect = image.rectTransform;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        rect.anchoredPosition =
            WorldToMinimap(room.bounds.center);

        rect.sizeDelta = new Vector2(
            Mathf.Max(0.1f,
                room.bounds.size.x * pixelsPerWorldUnit),

            Mathf.Max(0.1f,
                room.bounds.size.z * pixelsPerWorldUnit));

        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        image.color = room.isStart
            ? startRoomColor
            : normalRoomColor;

        image.raycastTarget = false;

        generatedUI.Add(image.gameObject);

        CreateRoomBorder(rect, room.isStart);
    }

    // --------------------------------------------------
    // ROOM BORDERS
    // --------------------------------------------------

    private void CreateRoomBorder(
        RectTransform roomRect,
        bool isStart)
    {
        Color color = isStart
            ? startRoomBorderColor
            : roomBorderColor;

        float width = roomRect.rect.width;
        float height = roomRect.rect.height;

        CreateBorderPart(
            roomRect,
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(width, borderThickness),
            color);

        CreateBorderPart(
            roomRect,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(width, borderThickness),
            color);

        CreateBorderPart(
            roomRect,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(borderThickness, height),
            color);

        CreateBorderPart(
            roomRect,
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(borderThickness, height),
            color);
    }

    private void CreateBorderPart(
        RectTransform parent,
        Vector2 anchor,
        Vector2 pivot,
        Vector2 size,
        Color color)
    {
        GameObject border = new GameObject(
            "RoomBorder",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        border.transform.SetParent(parent, false);

        RectTransform rect =
            border.GetComponent<RectTransform>();

        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;

        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        Image image = border.GetComponent<Image>();

        image.color = color;
        image.raycastTarget = false;

        border.transform.SetAsLastSibling();

        generatedUI.Add(border);
    }

    // --------------------------------------------------
    // CONNECTIONS
    // --------------------------------------------------

    private void DrawConnections(
        IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        if (connectionPrefab == null)
            return;

        for (int i = 0; i < rooms.Count; i++)
        {
            for (int j = i + 1; j < rooms.Count; j++)
            {
                Bounds a = rooms[i].bounds;
                Bounds b = rooms[j].bounds;

                bool adjacent =
                    Mathf.Approximately(a.max.x, b.min.x) ||
                    Mathf.Approximately(a.min.x, b.max.x) ||
                    Mathf.Approximately(a.max.z, b.min.z) ||
                    Mathf.Approximately(a.min.z, b.max.z);

                if (!adjacent)
                    continue;

                DrawLine(
                    WorldToMinimap(a.center),
                    WorldToMinimap(b.center));
            }
        }
    }

    private void DrawLine(Vector2 start, Vector2 end)
    {
        if (connectionPrefab == null)
            return;

        Image line = Instantiate(connectionPrefab, minimapPanel);

        RectTransform rect = line.rectTransform;

        Vector2 difference = end - start;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);

        rect.anchoredPosition = start;

        rect.sizeDelta = new Vector2(
            difference.magnitude,
            3f);

        rect.localRotation = Quaternion.Euler(
            0f,
            0f,
            Mathf.Atan2(difference.y, difference.x)
            * Mathf.Rad2Deg);

        line.color = connectionColor;
        line.raycastTarget = false;

        generatedUI.Add(line.gameObject);
    }

    // --------------------------------------------------
    // WORLD TO MINIMAP
    // --------------------------------------------------

    private Vector2 WorldToMinimap(Vector3 worldPosition)
    {
        return new Vector2(
            (worldPosition.x - mapBounds.center.x)
                * pixelsPerWorldUnit,

            (worldPosition.z - mapBounds.center.z)
                * pixelsPerWorldUnit);
    }

    // --------------------------------------------------
    // PLAYER ICON
    // --------------------------------------------------

    private void UpdatePlayerIcon()
    {
        if (player == null || playerIcon == null || !hasMap)
            return;

        playerIcon.rectTransform.anchoredPosition =
            WorldToMinimap(player.position);

        if (rotateWithPlayer)
        {
            playerIcon.rectTransform.localRotation =
                Quaternion.Euler(
                    0f,
                    0f,
                    -player.eulerAngles.y);
        }

        playerIcon.transform.SetAsLastSibling();
    }

    // --------------------------------------------------
    // CLEAR MINIMAP
    // --------------------------------------------------

    private void ClearMinimap()
    {
        foreach (GameObject obj in generatedUI)
        {
            if (obj != null)
                Destroy(obj);
        }

        generatedUI.Clear();

        hasMap = false;
    }

    // --------------------------------------------------
    // TOGGLE MINIMAP
    // --------------------------------------------------

    public void ToggleMinimap()
    {
        if (minimapPanel == null)
            return;

        minimapPanel.gameObject.SetActive(
            !minimapPanel.gameObject.activeSelf);
    }
}
