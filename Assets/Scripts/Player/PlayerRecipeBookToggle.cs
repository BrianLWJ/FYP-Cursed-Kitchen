using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerRecipeBookToggle : MonoBehaviourPun
{
    [SerializeField] private GameObject recipeBookPanel;
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab; // choose your key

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
        if (PhotonNetwork.InRoom && !photonView.IsMine)
        {
            if (recipeBookPanel != null)
                recipeBookPanel.SetActive(false);
            enabled = false;
            return;
        }

        if (recipeBookPanel != null)
            recipeBookPanel.SetActive(false);
        panelOpen = false;
    }

    private void Update()
    {
        if (recipeBookPanel == null)
            return;

        if (Input.GetKeyDown(toggleKey))
        {
            SetPanelOpen(!panelOpen);
        }
    }

    private void SetPanelOpen(bool open)
    {
        panelOpen = open;
        recipeBookPanel.SetActive(open);

        if (open)
        {
            // Stop player movement/look and unlock cursor
            if (playerMovement != null)
                playerMovement.enabled = false;
            if (playerInput != null)
                playerInput.enabled = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (playerMovement != null)
                playerMovement.enabled = true;
            if (playerInput != null)
                playerInput.enabled = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
