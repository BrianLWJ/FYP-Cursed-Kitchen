using UnityEngine;

using TMPro;

using Photon.Pun;
using Photon.Realtime;

/// <summary>Replaces your CreateAndJoin. Same fields, plus a room size and a shared map seed.</summary>
public class CreateAndJoin : MonoBehaviourPunCallbacks
{
    public TMP_InputField createInput;
    public TMP_InputField joinInput;

    [SerializeField, Min(1)] private int maxPlayers = 4;
    [SerializeField] private string gameplaySceneName = "Gameplay";

    public void CreateRoom()
    {
        RoomOptions options = new RoomOptions
        {
            MaxPlayers = (byte)maxPlayers,
            IsVisible = true,
            IsOpen = true,

            // Every player generates the same map from this seed.
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { "seed", Random.Range(1, int.MaxValue) }
            }
        };

        PhotonNetwork.CreateRoom(createInput.text, options);
    }

    public void JoinRoom()
    {
        PhotonNetwork.JoinRoom(joinInput.text);
    }

    public void JoinRoomInList(string RoomName)
    {
        PhotonNetwork.JoinRoom(RoomName);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log("Joined room: " + PhotonNetwork.CurrentRoom.Name);

        // The master loads the level and everyone else follows.
        PhotonNetwork.AutomaticallySyncScene = true;

        if (PhotonNetwork.IsMasterClient)
            PhotonNetwork.LoadLevel(gameplaySceneName);
    }
}
