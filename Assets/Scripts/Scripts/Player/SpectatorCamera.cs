
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Camera))]
public class SpectatorCamera : MonoBehaviour
{
    [Header("Third person")]
    [SerializeField, Min(1f)] private float distance = 4f;
    [SerializeField, Min(0.05f)] private float collisionRadius = 0.3f;
    [SerializeField] private LayerMask obstructionMask = ~0;
    [SerializeField, Min(0.01f)] private float lookSensitivity = 0.12f;
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField, Min(1f)] private float followSharpness = 14f;

    [Header("Switching teammates")]
    [SerializeField] private Key nextKey = Key.E;
    [SerializeField] private Key previousKey = Key.Q;
    [SerializeField] private bool showHud = true;

    [Header("Horror UI")]
    [SerializeField] private GameObject horrorUIIcon;

    [Header("Team Wipe")]
    [SerializeField] private float noTeammateWaitTime = 2f;

    private float noTeammateTimer;
    private bool wipeRequested;
    private DeathLossSystem deathLoss;

    private Camera cam;
    private AudioListener listener;
    private PlayerLife target;
    private bool active;
    private float yaw;
    private float pitch = 20f;
    private Vector3 smoothPivot;
    private GUIStyle style;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        listener = GetComponent<AudioListener>();

        SetActive(false);
    }

    private void OnEnable()
    {
        PlayerLife.AnyPlayerDied += OnPlayerDied;
        PlayerLife.AnyPlayerExited += OnPlayerExited;
        PlayerLife.AnyPlayerRevived += OnPlayerRevived;

        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        PlayerLife.AnyPlayerDied -= OnPlayerDied;
        PlayerLife.AnyPlayerExited -= OnPlayerExited;
        PlayerLife.AnyPlayerRevived -= OnPlayerRevived;

        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // --------------------------------
    // SCENE MANAGEMENT
    // --------------------------------

    private void OnActiveSceneChanged(Scene oldScene, Scene newScene)
    {
        HideSpectator();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            HideSpectator();
    }

    public void HideSpectator()
    {
        target = null;
        noTeammateTimer = 0f;
        wipeRequested = false;

        SetActive(false);
    }

    // --------------------------------
    // PLAYER EVENTS
    // --------------------------------

    private void OnPlayerDied(PlayerLife player, string cause)
    {
        if (player == null || !player.IsLocal)
            return;

        SetActive(true);

        noTeammateTimer = 0f;
        wipeRequested = false;

        target = null;
        Cycle(1);

        if (target != null)
            yaw = target.transform.eulerAngles.y;
    }

    private void OnPlayerExited(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        OnPlayerDied(player, "Exit");
    }

    private void OnPlayerRevived(PlayerLife player)
    {
        if (player == null || !player.IsLocal)
            return;

        SetActive(false);
    }

    // --------------------------------
    // CAMERA AND UI CONTROL
    // --------------------------------

    private void SetActive(bool value)
    {
        active = value;

        cam.enabled = value;

        if (listener != null)
            listener.enabled = value;

        // Hide Horror UI while spectating.
        if (horrorUIIcon != null)
            horrorUIIcon.SetActive(!value);
    }

    // --------------------------------
    // CAMERA UPDATE
    // --------------------------------

    private void LateUpdate()
    {
        if (!active)
            return;

        if (target == null || target.IsDead)
            Cycle(1);

        if (target == null)
        {
            noTeammateTimer += Time.unscaledDeltaTime;

            if (noTeammateTimer >= noTeammateWaitTime && !wipeRequested)
            {
                wipeRequested = true;
                RequestTeamWipe();
            }

            return;
        }

        noTeammateTimer = 0f;
        wipeRequested = false;

        HandleInput();

        if (target == null)
            return;

        smoothPivot = Vector3.Lerp(
            smoothPivot,
            target.FocusPosition,
            1f - Mathf.Exp(-followSharpness * Time.deltaTime)
        );

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = rotation * Vector3.back;

        float current = distance;

        if (Physics.SphereCast(
            smoothPivot,
            collisionRadius,
            direction,
            out RaycastHit hit,
            distance,
            obstructionMask,
            QueryTriggerInteraction.Ignore))
        {
            current = Mathf.Max(0.5f, hit.distance);
        }

        transform.SetPositionAndRotation(
            smoothPivot + direction * current,
            rotation
        );
    }

    // --------------------------------
    // TEAM WIPE
    // --------------------------------

    private void RequestTeamWipe()
    {
        if (PlayerLife.AnyAlive())
        {
            noTeammateTimer = 0f;
            wipeRequested = false;
            return;
        }

        if (deathLoss == null)
            deathLoss = FindFirstObjectByType<DeathLossSystem>();

        if (deathLoss == null)
        {
            Debug.LogError(
                "[Spectator] No DeathLossSystem found.",
                this);
            return;
        }

        Debug.Log(
            "[Spectator] Nobody is left alive. Requesting team wipe.");

        deathLoss.RequestTeamWipeFallback();
    }

    // --------------------------------
    // INPUT
    // --------------------------------

    private void HandleInput()
    {
        if (Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();

            yaw += delta.x * lookSensitivity;

            pitch = Mathf.Clamp(
                pitch - delta.y * lookSensitivity,
                minPitch,
                maxPitch);

            if (Mouse.current.leftButton.wasPressedThisFrame)
                Cycle(1);

            if (Mouse.current.rightButton.wasPressedThisFrame)
                Cycle(-1);
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current[nextKey].wasPressedThisFrame)
                Cycle(1);

            if (Keyboard.current[previousKey].wasPressedThisFrame)
                Cycle(-1);
        }
    }

    // --------------------------------
    // SWITCH TARGET
    // --------------------------------

    private void Cycle(int step)
    {
        List<PlayerLife> alive = new List<PlayerLife>();

        foreach (PlayerLife p in PlayerLife.Players)
        {
            if (p != null && !p.IsDead && !p.IsLocal)
                alive.Add(p);
        }

        if (alive.Count == 0)
        {
            target = null;
            return;
        }

        int index = alive.IndexOf(target);

        int next = index < 0
            ? 0
            : (index + step + alive.Count) % alive.Count;

        target = alive[next];

        smoothPivot = target.FocusPosition;
    }

    // --------------------------------
    // SPECTATOR HUD
    // --------------------------------

    private void OnGUI()
    {
        if (!active || !showHud)
            return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22
            };

            style.normal.textColor = Color.white;
        }

        string text = target != null
            ? $"Spectating: {target.PlayerName} [{previousKey}] / [{nextKey}] or click to switch"
            : "No teammates left to watch...";

        GUI.Label(
            new Rect(0f, 30f, Screen.width, 40f),
            text,
            style);
    }
}
