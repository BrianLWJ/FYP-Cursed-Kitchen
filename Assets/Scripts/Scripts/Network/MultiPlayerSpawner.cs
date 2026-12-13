
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class MultiPlayerSpawner : MonoBehaviour
{
    [SerializeField] private ModularProceduralMapGenerator generator;
    [SerializeField] private string playerPrefabName = "Player";
    [SerializeField] private float spawnHeight = 1f;
    [SerializeField] private float spread = 1.5f;

    private bool spawned;

    private void OnEnable()
    {
        if (generator != null)
            generator.MapGenerated += OnMapGenerated;
    }

    private void OnDisable()
    {
        if (generator != null)
            generator.MapGenerated -= OnMapGenerated;
    }

    private void OnMapGenerated(
        IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        if (spawned)
            return;

        spawned = true;

        // CHECK EXISTING PERSISTENT PLAYER
        CustomizationInteractor existingPlayer =
            CustomizationInteractor.LocalPlayer;

        if (existingPlayer != null)
        {
            Debug.Log("[Spawner] Existing player found. Moving to start room.");

            Transform playerTransform = existingPlayer.transform;

            foreach (var room in rooms)
            {
                if (!room.isStart)
                    continue;

                Vector3 position = new Vector3(
                    room.bounds.center.x,
                    room.bounds.min.y + spawnHeight,
                    room.bounds.center.z
                );

                int actor = PhotonNetwork.LocalPlayer.ActorNumber;
                float angle = actor * 1.5708f;

                position += new Vector3(
                    Mathf.Cos(angle),
                    0f,
                    Mathf.Sin(angle)
                ) * spread;

                playerTransform.position = position;
                playerTransform.rotation = Quaternion.identity;

                return;
            }

            Debug.LogWarning("[Spawner] Start room not found!");
            return;
        }

        // FIND START ROOM
        bool foundStartRoom = false;
        Vector3 spawnPosition = transform.position;

        foreach (var room in rooms)
        {
            if (!room.isStart)
                continue;

            spawnPosition = new Vector3(
                room.bounds.center.x,
                room.bounds.min.y + spawnHeight,
                room.bounds.center.z
            );

            foundStartRoom = true;
            break;
        }

        if (!foundStartRoom)
        {
            Debug.LogWarning("[Spawner] Start room not found!");
            return;
        }

        // SPREAD PLAYERS
        int playerActor = PhotonNetwork.LocalPlayer.ActorNumber;
        float playerAngle = playerActor * 1.5708f;

        spawnPosition += new Vector3(
            Mathf.Cos(playerAngle),
            0f,
            Mathf.Sin(playerAngle)
        ) * spread;

        // SPAWN PLAYER
        GameObject player = PhotonNetwork.Instantiate(
            playerPrefabName,
            spawnPosition,
            Quaternion.identity
        );

        PlayerMovement movement =
            player.GetComponent<PlayerMovement>();

        if (movement != null && movement.Mark != null)
            movement.Mark.SetActive(true);
    }
}
