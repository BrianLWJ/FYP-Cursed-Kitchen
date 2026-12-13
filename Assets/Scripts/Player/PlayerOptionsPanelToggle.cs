using UnityEngine;
using Photon.Pun;
using UnityEngine.InputSystem; // for PlayerInput

public class PlayerOptionsPanelToggle : MonoBehaviourPun
{
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private KeyCode toggleKey = KeyCode.Escape;

    private PlayerMovement playerMovement;
    private PlayerInput playerInput;
    private bool panelOpen;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerInput = GetComponent<PlayerInput>();
    }

    private void Start()
    {
        // Only local player should control this
        if (PhotonNetwork.InRoom && !photonView.IsMine)
        {
            if (optionsPanel != null)
                optionsPanel.SetActive(false);

            enabled = false;
            return;
        }

        // Start hidden
        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        panelOpen = false;
    }

    private void Update()
    {
        if (optionsPanel == null)
            return;

        if (Input.GetKeyDown(toggleKey))
        {
            SetPanelOpen(!panelOpen);
        }
    }

    private void SetPanelOpen(bool open)
    {
        panelOpen = open;
        optionsPanel.SetActive(open);

        if (open)
        {
            // Stop player movement + look
            if (playerMovement != null)
                playerMovement.enabled = false;

            if (playerInput != null)
                playerInput.enabled = false;

            // Unlock and show cursor
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            // Re-enable player
            if (playerMovement != null)
                playerMovement.enabled = true;

            if (playerInput != null)
                playerInput.enabled = true;

            // Lock and hide cursor
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}