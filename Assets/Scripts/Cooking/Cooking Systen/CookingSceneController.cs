
using System.Collections;
using UnityEngine;
using Photon.Pun;

public class CookingSceneController : MonoBehaviourPunCallbacks
{
    [Header("Scene Names")]
    [SerializeField] private string horrorSceneName = "Horror";

    [Header("Cooking Spawn")]
    [SerializeField] private Transform[] cookingSpawnPoints;

    [Header("Transition Timing")]
    [SerializeField, Min(0f)]
    private float delayBeforeHorror = 5f;

    private bool transitionStarted;
    private bool restored;

    private void Start()
    {
        StartCoroutine(RestorePlayerRoutine());
    }

    private IEnumerator RestorePlayerRoutine()
    {
        // Wait for the scene and Photon objects to initialize.
        yield return null;
        yield return new WaitForSeconds(0.3f);

        if (restored)
            yield break;

        PlayerLife[] players =
            FindObjectsOfType<PlayerLife>(true);

        PlayerLife localPlayer = null;

        foreach (PlayerLife player in players)
        {
            if (player != null && player.IsLocal)
            {
                localPlayer = player;
                break;
            }
        }

        if (localPlayer == null)
        {
            Debug.LogWarning(
                "[CookingSceneController] No existing local player found. " +
                "The normal player spawner must handle spawning.");
            yield break;
        }

        // Select a Cooking spawn point.
        Transform spawn = GetSpawnPoint();

        if (spawn != null)
        {
            localPlayer.transform.SetPositionAndRotation(
                spawn.position,
                spawn.rotation
            );
        }
        else
        {
            Debug.LogWarning(
                "[CookingSceneController] No Cooking spawn point assigned.");
        }

        // Restore existing player. Do not instantiate another one.
        localPlayer.ResetForNewRound();

        restored = true;

        Debug.Log(
            "[CookingSceneController] Existing player restored at Cooking spawn.");
    }

    private Transform GetSpawnPoint()
    {
        if (cookingSpawnPoints == null ||
            cookingSpawnPoints.Length == 0)
            return null;

        int index = 0;

        if (PhotonNetwork.InRoom)
            index = Mathf.Abs(PhotonNetwork.LocalPlayer.ActorNumber - 1)
                    % cookingSpawnPoints.Length;

        return cookingSpawnPoints[index];
    }

    public void RequestTransitionToHorror()
    {
        if (PhotonNetwork.InRoom &&
            !PhotonNetwork.IsMasterClient)
            return;

        if (transitionStarted)
            return;

        transitionStarted = true;
        StartCoroutine(TransitionCoroutine());
    }

    private IEnumerator TransitionCoroutine()
    {
        yield return new WaitForSeconds(delayBeforeHorror);

        if (PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                PhotonNetwork.AutomaticallySyncScene = true;
                PhotonNetwork.LoadLevel(horrorSceneName);
            }
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                horrorSceneName);
        }
    }
}
