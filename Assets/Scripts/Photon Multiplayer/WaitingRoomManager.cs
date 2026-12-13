
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

public class WaitingRoomManager : MonoBehaviourPunCallbacks
{
    private bool showMasterMessage = false;
    private float messageTimer = 0f;
    private bool isStarting = false;

    public void StartCooking()
    {
        // Only Master Client can start
        if (!PhotonNetwork.IsMasterClient)
        {
            showMasterMessage = true;
            messageTimer = 2f;
            return;
        }

        if (!PhotonNetwork.InRoom || isStarting)
            return;

        isStarting = true;

        Debug.Log("Master Client is starting Cooking...");

        // Hide room from lobby and prevent new players joining
        PhotonNetwork.CurrentRoom.IsVisible = false;
        PhotonNetwork.CurrentRoom.IsOpen = false;

        // Enable synchronized scene loading
        PhotonNetwork.AutomaticallySyncScene = true;

        // Load Cooking scene for everyone
        PhotonNetwork.LoadLevel("Cooking");
    }

    void Update()
    {
        if (showMasterMessage)
        {
            messageTimer -= Time.deltaTime;

            if (messageTimer <= 0)
                showMasterMessage = false;
        }
    }

    void OnGUI()
    {
        if (showMasterMessage)
        {
            GUIStyle boxStyle = new GUIStyle(GUI.skin.box);

            boxStyle.fontSize = 20;
            boxStyle.fontStyle = FontStyle.Bold;
            boxStyle.alignment = TextAnchor.MiddleCenter;
            boxStyle.normal.textColor = Color.white;

            float width = 400;
            float height = 80;

            float x = (Screen.width - width) / 2;
            float y = (Screen.height - height) / 2;

            GUI.Box(
                new Rect(x, y, width, height),
                "Only the Master Client can start cooking!",
                boxStyle
            );
        }
    }
}
