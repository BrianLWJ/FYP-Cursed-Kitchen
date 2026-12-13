
using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class LocationRun : MonoBehaviourPunCallbacks,
    Photon.Realtime.IOnEventCallback
{
    [Header("Containers")]
    [SerializeField] private InventoryLink player = new InventoryLink("Player");
    [SerializeField] private InventoryLink temporary = new InventoryLink("Temporary");
    [SerializeField] private InventoryLink permanent = new InventoryLink("Permanent");

    [Header("Lives")]
    [SerializeField, Min(1)] private int startingLives = 3;
    [SerializeField] private string livesSaveKey = "TeamLives";
    [SerializeField] private bool showLivesUI = true;
    [SerializeField, Range(12, 40)] private int livesFontSize = 24;

    [Header("Scene Names")]
    [SerializeField] private string nextSceneName = "Cooking";
    [SerializeField] private string deadSceneName = "Dead";

    [Header("Rules")]
    [SerializeField] private bool startFresh = true;
    [SerializeField] private bool loseCarriedOnExit = true;
    [SerializeField] private bool depositCarriedOnExit = true;

    [Header("Scene Transition")]
    [SerializeField, Min(0f)] private float sceneChangeDelay = 2f;
    [SerializeField, Min(1f)] private float waitForMasterSeconds = 6f;

    [Header("Events")]
    public UnityEvent onExtracted;
    public UnityEvent onRunCompleted;
    public UnityEvent onFailed;

    [Header("Debug")]
    [SerializeField] private bool verbose = true;

    private bool completed;
    private bool extractionInProgress;

    private Coroutine loadRoutine;

    private float nextCheck;
    private float nextWaitLog;

    private bool HasAuthority =>
        !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    // ---------------- SHARED TEAM LIVES ----------------

    public int Lives { get; private set; }

    private const string TeamLivesProperty = "TeamLives";

    private static int offlineLives;
    private static bool offlineLivesInitialized;

    private void LoadLives()
    {
        if (!PhotonNetwork.InRoom)
        {
            if (!offlineLivesInitialized)
            {
                offlineLives = startingLives;
                offlineLivesInitialized = true;
            }

            Lives = offlineLives;
            Log("Offline team lives: " + Lives);
            return;
        }

        if (PhotonNetwork.CurrentRoom == null)
            return;

        var properties = PhotonNetwork.CurrentRoom.CustomProperties;

        if (properties.TryGetValue(TeamLivesProperty, out object value))
        {
            Lives = (int)value;
            Log("Loaded shared team lives: " + Lives);
        }
        else if (PhotonNetwork.IsMasterClient)
        {
            Lives = startingLives;

            var newProperties =
                new ExitGames.Client.Photon.Hashtable
                {
                    { TeamLivesProperty, Lives }
                };

            PhotonNetwork.CurrentRoom.SetCustomProperties(newProperties);

            Log("New multiplayer session. Team lives: " + Lives);
        }
        else
        {
            Lives = startingLives;
            Log("Waiting for Master Client to initialize team lives.");
        }
    }

    private void SetLives(int amount)
    {
        amount = Mathf.Max(0, amount);

        if (!PhotonNetwork.InRoom)
        {
            offlineLives = amount;
            offlineLivesInitialized = true;
            Lives = amount;

            Log("Offline team lives updated: " + Lives);
            return;
        }

        if (!PhotonNetwork.IsMasterClient ||
            PhotonNetwork.CurrentRoom == null)
            return;

        Lives = amount;

        var properties =
            new ExitGames.Client.Photon.Hashtable
            {
                { TeamLivesProperty, Lives }
            };

        PhotonNetwork.CurrentRoom.SetCustomProperties(properties);

        Log("Master updated shared team lives: " + Lives);
    }

    private void LoseLife()
    {
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            return;

        SetLives(Lives - 1);

        Log("TEAM LOST A LIFE! Remaining lives: " + Lives);
    }

    public override void OnRoomPropertiesUpdate(
        ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        base.OnRoomPropertiesUpdate(propertiesThatChanged);

        if (propertiesThatChanged.TryGetValue(
            TeamLivesProperty, out object value))
        {
            Lives = (int)value;
            Log("Shared team lives synchronized: " + Lives);
        }
    }

    [ContextMenu("RESET TEAM LIVES")]
    public void ResetLives()
    {
        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
        {
            Log("Only the Master Client can reset team lives.");
            return;
        }

        SetLives(startingLives);
        Log("Team lives reset to " + startingLives);
    }

    // ---------------- LIFECYCLE ----------------

    public override void OnEnable()
    {
        base.OnEnable();

        PlayerLife.TeamWiped += OnNobodyExploring;
    }

    public override void OnDisable()
    {
        base.OnDisable();

        PlayerLife.TeamWiped -= OnNobodyExploring;
    }

    private void Start()
    {
        if (PhotonNetwork.InRoom)
            PhotonNetwork.AutomaticallySyncScene = true;

        LoadLives();

        // IMPORTANT:
        // Restore persistent player states for the new run.
        // This resets IsDead and HasExited on surviving players.
        PlayerLife.ResetRoundState();

        if (!startFresh)
            return;

        InventoryContainer carried = player.Value;

        if (carried != null)
            carried.Clear();

        if (HasAuthority)
        {
            InventoryContainer temp = temporary.Value;

            if (temp != null)
                temp.Clear();
        }
    }

    // ---------------- EXTRACTION ----------------

    public void Extract()
    {
        if (completed || extractionInProgress)
            return;

        PlayerLife me = GetLocalPlayer();

        if (me == null)
        {
            Debug.LogWarning(
                "[LocationRun] Cannot extract. No living local player found.",
                this);

            return;
        }

        extractionInProgress = true;

        Log(me.PlayerName + " is extracting.");

        if (depositCarriedOnExit)
        {
            InventoryContainer carried = player.Value;
            InventoryContainer perm = permanent.Value;

            if (carried != null && perm != null)
            {
                Log("Depositing " + carried.TotalItems +
                    " carried items into Permanent.");

                carried.TransferAllTo(perm);
            }
            else
            {
                Debug.LogWarning(
                    "[LocationRun] Player or Permanent inventory missing.",
                    this);
            }
        }
        else if (loseCarriedOnExit)
        {
            InventoryContainer carried = player.Value;

            if (carried != null)
                carried.Clear();
        }

        try
        {
            onExtracted?.Invoke();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        // PlayerLife handles network synchronization and spectator state.
        me.Exit();

        Log("Extraction requested successfully.");
    }

    private static PlayerLife GetLocalPlayer()
    {
        foreach (PlayerLife life in PlayerLife.Players)
        {
            if (life == null)
                continue;

            if (!life.IsLocal)
                continue;

            if (life.IsDead || life.HasExited)
                continue;

            return life;
        }

        return null;
    }

    // ---------------- TEAM WIPE ----------------

    private void OnNobodyExploring()
    {
        if (completed)
            return;

        Log("Nobody is left exploring.");

        if (PlayerLife.AnyoneExited)
        {
            BeginCompletion("TeamWiped event");
        }
        else
        {
            BeginFailedRun("TeamWiped event");
        }
    }

    // ---------------- FAILED RUN ----------------

    private void BeginFailedRun(string source)
    {
        if (completed)
            return;

        completed = true;

        Log("FAILED RUN: " + source);

        if (HasAuthority)
            LoseLife();

        if (HasAuthority)
        {
            InventoryContainer temp = temporary.Value;

            if (temp != null)
                temp.Clear();
        }

        InventoryContainer carried = player.Value;

        if (carried != null)
            carried.Clear();

        try
        {
            onFailed?.Invoke();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (!HasAuthority)
            return;

        if (Lives > 0)
        {
            Log("Lives remaining: " + Lives +
                ". Returning to Cooking.");

            LoadScene(nextSceneName);
        }
        else
        {
            Log("NO LIVES LEFT. Loading Dead scene.");

            LoadScene(deadSceneName);
        }
    }

    // ---------------- SUCCESSFUL RUN ----------------

    private void BeginCompletion(string source)
    {
        if (completed)
            return;

        completed = true;

        Log("SUCCESSFUL RUN: " + source);

        if (HasAuthority)
        {
            try
            {
                TransferTemporaryToPermanent();
            }
            catch (System.Exception exception)
            {
                Debug.LogError(
                    "[LocationRun] Inventory transfer failed: " + exception,
                    this);
            }
        }

        try
        {
            onRunCompleted?.Invoke();
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (HasAuthority)
            LoadScene(nextSceneName);
    }

    // ---------------- INVENTORY TRANSFER ----------------

    private void TransferTemporaryToPermanent()
    {
        InventoryContainer temp = temporary.Value;
        InventoryContainer perm = permanent.Value;

        if (temp == null || perm == null)
        {
            Debug.LogWarning(
                "[LocationRun] Temporary or Permanent container missing.",
                this);
            return;
        }

        Log("Moving " + temp.TotalItems +
            " item(s) from Temporary to Permanent.");

        temp.TransferAllTo(perm);
        temp.Clear();
    }

    // ---------------- SCENE LOADING ----------------

    private void LoadScene(string sceneName)
    {
        if (loadRoutine != null)
            return;

        loadRoutine = StartCoroutine(GoToScene(sceneName));
    }

    private IEnumerator GoToScene(string sceneName)
    {
        Log("Loading " + sceneName + " in " +
            sceneChangeDelay + " seconds.");

        yield return new WaitForSecondsRealtime(sceneChangeDelay);

        if (string.IsNullOrEmpty(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "[LocationRun] Scene '" + sceneName +
                "' cannot be loaded. Check Build Settings.", this);

            loadRoutine = null;
            yield break;
        }

        if (!PhotonNetwork.InRoom)
        {
            Log("Offline loading: " + sceneName);

            SceneManager.LoadScene(sceneName);
            yield break;
        }

        PhotonNetwork.AutomaticallySyncScene = true;

        // Only the Master Client starts the network scene transition.
        // Other clients are synchronized automatically by Photon.
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("Waiting for Master Client to load " + sceneName);
            yield break;
        }

        Log("Master Client loading " + sceneName);

        PhotonNetwork.LoadLevel(sceneName);
    }

    // ---------------- PHOTON EVENTS ----------------

    public void OnEvent(ExitGames.Client.Photon.EventData photonEvent)
    {
        if (photonEvent.Code != PlayerLife.TeamWipeEventCode)
            return;

        bool anyoneExited =
            photonEvent.CustomData is object[] data &&
            data.Length > 0 &&
            data[0] is bool exited &&
            exited;

        Log("Received team wipe event. Anyone escaped: " + anyoneExited);

        PlayerLife.NotifyTeamWipeFromNetwork(anyoneExited);
    }

    public override void OnMasterClientSwitched(
        Photon.Realtime.Player newMasterClient)
    {
        base.OnMasterClientSwitched(newMasterClient);

        if (!PhotonNetwork.IsMasterClient)
            return;

        Log("I am now the Master Client. Checking shared lives.");

        LoadLives();
    }

    // ---------------- SAFETY WATCHDOG ----------------

    private void Update()
    {
        if (completed || Time.unscaledTime < nextCheck)
            return;

        nextCheck = Time.unscaledTime + 0.5f;

        if (PlayerLife.Players.Count == 0)
            return;

        if (!PlayerLife.AnyAlive())
        {
            if (PlayerLife.AnyoneExited)
                BeginCompletion("Watchdog");
            else
                BeginFailedRun("Watchdog");

            return;
        }

        if (PlayerLife.AnyoneExited &&
            Time.unscaledTime >= nextWaitLog)
        {
            nextWaitLog = Time.unscaledTime + 5f;

            Log("Waiting for remaining players: " +
                PlayerLife.DescribeExploring());
        }
    }

    // ---------------- LIVES UI ----------------

    private void OnGUI()
    {
        if (!showLivesUI)
            return;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = livesFontSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(15, 15, 8, 8)
        };

        style.normal.textColor = Color.white;

        GUI.Box(
            new Rect(15f, 15f, 180f, 55f),
            "♥  LIVES: " + Lives,
            style
        );
    }

    // ---------------- DEBUG ----------------

    private void Log(string message)
    {
        if (verbose)
            Debug.Log("[LocationRun] " + message, this);
    }
}
