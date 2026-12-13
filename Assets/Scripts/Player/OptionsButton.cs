using UnityEngine;

public class OptionsMenuButtons : MonoBehaviour
{
    public void BackToLobby()
    {
        if (PhotonSceneExitHandler.Instance != null)
            PhotonSceneExitHandler.Instance.LeaveRoomAndLoad("Lobby");
        else
            Debug.LogWarning("PhotonSceneExitHandler is missing.");
    }

    public void BackToMainMenu()
    {
        if (PhotonSceneExitHandler.Instance != null)
            PhotonSceneExitHandler.Instance.LeaveRoomAndLoad("MainMenu");
        else
            Debug.LogWarning("PhotonSceneExitHandler is missing.");
    }
}
