using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(PhotonView))]
public class CustomerController : MonoBehaviourPunCallbacks,
    IPunInstantiateMagicCallback, IPunObservable
{
    public enum CustomerState
    {
        WalkingToSeat,
        WaitingForOrder,
        WaitingForFood,
        Eating,
        Done
    }

    [System.Serializable]
    public class OrderVisual
    {
        public FoodSO item;
        public GameObject visualPrefab;
        public Vector3 localPosition = Vector3.zero;
        public Vector3 localRotation = Vector3.zero;
        public Vector3 localScale = Vector3.one;
    }

    [Header("Seat & Movement")]
    [SerializeField] private CustomerSeat seat;
    [SerializeField] private float stopDistance = 0.2f;

    [Header("Order")]
    public RecipeSO desiredDish;

    [Header("Special Customer")]
    [SerializeField] private RecipeSO fixedOrder;
    [SerializeField] private bool spawnOnlyOncePerSession;

    [Header("Order Visual")]
    [SerializeField] private Transform orderDisplayPoint;

    [Tooltip("Optional fixed model-only override. Leave empty for dish mappings.")]
    [SerializeField] private GameObject orderVisualPrefab;

    [SerializeField] private List<OrderVisual> orderVisuals = new();

    [Header("Leave Timing")]
    [Header("Customer Patience")]
    [SerializeField, Min(1f)]
    private float patienceDuration = 120f;

    [Tooltip("Assign the fill GameObject of the patience bar.")]
    [SerializeField]
    private GameObject patienceMeter;

    private double patienceEndsAt;
    private Vector3 patienceMeterOriginalScale;

    [Header("Patience Meter Colors")]
    [SerializeField] private Color normalColor = Color.green;
    [SerializeField] private Color warningColor = Color.yellow;
    [SerializeField] private Color criticalColor = Color.red;

    [SerializeField, Range(0f, 1f)]
    private float warningThreshold = 0.5f;

    [SerializeField, Range(0f, 1f)]
    private float criticalThreshold = 0.25f;

    private Image patienceImage;

    [SerializeField, Min(0f)] private float leaveDelayAfterEating = 3f;

    private NavMeshAgent agent;
    private CustomerState state = CustomerState.WalkingToSeat;
    private GameObject orderVisualInstance;

    private bool initialized;
    private bool showOrderVisual;
    private bool servingBusy;
    private double leaveAt;

    private int pendingActor;
    private int pendingPlayerViewId;
    private int pendingToken;
    private int nextToken;
    private string pendingFoodId;

    private readonly Dictionary<int, bool> processedTransfers = new();

    public CustomerSeat Seat => seat;
    public CustomerState State => state;
    public CustomerManager Manager { get; set; }
    public RecipeSO FixedOrder => fixedOrder;
    public RecipeSO DesiredDish => desiredDish;
    public bool SpawnOnlyOncePerSession => spawnOnlyOncePerSession;
    public bool HasOrder => desiredDish != null;

    private bool HasAuthority =>
        !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    private bool IsWaiting =>
        state == CustomerState.WaitingForOrder ||
        state == CustomerState.WaitingForFood;

    private double CurrentTime =>
        PhotonNetwork.InRoom ? PhotonNetwork.Time : Time.timeAsDouble;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        // Only the master simulates navigation.
        if (!HasAuthority)
            agent.enabled = false;

        if (patienceMeter != null)
        {
            patienceImage = patienceMeter.GetComponent<Image>();

            if (patienceImage == null)
                Debug.LogWarning("Patience Meter GameObject needs an Image component.", this);

            patienceMeterOriginalScale = patienceMeter.transform.localScale;
            patienceMeter.SetActive(false);
        }
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        Manager = CustomerManager.Instance;

        if (Manager == null)
        {
            Debug.LogError("CustomerManager is missing.", this);
            return;
        }

        object[] data = photonView.InstantiationData;

        Initialize(
            Manager.GetSeat((int)data[0]),
            Manager.GetDish((int)data[1]));
    }

    public void Initialize(CustomerSeat assignedSeat, RecipeSO assignedDish)
    {
        seat = assignedSeat;
        desiredDish = fixedOrder != null ? fixedOrder : assignedDish;
        state = CustomerState.WalkingToSeat;
        initialized = true;

        if (seat != null)
            seat.SetOccupied(true);

        if (!HasAuthority)
            return;

        if (seat == null || !agent.enabled || !agent.isOnNavMesh)
        {
            Debug.LogWarning(
                $"Customer '{name}': check its seat and NavMesh spawn position.",
                this);
            return;
        }

        agent.isStopped = false;
        agent.stoppingDistance = stopDistance;
        agent.SetDestination(seat.transform.position);
    }

    private void Update()
    {
        if (HasAuthority && initialized)
        {
            if (state == CustomerState.WalkingToSeat &&
                seat != null &&
                agent.enabled &&
                agent.isOnNavMesh &&
                !agent.pathPending &&
                agent.pathStatus == NavMeshPathStatus.PathComplete &&
                agent.remainingDistance <= stopDistance &&
                (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f))
            {
                OnArrivedAtSeat();
            }

            if (state == CustomerState.Eating && CurrentTime >= leaveAt)
                Leave();

            // CUSTOMER PATIENCE
            if (IsWaiting && CurrentTime >= patienceEndsAt)
            {
                // Customer ran out of patience.
                if (OrderEvaluation.Instance != null)
                {
                    OrderEvaluation.Instance.ApplyWrongDishPenalty();
                }

                Leave();
                return;
            }
        }

        // These are local decorations; never network their visibility.
        if (IsWaiting && orderVisualInstance == null)
            SpawnOrderVisual();

        if (orderVisualInstance != null)
            orderVisualInstance.SetActive(showOrderVisual && IsWaiting);

        UpdatePatienceMeter();
    }

    private void OnArrivedAtSeat()
    {
        agent.isStopped = true;
        agent.ResetPath();

        // Preserve your previous seating position/orientation behaviour.
        transform.position = seat.transform.position;

        Vector3 forward = seat.transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        state = CustomerState.WaitingForOrder;

        // Start patience countdown
        patienceEndsAt = CurrentTime + patienceDuration;

        if (patienceMeter != null)
            patienceMeter.SetActive(true);
    }

    public void SetOrderVisualVisible(bool visible)
    {
        showOrderVisual = visible;

        if (orderVisualInstance != null)
            orderVisualInstance.SetActive(visible && IsWaiting);
    }

    private void SpawnOrderVisual()
    {
        if (desiredDish == null ||
            desiredDish.resultItem == null ||
            orderDisplayPoint == null)
        {
            return;
        }

        OrderVisual mapping = orderVisuals.Find(
            entry => entry != null &&
                     entry.item == desiredDish.resultItem);

        GameObject prefab = orderVisualPrefab != null
            ? orderVisualPrefab
            : mapping != null ? mapping.visualPrefab : null;

        if (prefab == null)
            return;

        orderVisualInstance = Instantiate(prefab, orderDisplayPoint, false);

        if (orderVisualPrefab == null && mapping != null)
        {
            Transform visual = orderVisualInstance.transform;
            visual.localPosition = mapping.localPosition;
            visual.localRotation = Quaternion.Euler(mapping.localRotation);
            visual.localScale = mapping.localScale;
        }

        orderVisualInstance.SetActive(false);
    }

    // ---------- Serving requests ----------

    public void RequestServe(FoodSO food,int slotIndex,int playerViewId)
    {
        if (food == null)
            return;

        if (!PhotonNetwork.InRoom)
        {
            bool success = RemoveLocalDish(slotIndex, food.Id);

            if (success)
                MarkFoodServed();

            SendLocalFeedback(
                playerViewId,
                success,
                desiredDish != null && desiredDish.resultItem == food);

            return;
        }

        photonView.RPC(
            nameof(RpcRequestServe),
            RpcTarget.MasterClient,
            food.Id,
            slotIndex,
            playerViewId);
    }

    [PunRPC]
    private void RpcRequestServe(
        string foodId,
        int slotIndex,
        int playerViewId,
        PhotonMessageInfo info)
    {
        if (!HasAuthority)
            return;

        PhotonView playerView = PhotonView.Find(playerViewId);

        // Ensure the requester owns the player they supplied.
        if (playerView == null ||
            playerView.OwnerActorNr != info.Sender.ActorNumber)
        {
            return;
        }

        FoodSO food = ItemDatabase.Get(foodId) as FoodSO;

        if (!IsWaiting || servingBusy)
        {
            SendFeedback(info.Sender, playerViewId, false, false);
            return;
        }

        if (Manager == null || !Manager.IsFinishedDish(food))
        {
            SendFeedback(info.Sender, playerViewId, false, false);
            return;
        }

        servingBusy = true;
        pendingActor = info.Sender.ActorNumber;
        pendingPlayerViewId = playerViewId;
        pendingFoodId = foodId;
        pendingToken = ++nextToken;

        photonView.RPC(
            nameof(RpcRemoveDish),
            info.Sender,
            pendingToken,
            slotIndex,
            foodId,
            playerViewId);
    }

    [PunRPC]
    private void RpcRemoveDish(
        int token,
        int slotIndex,
        string foodId,
        int playerViewId,
        PhotonMessageInfo info)
    {
        if (!info.Sender.IsMasterClient)
            return;

        PhotonView playerView = PhotonView.Find(playerViewId);

        if (playerView == null || !playerView.IsMine)
            return;

        if (!processedTransfers.TryGetValue(token, out bool success))
        {
            success = RemoveLocalDish(slotIndex, foodId);
            processedTransfers[token] = success;
        }

        photonView.RPC(
            nameof(RpcConfirmServe),
            RpcTarget.MasterClient,
            token,
            success);
    }

    private bool RemoveLocalDish(int slotIndex, string foodId)
    {
        if (!IsWaiting)
            return false;

        InventoryContainer inventory = InventoryContainer.Get("Player");

        if (inventory == null ||
            inventory.IsShared ||
            slotIndex < 0 ||
            slotIndex >= inventory.Items.Count)
        {
            return false;
        }

        ItemEntry entry = inventory.Items[slotIndex];

        if (entry == null ||
            entry.itemData == null ||
            entry.itemData.Id != foodId ||
            entry.amount <= 0)
        {
            return false;
        }

        return inventory.RemoveFromSlot(slotIndex, 1) == 1;
    }

    [PunRPC]
    private void RpcConfirmServe(
        int token,
        bool success,
        PhotonMessageInfo info)
    {
        if (!HasAuthority ||
            !servingBusy ||
            pendingToken != token ||
            pendingActor != info.Sender.ActorNumber)
        {
            return;
        }

        bool correct =
            desiredDish != null &&
            desiredDish.resultItem != null &&
            desiredDish.resultItem.Id == pendingFoodId;

        int playerViewId = pendingPlayerViewId;

        servingBusy = false;
        pendingActor = 0;
        pendingFoodId = "";

        if (success)
            MarkFoodServed();

        SendFeedback(info.Sender, playerViewId, success, correct);
    }

    private void SendFeedback(
        Player player,
        int playerViewId,
        bool success,
        bool correct)
    {
        photonView.RPC(
            nameof(RpcServeFeedback),
            player,
            playerViewId,
            success,
            correct);
    }

    [PunRPC]
    private void RpcServeFeedback(
        int playerViewId,
        bool success,
        bool correct,
        PhotonMessageInfo info)
    {
        if (!info.Sender.IsMasterClient)
            return;

        SendLocalFeedback(playerViewId, success, correct);
    }

    private void SendLocalFeedback(
        int playerViewId,
        bool success,
        bool correct)
    {
        PhotonView playerView = PhotonView.Find(playerViewId);

        if (playerView == null ||
            (PhotonNetwork.InRoom && !playerView.IsMine))
        {
            return;
        }

        CustomerInteractor interactor =
            playerView.GetComponent<CustomerInteractor>();

        if (interactor != null)
            interactor.ShowServeFeedback(success, correct);
    }

    public void MarkFoodServed()
    {
        if (!HasAuthority || !IsWaiting)
            return;

        state = CustomerState.Eating;
        leaveAt = CurrentTime + leaveDelayAfterEating;
        SetOrderVisualVisible(false);
    }

    public void Leave()
    {
        if (!HasAuthority || state == CustomerState.Done)
            return;

        state = CustomerState.Done;

        if (seat != null)
            seat.SetOccupied(false);

        if (Manager != null)
            Manager.OnCustomerFinished(this);

        if (PhotonNetwork.InRoom)
            PhotonNetwork.Destroy(gameObject);
        else
            Destroy(gameObject);
    }

    // Movement is synchronized separately by PhotonTransformViewClassic.
    public void OnPhotonSerializeView(
        PhotonStream stream,
        PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext((int)state);
            stream.SendNext(leaveAt);
            stream.SendNext(servingBusy);
            stream.SendNext(patienceEndsAt);
        }
        else
        {
            state = (CustomerState)(int)stream.ReceiveNext();
            leaveAt = (double)stream.ReceiveNext();
            servingBusy = (bool)stream.ReceiveNext();
            patienceEndsAt = (double)stream.ReceiveNext();
        }
    }

    private void OnDestroy()
    {
        if (seat != null)
            seat.SetOccupied(false);

        if (orderVisualInstance != null)
            Destroy(orderVisualInstance);
    }

    private void UpdatePatienceMeter()
    {
        if (patienceMeter == null)
            return;

        bool waiting = IsWaiting;

        if (patienceMeter.activeSelf != waiting)
            patienceMeter.SetActive(waiting);

        if (!waiting)
            return;

        float remaining = Mathf.Clamp01(
            (float)((patienceEndsAt - CurrentTime) / patienceDuration)
        );

        // Shrink the meter horizontally.
        Vector3 scale = patienceMeterOriginalScale;
        scale.x *= remaining;

        patienceMeter.transform.localScale = scale;

        // Change color based on remaining percentage.
        if (patienceImage != null)
        {
            if (remaining <= criticalThreshold)
                patienceImage.color = criticalColor;
            else if (remaining <= warningThreshold)
                patienceImage.color = warningColor;
            else
                patienceImage.color = normalColor;
        }
    }
}