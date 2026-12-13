
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

public enum CarriedOnDeath
{
    LoseEverything,
    DropAtBody
}

/// <summary>
/// Handles inventory loss and item drops when a player dies.
/// Does NOT manage lives, team wipes, or scene transitions.
/// LocationRun owns those responsibilities.
/// Lives in the Gameplay scene, one per client.
/// </summary>
public class DeathLossSystem : MonoBehaviourPunCallbacks
{
    [System.Serializable]
    public class TestItem
    {
        public ItemData item;
        [Min(1)] public int amount = 1;
    }

    [Header("Containers")]
    [SerializeField] private InventoryLink carried = new InventoryLink("Player");

    [Header("When YOU die")]
    [Tooltip("DropAtBody: items spawn as pickups where you died.")]
    [SerializeField] private CarriedOnDeath carriedOnDeath =
        CarriedOnDeath.DropAtBody;

    [Header("Death burst")]
    [SerializeField] private bool burstIndividualItems = true;

    [SerializeField, Min(1)]
    private int maxIndividualDrops = 60;

    [SerializeField, Min(0f)]
    private float burstHeight = 1f;

    [SerializeField, Min(0f)]
    private float burstSpawnRadius = 0.6f;

    [SerializeField]
    private Vector2 burstSpeed = new Vector2(2.5f, 6f);

    [SerializeField]
    private Vector2 burstUpwardSpeed = new Vector2(2f, 5f);

    [Header("Plain drop")]
    [SerializeField, Min(0f)]
    private float scatterRadius = 1f;

    [SerializeField]
    private LayerMask groundMask = ~0;

    [SerializeField, Min(0f)]
    private float dropHeight = 0.4f;

    [Header("TEST (Editor and Development builds only)")]
    [SerializeField] private bool enableTestKeys = true;

    [SerializeField] private Key giveTestItemsKey = Key.J;
    [SerializeField] private Key killSelfKey = Key.K;
    [SerializeField] private Key killEveryoneKey = Key.L;

    [SerializeField]
    private List<TestItem> testItems = new List<TestItem>();

    [Header("Debug")]
    [SerializeField] private bool verbose = true;

    // ---------------- LIFECYCLE ----------------

    public override void OnEnable()
    {
        base.OnEnable();

        PlayerLife.AnyPlayerDied += OnPlayerDied;
    }

    public override void OnDisable()
    {
        base.OnDisable();

        PlayerLife.AnyPlayerDied -= OnPlayerDied;
    }

    private void Update()
    {
        HandleTestKeys();
    }

    // ---------------- TEST KEYS ----------------

    private void HandleTestKeys()
    {
        if (!enableTestKeys ||
            !(Application.isEditor || Debug.isDebugBuild))
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard[giveTestItemsKey].wasPressedThisFrame)
            GiveTestItems();

        if (keyboard[killSelfKey].wasPressedThisFrame)
            KillLocalPlayer();

