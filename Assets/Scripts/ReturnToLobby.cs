using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Put this on an object in the Dead (lose) scene and assign the button.
/// Clicking the button leaves the Photon room (if in one) and loads the lobby scene.
/// You can also hook ReturnToLobbyNow() to any Button's OnClick in the Inspector instead.
/// </summary>
public class ReturnToLobby : MonoBehaviourPunCallbacks
{
    [Header("UI")]
    [Tooltip("Optional: the button is wired automatically. Leave empty if you use the Button's OnClick instead.")]
    [SerializeField] private Button returnButton;

    [Header("Scene")]
    [Tooltip("Must be in File > Build Settings.")]
    [SerializeField] private string lobbySceneName = "Lobby";

    [Tooltip("If leaving the room takes longer than this, load the lobby anyway.")]
    [SerializeField, Min(1f)] private float leaveRoomTimeout = 5f;

    [Header("Cursor")]
    [Tooltip("Shows the mouse cursor so the button can be clicked.")]
    [SerializeField] private bool unlockCursor = true;

    private bool leaving;

    private void Start()
    {
        Time.timeScale = 1f;

        if (unlockCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public override void OnEnable()
    {
        base.OnEnable();

        if (returnButton != null)
            returnButton.onClick.AddListener(ReturnToLobbyNow);
    }

    public override void OnDisable()
    {
        base.OnDisable();

        if (returnButton != null)
            returnButton.onClick.RemoveListener(ReturnToLobbyNow);
    }

    /// <summary>Call this from the button.</summary>
    public void ReturnToLobbyNow()
    {
        if (leaving)
            return;

        leaving = true;

        if (returnButton != null)
            returnButton.interactable = false;

        if (string.IsNullOrEmpty(lobbySceneName) ||
            !Application.CanStreamedLevelBeLoaded(lobbySceneName))
        {
            Debug.LogError(
                $"[ReturnToLobby] The scene '{lobbySceneName}' cannot be loaded. Add it in " +
                "File > Build Settings and check the spelling.", this);

            leaving = false;

            if (returnButton != null)
                returnButton.interactable = true;

            return;
        }

        // We load the lobby ourselves after leaving, so the room must not drag us along.
        PhotonNetwork.AutomaticallySyncScene = false;

        if (PhotonNetwork.InRoom)
        {
            Debug.Log("[ReturnToLobby] Leaving the room...");

            // false = leave for good, don't stay in the room as an inactive player.
            PhotonNetwork.LeaveRoom(false);

            // OnLeftRoom loads the lobby; this is the safety net.
            StartCoroutine(LoadAfterTimeout());
            return;
        }

        LoadLobby();
    }

    // The normal path: Photon tells us the room was left.
    public override void OnLeftRoom()
    {
        if (!leaving)
            return;

        LoadLobby();
    }

    // Safety net in case OnLeftRoom never arrives.
    private IEnumerator LoadAfterTimeout()
    {
        yield return new WaitForSecondsRealtime(leaveRoomTimeout);

        if (leaving)
        {
            Debug.LogWarning("[ReturnToLobby] Leaving the room took too long. Loading the lobby anyway.", this);
            LoadLobby();
        }
    }

    private void LoadLobby()
    {
        if (!leaving)
            return;

        leaving = false;

        Debug.Log($"[ReturnToLobby] Loading '{lobbySceneName}'.");

        SceneManager.LoadScene(lobbySceneName);
    }
}