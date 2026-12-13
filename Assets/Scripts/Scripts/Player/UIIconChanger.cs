
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class UIIconChanger : MonoBehaviour
{
    [Header("Target Icon")]
    [SerializeField] private Image targetIcon;

    [Header("Target Text")]
    [SerializeField] private TextMeshProUGUI targetText;

    [Header("Horror Scene UI")]
    [SerializeField] private GameObject horrorUIIcon;

    [Header("Scene Sprites")]
    [SerializeField] private Sprite horrorFlashlightSprite;
    [SerializeField] private Sprite cookingInteractSprite;
    [SerializeField] private Sprite defaultSprite;

    [Header("Scene Text")]
    [SerializeField] private string horrorText = "Flashlight (F)";
    [SerializeField] private string cookingText = "Interact (F)";
    [SerializeField] private string defaultText = "";

    [Header("Scene Names")]
    [SerializeField] private string horrorSceneName = "Horror";
    [SerializeField] private string cookingSceneName = "Cooking";

    private bool playerExited;

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnSceneChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;

        PlayerLife.AnyPlayerExited += OnPlayerExited;
        PlayerLife.AnyPlayerRevived += OnPlayerRevived;
        PlayerLife.AnyPlayerDied += OnPlayerDied;
    }

    private void Start()
    {
        playerExited = IsLocalPlayerOut();
        UpdateSceneUI();
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        PlayerLife.AnyPlayerExited -= OnPlayerExited;
        PlayerLife.AnyPlayerRevived -= OnPlayerRevived;
        PlayerLife.AnyPlayerDied -= OnPlayerDied;
    }

    // ---------------- PLAYER EVENTS ----------------

    private void OnPlayerExited(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        playerExited = true;
        UpdateSceneUI();

        Debug.Log("[UIIconChanger] Local player exited. UI updated.");
    }

    private void OnPlayerRevived(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        playerExited = false;
        UpdateSceneUI();
    }

    private void OnPlayerDied(PlayerLife player, string cause)
    {
        if (player == null || !player.IsLocal)
            return;

        playerExited = true;
        UpdateSceneUI();

        Debug.Log("[UIIconChanger] Local player died. UI updated.");
    }

    private bool IsLocalPlayerOut()
    {
        foreach (PlayerLife player in PlayerLife.Players)
        {
            if (player != null && player.IsLocal)
                return player.IsDead;
        }

        return false;
    }

    // ---------------- SCENE EVENTS ----------------

    private void OnSceneChanged(Scene oldScene, Scene newScene)
    {
        playerExited = IsLocalPlayerOut();
        UpdateSceneUI();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        playerExited = IsLocalPlayerOut();
        UpdateSceneUI();
    }

    // ---------------- UI UPDATE ----------------

    private void UpdateSceneUI()
    {
        string sceneName = SceneManager.GetActiveScene().name;

        bool isHorror = sceneName == horrorSceneName;
        bool isCooking = sceneName == cookingSceneName;

        // Exited/dead players should not retain the active interaction icon.
        if (playerExited)
        {
            SetIcon(defaultSprite, defaultText);

            if (horrorUIIcon != null)
                horrorUIIcon.SetActive(false);

            return;
        }

        if (isHorror)
        {
            SetIcon(horrorFlashlightSprite, horrorText);
        }
        else if (isCooking)
        {
            SetIcon(cookingInteractSprite, cookingText);
        }
        else
        {
            SetIcon(defaultSprite, defaultText);
        }

        if (horrorUIIcon != null)
            horrorUIIcon.SetActive(isHorror && !playerExited);
    }

    private void SetIcon(Sprite sprite, string text)
    {
        if (targetIcon != null)
        {
            targetIcon.sprite = sprite;
            targetIcon.enabled = sprite != null;
        }

        if (targetText != null)
        {
            targetText.text = text;
            targetText.enabled = !string.IsNullOrEmpty(text);
        }
    }
}
