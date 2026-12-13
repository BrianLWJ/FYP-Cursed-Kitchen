using UnityEngine;
using UnityEngine.UI;

using TMPro;

using Photon.Pun;
using Photon.Realtime;

public class Room : MonoBehaviour
{   
    public GameObject CreateAndJoin;
    public TextMeshProUGUI RoomName;
    
    void Start()
    {
        CreateAndJoin = GameObject.Find("CreateAndJoin");
    }

    public void JoinRoom()
    {
        CreateAndJoin.GetComponent<CreateAndJoin>().JoinRoomInList(RoomName.text);
    }
}
