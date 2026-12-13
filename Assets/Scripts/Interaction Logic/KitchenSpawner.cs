using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class KitchenSpawner : MonoBehaviour
{
    [Header("Player Prefab")]
    [SerializeField] private string playerPrefabName = "Player";

    [Header("Spawn Points")]
    [SerializeField]
    private List<Transform> spawnPoints = new List<Transform>();

    private bool spawned;

    private void Start()
    {
        SpawnOrMoveLocalPlayer();
    }

    private void SpawnOrMoveLocalPlayer()
    {
        if (spawned)
            return;

        spawned = true;

        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning("[KitchenSpawner] Player is not in a Photon room.");
            return;
        }

        // Only handle the LOCAL player's object on this client.
        // Remote players are spawned on their own machines and synced via Photon.
        CustomizationInteractor existingLocal =
            CustomizationInteractor.LocalPlayer;

        if (existingLocal != null &&
            existingLocal.TryGetComponent(out PhotonView existingView) &&
            existingView.IsMine)
        {
            Debug.Log("[KitchenSpawner] Existing local player found. Moving to kitchen.");
            MovePlayer(existingLocal.gameObject);
            return;
        }

        // No persistent local player: spawn a new one for this client.
        if (spawnPoints == null || spawnPoints.Count == 0)
        {
            Debug.LogError("[KitchenSpawner] No spawn points assigned!");
            return;
        }

        int actorNumber = PhotonNetwork.LocalPlayer.ActorNumber;
        int index = (actorNumber - 1) % spawnPoints.Count;

        Transform spawn = spawnPoints[index];

        if (spawn == null)
        {
            Debug.LogError("[KitchenSpawner] Selected spawn point is missing!");
            return;
        }

        GameObject player = PhotonNetwork.Instantiate(
            playerPrefabName,
            spawn.position,
            spawn.rotation);

        if (player == null)
        {
            Debug.LogError("[KitchenSpawner] Player spawn failed!");
            return;
        }

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null && movement.Mark != null)
            movement.Mark.SetActive(true);

        Debug.Log("[KitchenSpawner] New local player spawned.");
    }

    private void MovePlayer(GameObject player)
    {
        if (spawnPoints == null || spawnPoints.Count == 0)
        {
            Debug.LogError("[KitchenSpawner] No spawn points assigned!");
            return;
        }

        int actorNumber = PhotonNetwork.LocalPlayer.ActorNumber;
        int index = (actorNumber - 1) % spawnPoints.Count;

        Transform spawn = spawnPoints[index];

        if (spawn == null)
        {
            Debug.LogError("[KitchenSpawner] Spawn point is missing!");
            return;
        }

        player.transform.SetPositionAndRotation(
            spawn.position,
            spawn.rotation);

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null && movement.Mark != null)
            movement.Mark.SetActive(true);

        Debug.Log("[KitchenSpawner] Existing local player moved to kitchen.");
    }
}
