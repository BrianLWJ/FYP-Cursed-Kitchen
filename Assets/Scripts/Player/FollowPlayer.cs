
using UnityEngine;
using UnityEngine.InputSystem;
using Photon.Pun;

public class FollowPlayer : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public Vector3 offset;

    [Header("Camera Settings")]
    public float sensitivity = -1f;

    [Header("Camera Reference")]
    [SerializeField] private Camera playerCamera;

    public Camera PlayerCamera => playerCamera;

    private PlayerInput playerInput;
    private InputAction lookAction;
    private PhotonView photonView;

    private float x;
    private float y;
    private Vector3 rotate;

    private void Awake()
    {
        if (player == null)
        {
            enabled = false;
            return;
        }

        photonView = player.GetComponent<PhotonView>();

        if (PhotonNetwork.InRoom &&
            (photonView == null || !photonView.IsMine))
        {
            gameObject.SetActive(false);
            return;
        }

        playerInput = GetComponent<PlayerInput>();

        if (playerInput != null)
            lookAction = playerInput.actions["Look"];

        if (playerCamera == null)
            playerCamera = GetComponent<Camera>();

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (player != null)
            transform.position = player.position + offset;

        if (lookAction != null)
        {
            Vector2 look = lookAction.ReadValue<Vector2>();

            y = look.x;
            x = look.y;

            rotate = new Vector3(x, y * sensitivity, 0f);

            transform.eulerAngles -= rotate;
        }
    }
}