        if (keyboard[killEveryoneKey].wasPressedThisFrame)
            KillEveryone();
    }

    // ---------------- PLAYER DEATH ----------------

    private void OnPlayerDied(PlayerLife player, string cause)
    {
        Log(player.PlayerName + " died (" + cause +
            "). Local: " + player.IsLocal);

        // Only handle the local player's inventory.
        if (!player.IsLocal)
            return;

        InventoryContainer inventory = carried.Value;

        if (inventory == null)
        {
            Debug.LogError(
                "[DeathLoss] No Player inventory container found. " +
                "Check the InventoryLink ID.", this);

            return;
        }

        Log("Backpack at death: " +
            inventory.TotalItems + " item(s). Mode: " +
            carriedOnDeath);

        if (carriedOnDeath == CarriedOnDeath.DropAtBody)
        {
            DropAll(inventory, player.transform);
        }
        else
        {
            Log("Carried items will be lost.");
        }

        inventory.Clear();
    }

    // ---------------- DROP INVENTORY ----------------

    private void DropAll(
        InventoryContainer inventory,
        Transform body)
    {
        List<(ItemData item, int amount)> snapshot =
            new List<(ItemData, int)>();

        foreach (ItemEntry entry in inventory.Items)
        {
            if (entry.itemData != null && entry.amount > 0)
            {
                snapshot.Add((entry.itemData, entry.amount));
            }
        }

        if (snapshot.Count == 0)
        {
            Log("Nothing to drop. Backpack is empty.");
            return;
        }

        if (PhotonNetwork.InRoom && !NetworkItems.IsOnline)
        {
            Debug.LogWarning(
                "[DeathLoss] NetworkItems is missing. " +
                "Other players may not see dropped items.", this);
        }

        int objectsSpawned = 0;
        int itemsDropped = 0;
        int singleCount = 0;

        foreach ((ItemData item, int amount) in snapshot)
        {
            if (item.worldPrefab == null)
            {
                Debug.LogError(
                    "[DeathLoss] " + item.displayName +
                    " has no World Prefab.", this);

                continue;
            }

            int remaining = amount;

            if (burstIndividualItems)
            {
                while (remaining > 0 &&
                       singleCount < maxIndividualDrops)
                {
                    GetBurst(
                        body,
                        out Vector3 position,
                        out Vector3 velocity);

                    if (TryDrop(item, 1, position, velocity))
                    {
                        objectsSpawned++;
                        itemsDropped++;
                        singleCount++;
                    }

                    remaining--;
                }

                // Remaining items are dropped as one stack.
                if (remaining > 0)
                {
                    GetBurst(
                        body,
                        out Vector3 position,
                        out Vector3 velocity);

                    if (TryDrop(
                        item,
                        remaining,
                        position,
                        velocity))
                    {
                        objectsSpawned++;
                        itemsDropped += remaining;
                    }
                }
            }
            else
            {
                if (TryDrop(
                    item,
                    amount,
                    GetDropPoint(body),
                    Vector3.zero))
                {
                    objectsSpawned++;
                    itemsDropped += amount;
                }
            }
        }

        Log("Dropped " + itemsDropped +
            " item(s) as " + objectsSpawned +
            " object(s)." );
    }

    private bool TryDrop(
        ItemData item,
        int amount,
        Vector3 position,
        Vector3 velocity)
    {
        try
        {
            NetworkItems.Drop(
                item,
                amount,
                position,
                velocity);

            return true;
        }
        catch (System.Exception exception)
        {
            Debug.LogError(
                "[DeathLoss] Dropping " +
                item.displayName + " failed: " + exception,
                this);

            return false;
        }
    }

    // ---------------- BURST POSITION ----------------

    private void GetBurst(
        Transform body,
        out Vector3 position,
        out Vector3 velocity)
    {
        Vector2 circle = Random.insideUnitCircle;

        if (circle.sqrMagnitude < 0.0001f)
            circle = Vector2.right;

        Vector3 flat =
            new Vector3(circle.x, 0f, circle.y).normalized;

        Vector3 origin =
            body.position + Vector3.up * burstHeight;

        position = origin + flat * burstSpawnRadius;

        float distance = burstSpawnRadius + 0.2f;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            flat,
            distance,
            groundMask,
            QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(body))
                continue;

            if (hit.distance < nearest)
                nearest = hit.distance;
        }

        if (nearest < float.MaxValue)
        {
            position = origin +
                flat * Mathf.Max(0f, nearest - 0.15f);
        }

        float sideways =
            Random.Range(burstSpeed.x, burstSpeed.y);

        float upwards =
            Random.Range(
                burstUpwardSpeed.x,
                burstUpwardSpeed.y);

        velocity =
            flat * sideways + Vector3.up * upwards;
    }

    // ---------------- PLAIN DROP POSITION ----------------

    private Vector3 GetDropPoint(Transform body)
    {
        Vector2 offset =
            Random.insideUnitCircle * scatterRadius;

        Vector3 point = body.position +
            new Vector3(offset.x, 0f, offset.y);

        RaycastHit[] hits = Physics.RaycastAll(
            point + Vector3.up * 2f,
            Vector3.down,
            6f,
            groundMask,
            QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;

        Vector3 floor = default;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(body))
                continue;

            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                floor = hit.point;
                found = true;
            }
        }

        return found
            ? floor + Vector3.up * dropHeight
            : body.position +
              new Vector3(
                  offset.x,
                  dropHeight + 0.5f,
                  offset.y);
    }

    // ---------------- SPECTATOR FALLBACK ----------------

    /// <summary>
    /// Called by SpectatorCamera when nobody is left alive.
    /// LocationRun handles the actual team wipe.
    /// </summary>
    public void RequestTeamWipeFallback()
    {
        Log("Spectator camera reports nobody is alive.");

        PlayerLife.NotifyTeamWipeLocally();
    }

    // ---------------- TEST HELPERS ----------------

    [ContextMenu("TEST: Give test items")]
    private void GiveTestItems()
    {
        InventoryContainer inventory = carried.Value;

        if (inventory == null)
        {
            Debug.LogWarning(
                "[DeathLoss] No Player inventory found.", this);

            return;
        }

        if (testItems.Count == 0)
        {
            Debug.LogWarning(
                "[DeathLoss] Fill the Test Items list first.", this);

            return;
        }

        foreach (TestItem test in testItems)
        {
            if (test == null || test.item == null)
                continue;

            int leftover =
                inventory.Add(test.item, test.amount);

            Log("TEST: Gave " +
                (test.amount - leftover) +
                "x " + test.item.displayName);
        }
    }

    [ContextMenu("TEST: Kill me")]
    private void KillLocalPlayer()
    {
        foreach (PlayerLife player in
                 new List<PlayerLife>(PlayerLife.Players))
        {
            if (player == null ||
                !player.IsLocal ||
                player.IsDead)
                continue;

            Log("TEST: Killing local player.");

            player.Kill("TEST");

            return;
        }

        Debug.LogWarning(
            "[DeathLoss] No living local player found.", this);
    }

    [ContextMenu("TEST: Kill everyone")]
    private void KillEveryone()
    {
        Log("TEST: Killing everyone.");

        foreach (PlayerLife player in
                 new List<PlayerLife>(PlayerLife.Players))
        {
            if (player != null && !player.IsDead)
                player.Kill("TEST");
        }
    }

    [ContextMenu("TEST: Drop my items now")]
    private void DropWithoutDying()
    {
        InventoryContainer inventory = carried.Value;

        if (inventory == null)
            return;

        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player == null || !player.IsLocal)
                continue;

            DropAll(inventory, player.transform);
            inventory.Clear();

            return;
        }
    }

    // ---------------- DEBUG ----------------

    private void Log(string message)
    {
        if (verbose)
        {
            Debug.Log("[DeathLoss] " + message, this);
        }
    }
}
