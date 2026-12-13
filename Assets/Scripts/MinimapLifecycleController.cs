
using UnityEngine;
using UnityEngine.SceneManagement;

public class MinimapLifecycleController : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string gameplaySceneName = "Horror";

    [Header("Debug")]
    [SerializeField] private bool showDebugMessages = true;

    private ProceduralMinimap minimap;
    private GameObject minimapUI;

    private bool isSpectator;
    private bool hasSearched;

    // --------------------------------------------------
    // LIFECYCLE
    // --------------------------------------------------

    private void Awake()
    {
        FindMinimap();
    }

    private void OnEnable()
    {
        PlayerLife.AnyPlayerDied += OnPlayerDied;
        PlayerLife.AnyPlayerRevived += OnPlayerRevived;
        PlayerLife.AnyPlayerExited += OnPlayerExited;

        SceneManager.activeSceneChanged += OnSceneChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        FindMinimap();
        UpdateMinimap();
    }

    private void Update()
    {
        // Retry if the minimap is created later.
        if (minimapUI == null)
        {
            FindMinimap();
            UpdateMinimap();
        }
    }

    private void OnDisable()
    {
        PlayerLife.AnyPlayerDied -= OnPlayerDied;
        PlayerLife.AnyPlayerRevived -= OnPlayerRevived;
        PlayerLife.AnyPlayerExited -= OnPlayerExited;

        SceneManager.activeSceneChanged -= OnSceneChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // --------------------------------------------------
    // AUTOMATIC MINIMAP FINDING
    // --------------------------------------------------

    private void FindMinimap()
    {
        if (minimapUI != null)
            return;

        minimap = FindFirstObjectByType<ProceduralMinimap>(
            FindObjectsInactive.Include
        );

        if (minimap == null)
        {
            hasSearched = true;
            return;
        }

        minimapUI = minimap.MinimapUI;

        if (minimapUI != null)
        {
            hasSearched = true;

            Log("Found minimap UI: " + minimapUI.name);
        }
    }

    // --------------------------------------------------
    // SCENE MANAGEMENT
    // --------------------------------------------------

    private void OnSceneChanged(Scene oldScene, Scene newScene)
    {
        if (newScene.name != gameplaySceneName)
        {
            isSpectator = false;
            SetMinimap(false);
        }
        else
        {
            FindMinimap();
            UpdateMinimap();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != gameplaySceneName)
        {
            SetMinimap(false);
            return;
        }

        isSpectator = false;

        FindMinimap();
        UpdateMinimap();
    }

    // --------------------------------------------------
    // PLAYER EVENTS
    // --------------------------------------------------

    private void OnPlayerDied(PlayerLife player, string cause)
    {
        if (player == null || !player.IsLocal)
            return;

        isSpectator = true;

        SetMinimap(false);

        Log("Local player died. Minimap disabled.");
    }

    private void OnPlayerExited(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        isSpectator = true;

        SetMinimap(false);

        Log("Local player exited. Minimap disabled.");
    }

    private void OnPlayerRevived(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        isSpectator = false;

        UpdateMinimap();

        Log("Local player revived. Minimap enabled.");
    }

    // --------------------------------------------------
    // MINIMAP CONTROL
    // --------------------------------------------------

    private void UpdateMinimap()
    {
        bool inGameplay =
            SceneManager.GetActiveScene().name == gameplaySceneName;

        SetMinimap(inGameplay && !isSpectator);
    }

    private void SetMinimap(bool visible)
    {
        if (minimapUI == null)
            FindMinimap();

        if (minimapUI == null)
            return;

        if (minimapUI.activeSelf != visible)
        {
            minimapUI.SetActive(visible);

            Log("Minimap visibility: " + visible);
        }
    }

    // --------------------------------------------------
    // DEBUG
    // --------------------------------------------------

    private void Log(string message)
    {
        if (showDebugMessages)
        {
            Debug.Log("[MinimapLifecycle] " + message, this);
        }
    }
}
