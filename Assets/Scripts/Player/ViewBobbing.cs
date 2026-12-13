using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PositionFollower))]
public class ViewBobbing : MonoBehaviour
{
    public float EffectIntensity = 0.05f;
    public float EffectIntensityX = 0.05f;
    public float EffectSpeed = 8f;

    private PositionFollower positionFollower;
    private Vector3 OriOffset;
    private float SinTime;

    private PlayerInput playerInput;
    private InputAction moveAction;

    void Awake()
    {
        positionFollower = GetComponent<PositionFollower>();
        playerInput = GetComponentInParent<PlayerInput>(); // get from player object
    }

    void Start()
    {
        OriOffset = positionFollower.Offset;

        if (playerInput != null)
            moveAction = playerInput.actions["Move"];
        else
            Debug.LogWarning("PlayerInput not found for ViewBobbing!");
    }

    void Update()
    {
        if (moveAction == null) return;

        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        Vector3 inputVector = new Vector3(moveInput.x, 0, moveInput.y);

        if (inputVector.magnitude > 0.1f)
            SinTime += Time.deltaTime * EffectSpeed;
        else
            SinTime = 0;

        float sinAmountY = -Mathf.Abs(EffectIntensity * Mathf.Sin(SinTime));
        Vector3 sinAmountX = positionFollower.transform.right * EffectIntensity * Mathf.Cos(SinTime) * EffectIntensityX;

        positionFollower.Offset = OriOffset + new Vector3(0, sinAmountY, 0) + sinAmountX;
    }
}
