using UnityEngine;
using UnityEngine.InputSystem;
using Photon.Pun;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    public Camera playerCamera;
    public GameObject Mark;
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private PlayerAnimationSync animationSync;

    [Header("Movement Settings")]
    public float walkSpeed = 2f;
    public float SprintSpeed = 12f;
    public float jumpPower = 7f;
    public float gravity = 10f;
    public float lookSpeed = 2f;
    public float lookXLimit = 45f;
    public float defaultHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchSpeed = 3f;

    [Header("Feature Checkboxes")]
    public bool enableSprint = true;
    public bool enableCrouch = true;

    private CharacterController characterController;
    private PlayerInput playerInput;
    private PhotonView photonView;
    private PlayerStamina stamina;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;
    private InputAction SprintAction;
    private InputAction crouchAction;

    private Vector3 moveDirection = Vector3.zero;
    private float rotationX = 0f;
    private bool canMove = true;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        playerInput = GetComponent<PlayerInput>();
        photonView = GetComponent<PhotonView>();
        stamina = GetComponent<PlayerStamina>();

        if (PhotonNetwork.InRoom && photonView != null && !photonView.IsMine)
        {
            if (playerCamera != null)
                playerCamera.gameObject.SetActive(false);

            playerInput.enabled = false;
            enabled = false;
            return;
        }

        if (animationSync == null)
            animationSync = GetComponent<PlayerAnimationSync>();

        moveAction = playerInput.actions["Move"];
        lookAction = playerInput.actions["Look"];
        jumpAction = playerInput.actions["Jump"];
        SprintAction = playerInput.actions["Sprint"];
        crouchAction = playerInput.actions["Crouch"];
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        Vector3 forward = transform.TransformDirection(Vector3.forward);
        Vector3 right = transform.TransformDirection(Vector3.right);

        bool isCrouching = enableCrouch &&
                           crouchAction.IsPressed() &&
                           canMove;

        bool wantsSprint = enableSprint &&
                           SprintAction.IsPressed() &&
                           moveInput.sqrMagnitude > 0.01f &&
                           canMove &&
                           !isCrouching;

        bool isRunning = wantsSprint &&
                         (stamina == null || stamina.CanSprint);

        if (stamina != null)
            stamina.SetSprintRequested(isRunning);

        float currentSpeed = walkSpeed;

        if (isCrouching)
        {
            currentSpeed = crouchSpeed;
            characterController.height = crouchHeight;
        }
        else
        {
            currentSpeed = isRunning ? SprintSpeed : walkSpeed;
            characterController.height = defaultHeight;
        }

        float curSpeedX = canMove ? currentSpeed * moveInput.y : 0f;
        float curSpeedY = canMove ? currentSpeed * moveInput.x : 0f;

        float movementDirectionY = moveDirection.y;

        moveDirection = forward * curSpeedX + right * curSpeedY;

        if (jumpAction.triggered &&
            canMove &&
            characterController.isGrounded &&
            !isCrouching)
        {
            moveDirection.y = jumpPower;

            // Plays the owner's jump and sends it to the other clients.
            if (animationSync != null)
                animationSync.PlayJump();
            else if (characterAnimator != null)
                characterAnimator.SetTrigger("jump"); // Local fallback only.
        }
        else
        {
            moveDirection.y = movementDirectionY;
        }

        if (!characterController.isGrounded)
            moveDirection.y -= gravity * Time.deltaTime;

        characterController.Move(moveDirection * Time.deltaTime);

        if (characterAnimator != null)
        {
            Vector3 horizontalVelocity = characterController.velocity;
            horizontalVelocity.y = 0f;

            characterAnimator.SetBool(
                "IsMoving", horizontalVelocity.sqrMagnitude > 0.01f);

            characterAnimator.SetBool(
                "IsAirborne", !characterController.isGrounded);
        }

        if (canMove)
        {
            Vector2 lookInput = lookAction.ReadValue<Vector2>();

            rotationX += -lookInput.y * lookSpeed;
            rotationX = Mathf.Clamp(rotationX, -lookXLimit, lookXLimit);

            if (playerCamera != null)
            {
                playerCamera.transform.localRotation =
                    Quaternion.Euler(rotationX, 0f, 0f);
            }

            transform.rotation *= Quaternion.Euler(
                0f, lookInput.x * lookSpeed, 0f);
        }
    }

    private void OnDisable()
    {
        if (stamina != null)
            stamina.SetSprintRequested(false);
    }
}