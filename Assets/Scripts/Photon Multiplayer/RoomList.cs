using System.Collections;
using System.Collections.Generic;

using UnityEngine;

using Photon.Pun;
using Photon.Realtime;

public class RoomList : MonoBehaviourPunCallbacks
{
    public GameObject RoomPrefab;
    public GameObject Content;
    public void Awake()
    {
        RefreshRoomList();
    }
    //public override void OnRoomListUpdate(List<RoomInfo> roomList)
    //{
    //    // Clear current UI room entries
    //    foreach (Transform child in Content.transform)
    //    {
    //        Destroy(child.gameObject);
    //    }

    //    for (int i = 0; i < roomList.Count; i++)
    //    {
    //        GameObject RoomObj = Instantiate(RoomPrefab, Vector3.zero, Quaternion.identity, Content.transform);
    //        RoomObj.GetComponent<Room>().RoomName.text = roomList[i].Name;
    //    }
    //}

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        foreach (RoomInfo room in roomList)
        {
            if (room.RemovedFromList)
            {
                // Remove unavailable room
                foreach (Transform child in Content.transform)
                {
                    Room roomScript = child.GetComponent<Room>();

                    if (roomScript != null &&
                        roomScript.RoomName.text == room.Name)
                    {
                        Destroy(child.gameObject);
                    }
                }
            }
            else
            {
                // Check if room already exists
                bool roomExists = false;

                foreach (Transform child in Content.transform)
                {
                    Room roomScript = child.GetComponent<Room>();

                    if (roomScript != null &&
                        roomScript.RoomName.text == room.Name)
                    {
                        roomExists = true;
                        break;
                    }
                }

                // Add room only if it doesn't exist
                if (!roomExists)
                {
                    GameObject RoomObj = Instantiate(
                        RoomPrefab,
                        Vector3.zero,
                        Quaternion.identity,
                        Content.transform
                    );

                    RoomObj.GetComponent<Room>().RoomName.text = room.Name;
                }
            }
        }
    }

    public void RefreshRoomList()
    {
        if (!PhotonNetwork.InLobby)
        {
            PhotonNetwork.JoinLobby();  // Join the lobby to trigger a room list update
        }
        else
        {
            // If already in the lobby, you can leave and rejoin it to refresh the list
            PhotonNetwork.LeaveLobby();
            PhotonNetwork.JoinLobby();
        }
    }
    /*
    3. Check for Room List Updates on P2’s Side:
You can ensure that P2's UI is listening for updates from Photon’s room list,
and if no room is found, you can trigger a manual refresh or display a "waiting" UI message.
The OnRoomListUpdate() method should be continuously updating the UI when rooms
are added/removed. Ensure that it's implemented properly to handle scenarios where
no rooms are available initially, and then updates when a room is created.

4. Room Creation Feedback:
If you want to make the experience smoother, consider adding room creation
feedback or a waiting state for P2 while they are waiting for the room list
to update. If P2 can’t see the room immediately, this would help improve the
user experience by showing them that the room is being created and they just
need to wait for it to appear.
    */

}
