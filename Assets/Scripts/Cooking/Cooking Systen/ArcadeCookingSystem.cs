using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class ArcadeCookingStation : MonoBehaviourPunCallbacks
{
    public enum StationType
    {
        Processor,
        Assembly
    }

    private enum StationState
    {
        Empty,
        Loaded,
        Processing,
        Ready
    }

    [Header("Station")]
    public StationType stationType;

    [Tooltip("Used by preparation stations only.")]
    public CookingProcessSO[] processes;

    [Tooltip("Used by assembly stations only.")]
    public RecipeSO[] dishes;

    [Tooltip("Enable for a grill. Disable for a chopping board.")]
    public bool startProcessingOnPlacement;

    [Min(1)]
    public int maxAssemblyIngredients = 8;

    [Header("Station Audio (3D)")]
    [SerializeField] private AudioSource grillLoopSource;
    [SerializeField] private AudioClip grillCompleteDingClip; // NEW
    [SerializeField] private AudioSource assemblerAudioSource;
    [SerializeField] private AudioClip assemblerPoofClip;
    private StationState state;

    private readonly List<string> ingredients = new List<string>();

    private string outputId = "";
    private double finishTime;
    private float processDuration;

    // One inventory transfer at a time.
    private int pendingActor;
    private int pendingToken;
    private int nextToken;

    private bool pendingCollection;
    private bool pendingIngredientReturn;
    private string pendingItemId = "";

    // Read by CookingStationVisuals.
    public bool IsProcessing => state == StationState.Processing;
    public bool IsLoaded => state == StationState.Loaded;
    public bool IsEmpty => state == StationState.Empty;
    public bool IsReady => state == StationState.Ready;
    public StationType StationKind => stationType;

    // Prevent the same inventory grant being handled twice.
    private readonly Dictionary<int, bool> handledTransactions =
        new Dictionary<int, bool>();

    private bool HasAuthority =>
        !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    private double CurrentTime =>
        PhotonNetwork.InRoom
            ? PhotonNetwork.Time
            : Time.timeAsDouble;

    // Read by CookingStationVisuals.
    public IReadOnlyList<string> IngredientIds => ingredients;
    public bool HasReadyOutput => state == StationState.Ready;
    public string OutputItemId => outputId;

    public string Status => GetStatus("E", "F", "R");

    public string GetStatus(
        string useKey,
        string workKey,
        string removeKey)
    {
        if (pendingActor != 0)
            return "Transferring item...";

        switch (state)
        {
            case StationState.Empty:
                return $"{useKey}: place selected ingredient";

            case StationState.Loaded:
                return stationType == StationType.Processor
                    ? $"On board: {GetIngredientSummary()}\n" +
                      $"{workKey}: prepare | " +
                      $"{removeKey}: retrieve ingredient"
                    : $"Contents: {GetIngredientSummary()}\n" +
                      $"{useKey}: add | {workKey}: combine | " +
                      $"{removeKey}: retrieve last";

            case StationState.Processing:
                float remaining = Mathf.Max(
                    0f,
                    (float)(finishTime - CurrentTime));

                return $"Preparing: {GetIngredientSummary()}\n" +
                       $"{remaining:F1}s remaining";

            case StationState.Ready:
                return $"{useKey}: collect {GetItemName(outputId)}";

            default:
                return "";
        }
    }

    private string GetItemName(string id)
    {
        if (string.IsNullOrEmpty(id))
            return "Unknown item";

        ItemData item = ItemDatabase.Get(id);

        return item != null
            ? item.displayName
            : $"Unknown item ({id})";
    }

    private string GetIngredientSummary()
    {
        Dictionary<string, int> counts =
            new Dictionary<string, int>();

        List<string> orderedIds = new List<string>();

        foreach (string id in ingredients)
        {
            if (!counts.ContainsKey(id))
            {
                counts[id] = 0;
                orderedIds.Add(id);
            }

            counts[id]++;
        }

        List<string> labels = new List<string>();

        foreach (string id in orderedIds)
        {
            labels.Add(
                $"{GetItemName(id)} x{counts[id]}");
        }

        return string.Join(", ", labels);
    }

    private void Start()
    {
        if (PhotonNetwork.InRoom &&
            !PhotonNetwork.IsMasterClient)
        {
            photonView.RPC(
                nameof(RpcRequestState),
                RpcTarget.MasterClient);
        }
    }

    private void Update()
    {
        if (!HasAuthority)
            return;

        if (state == StationState.Processing &&
            CurrentTime >= finishTime)
        {
            state = StationState.Ready;
            BroadcastState();

            // Grill stations
            if (stationType == StationType.Processor &&
                startProcessingOnPlacement)
            {
                StopGrillLoop();
                PlayGrillCompleteDing();
            }
        }
    }

    // ---------- Local player requests ----------

    public void RequestUse(ItemData selectedItem)
    {
        string itemId = selectedItem != null
            ? selectedItem.Id
            : "";

        if (!PhotonNetwork.InRoom)
        {
            HandleUse(1, itemId);
            return;
        }

        photonView.RPC(
            nameof(RpcRequestUse),
            RpcTarget.MasterClient,
            itemId);
    }

    public void RequestWork()
    {
        if (!PhotonNetwork.InRoom)
        {
            HandleWork();
            return;
        }

        photonView.RPC(
            nameof(RpcRequestWork),
            RpcTarget.MasterClient);
    }

    public void RequestRemoveLast()
    {
        if (!PhotonNetwork.InRoom)
        {
            HandleRemoveLast(1);
            return;
        }

        photonView.RPC(
            nameof(RpcRequestRemoveLast),
            RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RpcRequestUse(
        string selectedItemId,
        PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        HandleUse(
            info.Sender.ActorNumber,
            selectedItemId);
    }

    [PunRPC]
    private void RpcRequestWork(PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        HandleWork();
    }

    [PunRPC]
    private void RpcRequestRemoveLast(PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        HandleRemoveLast(info.Sender.ActorNumber);
    }

    private void PlayGrillCompleteDing()
    {
        if (grillLoopSource == null || grillCompleteDingClip == null)
            return;

        if (!PhotonNetwork.InRoom)
        {
            grillLoopSource.PlayOneShot(grillCompleteDingClip);
            return;
        }

        photonView.RPC(nameof(RpcPlayGrillCompleteDing), RpcTarget.All);
    }

    [PunRPC]
    private void RpcPlayGrillCompleteDing()
    {
        if (grillLoopSource != null && grillCompleteDingClip != null)
            grillLoopSource.PlayOneShot(grillCompleteDingClip);
    }

    // ---------- Master station logic ----------

    private void HandleUse(
        int actor,
        string selectedItemId)
    {
        if (pendingActor != 0 ||
            state == StationState.Processing)
        {
            return;
        }

        if (state == StationState.Ready)
        {
            BeginTransaction(actor, outputId, true);
            return;
        }

        if (string.IsNullOrEmpty(selectedItemId))
            return;

        ItemData selectedItem =
            ItemDatabase.Get(selectedItemId);

        if (selectedItem == null)
            return;

        if (stationType == StationType.Processor)
        {
            if (state != StationState.Empty)
                return;

            CookingProcessSO process =
                FindProcess(selectedItemId);

            if (process == null)
                return;
        }
        else
        {
            if (ingredients.Count >= maxAssemblyIngredients)
                return;

            if (!AppearsInAnyDish(selectedItemId))
                return;
        }

        BeginTransaction(
            actor,
            selectedItemId,
            false);
    }

    private void HandleWork()
    {
        if (pendingActor != 0 ||
            state != StationState.Loaded)
        {
            return;
        }

        if (stationType == StationType.Processor)
        {
            StartProcessing();
            return;
        }

        if (dishes == null)
            return;

        foreach (RecipeSO dish in dishes)
        {
            if (dish == null ||
                dish.resultItem == null ||
                !dish.Matches(ingredients))
            {
                continue;
            }

            // Do not consume assembly contents if the output
            // cannot be resolved by the inventory database.
            if (ItemDatabase.Get(dish.resultItem.Id) == null)
            {
                Debug.LogWarning(
                    $"[{name}] Result '{dish.resultItem.Id}' " +
                    "is missing from ItemDatabase.",
                    this);
                return;
            }

            outputId = dish.resultItem.Id;
            ingredients.Clear();
            state = StationState.Ready;

            BroadcastState();

            // Assembly station dish completed: play poof.
            if (stationType == StationType.Assembly)
                PlayAssemblerPoof();

            return;
        }

        Debug.Log(
            $"[{name}] No matching recipe. " +
            "Retrieve ingredients with the remove key.",
            this);
    }

    private void HandleRemoveLast(int actor)
    {
        if (pendingActor != 0 ||
            state != StationState.Loaded ||
            ingredients.Count == 0)
        {
            return;
        }

        string itemId =
            ingredients[ingredients.Count - 1];

        BeginTransaction(
            actor,
            itemId,
            true,
            true);
    }

    private void StartProcessing()
    {
        state = StationState.Processing;
        finishTime = CurrentTime + processDuration;

        BroadcastState();

        // Grill stations: start 3D fire loop when processing begins.
        if (stationType == StationType.Processor &&
            startProcessingOnPlacement)
        {
            StartGrillLoop();
        }
    }

    private CookingProcessSO FindProcess(string inputId)
    {
        if (processes == null)
            return null;

        foreach (CookingProcessSO process in processes)
        {
            if (process != null &&
                process.inputItem != null &&
                process.outputItem != null &&
                process.inputItem.Id == inputId)
            {
                return process;
            }
        }

        return null;
    }

    private bool AppearsInAnyDish(string itemId)
    {
        if (dishes == null)
            return false;

        foreach (RecipeSO dish in dishes)
        {
            if (dish == null || dish.ingredients == null)
                continue;

            foreach (ItemData ingredient in dish.ingredients)
            {
                if (ingredient != null &&
                    ingredient.Id == itemId)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool CanAcceptIngredient(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
            return false;

        if (stationType == StationType.Processor)
            return FindProcess(itemId) != null;

        return AppearsInAnyDish(itemId);
    }

    // ---------- Personal inventory transfers ----------

    private void BeginTransaction(
        int actor,
        string itemId,
        bool collection,
        bool ingredientReturn = false)
    {
        pendingActor = actor;
        pendingItemId = itemId;
        pendingCollection = collection;
        pendingIngredientReturn = ingredientReturn;
        pendingToken = ++nextToken;

        BroadcastState();

        if (!PhotonNetwork.InRoom)
        {
            bool success = ApplyInventoryTransaction(
                pendingToken,
                itemId,
                collection);

            CompleteTransaction(
                actor,
                pendingToken,
                success);

            return;
        }

        if (!PhotonNetwork.CurrentRoom.Players.TryGetValue(
            actor,
            out Player targetPlayer))
        {
            ClearPending();
            BroadcastState();
            return;
        }

        photonView.RPC(
            nameof(RpcInventoryTransaction),
            targetPlayer,
            pendingToken,
            itemId,
            collection);
    }

    [PunRPC]
    private void RpcInventoryTransaction(
        int token,
        string itemId,
        bool collection,
        PhotonMessageInfo info)
    {
        if (!info.Sender.IsMasterClient)
            return;

        bool success = ApplyInventoryTransaction(
            token,
            itemId,
            collection);

        photonView.RPC(
            nameof(RpcConfirmTransaction),
            RpcTarget.MasterClient,
            token,
            success);
    }

    private bool ApplyInventoryTransaction(
        int token,
        string itemId,
        bool collection)
    {
        if (handledTransactions.TryGetValue(
            token,
            out bool previousResult))
        {
            return previousResult;
        }

        InventoryContainer inventory =
            InventoryContainer.Get("Player");

        ItemData item = ItemDatabase.Get(itemId);

        bool success = false;

        if (inventory == null)
        {
            Debug.LogWarning(
                "[Cooking] Player inventory not found.",
                this);
        }
        else if (inventory.IsShared)
        {
            Debug.LogWarning(
                "[Cooking] Player inventory must not be Shared.",
                this);
        }
        else if (item == null)
        {
            Debug.LogWarning(
                $"[Cooking] '{itemId}' is missing from ItemDatabase.",
                this);
        }
        else if (collection)
        {
            if (inventory.FitCount(item, 1) >= 1)
            {
                success = inventory.Add(item, 1) == 0;
            }
            else
            {
                Debug.LogWarning(
                    $"[Cooking] No inventory space for " +
                    $"{item.displayName}. Item stays on station.",
                    this);
            }
        }
        else
        {
            success = inventory.Remove(item, 1);
        }

        handledTransactions[token] = success;
        return success;
    }

    [PunRPC]
    private void RpcConfirmTransaction(
        int token,
        bool success,
        PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        CompleteTransaction(
            info.Sender.ActorNumber,
            token,
            success);
    }

    private void CompleteTransaction(
        int actor,
        int token,
        bool success)
    {
        if (pendingActor != actor ||
            pendingToken != token)
        {
            return;
        }

        if (success)
        {
            if (pendingCollection)
            {
                if (pendingIngredientReturn)
                {
                    ingredients.RemoveAt(
                        ingredients.Count - 1);

                    state = ingredients.Count > 0
                        ? StationState.Loaded
                        : StationState.Empty;

                    if (stationType == StationType.Processor)
                    {
                        outputId = "";
                        processDuration = 0f;
                        finishTime = 0;
                    }
                }
                else
                {
                    ingredients.Clear();
                    outputId = "";
                    processDuration = 0f;
                    finishTime = 0;
                    state = StationState.Empty;
                }
            }
            else
            {
                ingredients.Add(pendingItemId);
                state = StationState.Loaded;

                if (stationType == StationType.Processor)
                {
                    CookingProcessSO process =
                        FindProcess(pendingItemId);

                    outputId = process.outputItem.Id;
                    processDuration = process.duration;
                }
            }
        }

        bool shouldAutoStart =
            success &&
            !pendingCollection &&
            stationType == StationType.Processor &&
            startProcessingOnPlacement;

        ClearPending();

        if (shouldAutoStart)
            StartProcessing();
        else
            BroadcastState();
    }

    private void ClearPending()
    {
        pendingActor = 0;
        pendingItemId = "";
        pendingCollection = false;
        pendingIngredientReturn = false;
    }

    // ---------- Station audio helpers (3D) ----------

    private void StartGrillLoop()
    {
        if (grillLoopSource == null)
            return;

        if (!PhotonNetwork.InRoom)
        {
            if (!grillLoopSource.isPlaying)
                grillLoopSource.Play();
            return;
        }

        photonView.RPC(nameof(RpcStartGrillLoop), RpcTarget.All);
    }

    private void StopGrillLoop()
    {
        if (grillLoopSource == null)
            return;

        if (!PhotonNetwork.InRoom)
        {
            if (grillLoopSource.isPlaying)
                grillLoopSource.Stop();
            return;
        }

        photonView.RPC(nameof(RpcStopGrillLoop), RpcTarget.All);
    }

    [PunRPC]
    private void RpcStartGrillLoop()
    {
        if (grillLoopSource != null && !grillLoopSource.isPlaying)
            grillLoopSource.Play();
    }

    [PunRPC]
    private void RpcStopGrillLoop()
    {
        if (grillLoopSource != null && grillLoopSource.isPlaying)
            grillLoopSource.Stop();
    }

    private void PlayAssemblerPoof()
    {
        if (assemblerAudioSource == null || assemblerPoofClip == null)
            return;

        if (!PhotonNetwork.InRoom)
        {
            assemblerAudioSource.PlayOneShot(assemblerPoofClip);
            return;
        }

        photonView.RPC(nameof(RpcPlayAssemblerPoof), RpcTarget.All);
    }

    [PunRPC]
    private void RpcPlayAssemblerPoof()
    {
        if (assemblerAudioSource != null && assemblerPoofClip != null)
            assemblerAudioSource.PlayOneShot(assemblerPoofClip);
    }

    // ---------- Shared station state ----------

    private void BroadcastState()
    {
        if (!PhotonNetwork.InRoom)
            return;

        photonView.RPC(
            nameof(RpcApplyState),
            RpcTarget.Others,
            (int)state,
            ingredients.ToArray(),
            outputId,
            finishTime,
            processDuration,
            pendingActor);
    }

    [PunRPC]
    private void RpcRequestState(PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        photonView.RPC(
            nameof(RpcApplyState),
            info.Sender,
            (int)state,
            ingredients.ToArray(),
            outputId,
            finishTime,
            processDuration,
            pendingActor);
    }

    [PunRPC]
    private void RpcApplyState(
        int newState,
        string[] ingredientIds,
        string newOutputId,
        double newFinishTime,
        float newDuration,
        int newPendingActor,
        PhotonMessageInfo info)
    {
        if (!info.Sender.IsMasterClient)
            return;

        state = (StationState)newState;

        ingredients.Clear();
        ingredients.AddRange(ingredientIds);

        outputId = newOutputId;
        finishTime = newFinishTime;
        processDuration = newDuration;
        pendingActor = newPendingActor;
    }
}
