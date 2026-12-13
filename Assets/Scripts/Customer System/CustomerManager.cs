using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class CustomerManager : MonoBehaviour
{
    public static CustomerManager Instance { get; private set; }

    [Header("Customer Prefabs")]
    [SerializeField] private List<CustomerController> customerPrefabs = new();

    // NEW: link to the scene controller that can load Horror
    [Header("Scene Flow")]
    [SerializeField] private CookingSceneController cookingSceneController;

    [Header("Spawning")]
    [SerializeField, Min(0)] private int totalCustomers = 10;
    [SerializeField, Min(1)] private int maxConcurrentCustomers = 3;
    [SerializeField, Min(0f)] private float initialSpawnDelay = 2f;
    [SerializeField, Min(0.1f)] private float respawnDelay = 1.5f;
    [SerializeField] private Transform spawnPoint;

    [Header("Seats & Dishes")]
    [Tooltip("Leave empty to discover seats automatically.")]
    [SerializeField] private List<CustomerSeat> seats = new();

    [SerializeField] private List<RecipeSO> possibleDishes = new();

    private readonly List<CustomerController> activeCustomers = new();
    private readonly HashSet<CustomerController> spawnedOncePrefabs = new();

    private int customersSpawned;
    private int customersServedOrLeft;
    private float nextSpawnTime;

    private bool HasAuthority =>
        !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    private void Awake()
    {
        Instance = this;

        if (seats.Count == 0)
        {
            seats.AddRange(FindObjectsByType<CustomerSeat>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None));
        }

        seats.RemoveAll(seat => seat == null);

        // FindObjects ordering is not guaranteed across clients.
        // Build the same seat ordering from the saved scene hierarchy.
        seats.Sort((a, b) => string.CompareOrdinal(
            GetHierarchyKey(a.transform),
            GetHierarchyKey(b.transform)));
    }

    private void Start()
    {
        nextSpawnTime = Time.time + initialSpawnDelay;
    }

    private void Update()
    {
        if (!HasAuthority ||
            customersSpawned >= totalCustomers ||
            Time.time < nextSpawnTime)
        {
            return;
        }

        if (activeCustomers.Count >= maxConcurrentCustomers)
            return;

        if (GetFreeSeats().Count == 0)
            return;

        // One spawn attempt per interval, never an entire batch.
        nextSpawnTime = Time.time + respawnDelay;
        SpawnOneCustomer();
    }

    private void SpawnOneCustomer()
    {
        List<CustomerSeat> freeSeats = GetFreeSeats();
        CustomerController prefab = GetRandomCustomerPrefab();

        if (freeSeats.Count == 0 || prefab == null)
            return;

        RecipeSO dish = GetRandomDish();

        if (prefab.FixedOrder == null && dish == null)
        {
            Debug.LogWarning(
                "CustomerManager: assign a recipe with a Result Item.",
                this);
            return;
        }

        CustomerSeat seat = freeSeats[Random.Range(0, freeSeats.Count)];
        int seatIndex = seats.IndexOf(seat);
        int dishIndex = possibleDishes.IndexOf(dish);

        Vector3 position = spawnPoint != null
            ? spawnPoint.position
            : seat.transform.position;

        Quaternion rotation = spawnPoint != null
            ? spawnPoint.rotation
            : Quaternion.identity;

        // Reserve immediately so another spawn cannot select this seat.
        seat.SetOccupied(true);

        CustomerController customer;

        if (PhotonNetwork.InRoom)
        {
            GameObject instance = PhotonNetwork.InstantiateRoomObject(
                prefab.name,
                position,
                rotation,
                0,
                new object[] { seatIndex, dishIndex });

            customer = instance.GetComponent<CustomerController>();
        }
        else
        {
            customer = Instantiate(prefab, position, rotation);
            customer.Manager = this;
            customer.Initialize(seat, dish);
        }

        activeCustomers.Add(customer);
        customersSpawned++;

        if (prefab.SpawnOnlyOncePerSession)
            spawnedOncePrefabs.Add(prefab);

        Debug.Log(
            $"Customers spawned: {customersSpawned}/{totalCustomers}. " +
            $"Active: {activeCustomers.Count}/{maxConcurrentCustomers}",
            this);
    }

    private List<CustomerSeat> GetFreeSeats()
    {
        List<CustomerSeat> freeSeats = new();

        foreach (CustomerSeat seat in seats)
        {
            if (seat != null && !seat.IsOccupied)
                freeSeats.Add(seat);
        }

        return freeSeats;
    }

    private CustomerController GetRandomCustomerPrefab()
    {
        List<CustomerController> available = new();

        foreach (CustomerController prefab in customerPrefabs)
        {
            if (prefab == null)
                continue;

            if (prefab.SpawnOnlyOncePerSession &&
                spawnedOncePrefabs.Contains(prefab))
            {
                continue;
            }

            available.Add(prefab);
        }

        if (available.Count == 0)
        {
            Debug.LogWarning(
                "CustomerManager: no eligible customer prefabs remain.",
                this);
            return null;
        }

        return available[Random.Range(0, available.Count)];
    }

    private RecipeSO GetRandomDish()
    {
        List<RecipeSO> available = new();

        foreach (RecipeSO dish in possibleDishes)
        {
            if (dish != null && dish.resultItem != null)
                available.Add(dish);
        }

        return available.Count > 0
            ? available[Random.Range(0, available.Count)]
            : null;
    }

    public CustomerSeat GetSeat(int index)
    {
        return index >= 0 && index < seats.Count
            ? seats[index]
            : null;
    }

    public RecipeSO GetDish(int index)
    {
        return index >= 0 && index < possibleDishes.Count
            ? possibleDishes[index]
            : null;
    }

    // Master-side validation: only configured finished dishes are accepted.
    public bool IsFinishedDish(FoodSO food)
    {
        if (food == null)
            return false;

        foreach (RecipeSO dish in possibleDishes)
        {
            if (dish != null && dish.resultItem == food)
                return true;
        }

        foreach (CustomerController prefab in customerPrefabs)
        {
            if (prefab != null &&
                prefab.FixedOrder != null &&
                prefab.FixedOrder.resultItem == food)
            {
                return true;
            }
        }

        return false;
    }

    public void OnCustomerFinished(CustomerController customer)
    {
        if (!HasAuthority || !activeCustomers.Remove(customer))
            return;

        customersServedOrLeft++;

        // Start a replacement delay only if no later delay is already pending.
        nextSpawnTime = Mathf.Max(
            nextSpawnTime,
            Time.time + respawnDelay);

        Debug.Log(
            $"Customers finished: {customersServedOrLeft}/{totalCustomers}",
            this);

        if (customersSpawned >= totalCustomers &&
            activeCustomers.Count == 0)
        {
            Debug.Log(
                "All customers served. Session complete.",
                this);
            // Only the authority (master) should trigger the horror transition.
            if (HasAuthority)
            {
                if (cookingSceneController != null)
                {
                    cookingSceneController.RequestTransitionToHorror();
                }
                else
                {
                    // Fallback: find one in the scene if not assigned.
                    var controller = FindObjectOfType<CookingSceneController>();
                    if (controller != null)
                        controller.RequestTransitionToHorror();
                }
            }
        }
    }
    private static string GetHierarchyKey(Transform target)
    {
        string key = "";
        while (target != null)
        {
            key = target.GetSiblingIndex().ToString("D5") + "/" + key;
            target = target.parent;
        }
        return key;
    }
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}