using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PhotonSceneExitHandler : MonoBehaviourPunCallbacks
{
    public static PhotonSceneExitHandler Instance { get; private set; }

    private string pendingScene;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void LeaveRoomAndLoad(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return;

        pendingScene = sceneName;

        if (PhotonNetwork.InRoom)
            PhotonNetwork.LeaveRoom();
        else
            LoadPendingScene();
    }

    public override void OnLeftRoom()
    {
        LoadPendingScene();
    }

    private void LoadPendingScene()
    {
        if (string.IsNullOrEmpty(pendingScene))
            return;

        string sceneToLoad = pendingScene;
        pendingScene = null;

        SceneManager.LoadScene(sceneToLoad);
    }
}
