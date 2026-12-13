using Photon.Pun;
using UnityEngine;

/// <summary>
/// Put on a scene object in Gameplay. Reads the room's shared seed and starts the map generation,
/// so every player gets the same rooms and the same scattered items.
/// Untick "Generate On Start" on the generator when you use this.
/// </summary>
public class NetworkedMapStarter : MonoBehaviour
{
    [SerializeField] private ModularProceduralMapGenerator generator;
    [SerializeField] private MapObjectSpawner objectSpawner;
    [SerializeField] private int offlineSeed = 12345;

    private void Start()
    {
        int seed = offlineSeed;

        if (PhotonNetwork.InRoom &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("seed", out object value))
        {
            seed = (int)value;
        }

        if (objectSpawner != null)
            objectSpawner.SetSeed(seed + 1);

        generator.GenerateWithSeed(seed);
    }
}
