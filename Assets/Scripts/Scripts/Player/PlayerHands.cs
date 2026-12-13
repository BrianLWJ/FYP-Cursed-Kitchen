using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Bobbing hands with Rest / Hold / Use poses. Put this under the player's 'Mark' object.
/// </summary>
public class PlayerHands : MonoBehaviour
{
    [System.Serializable]
    public class HandPose
    {
        [Tooltip("OFF = this pose falls back to the rest pose.")]
        public bool enabled;
        public Vector3 position;
        public Vector3 euler;
    }

    [System.Serializable]
    public class Hand
    {
        public Transform transform;
        public bool isRightHand;
        public HandPose rest = new HandPose();
        public HandPose hold = new HandPose();
        public HandPose use = new HandPose();
        [HideInInspector] public float phase;
    }

    [Header("Hands (usually 2: left, then right)")]
    [SerializeField] private Hand[] hands = new Hand[0];

    [Header("References (all optional)")]
    [SerializeField] private Transform movementRoot;      // default: this object
    [SerializeField] private PlayerStamina stamina;
    [SerializeField] private PlayerHotbar hotbar;
    [Tooltip("Child of the right hand where the held item appears.")]
    [SerializeField] private Transform holdSocket;
    [SerializeField] private bool showHeldItem = true;

    [Header("Walk bob")]
    [SerializeField, Min(0f)] private float bobFrequency = 9f;
    [SerializeField, Min(1f)] private float sprintFrequencyMultiplier = 1.4f;
    [SerializeField] private Vector2 bobAmplitude = new Vector2(0.015f, 0.02f);
    [SerializeField] private float bobRoll = 2f;
    [SerializeField, Min(0.1f)] private float referenceSpeed = 4f;

    [Header("Idle breathing")]
    [SerializeField] private float idleAmplitude = 0.004f;
    [SerializeField] private float idleFrequency = 1.2f;

    [Header("Look sway")]
    [SerializeField] private float swayAmount = 0.0006f;
    [SerializeField] private float maxSway = 0.04f;
    [SerializeField] private float swaySmooth = 10f;

    [Header("Poses")]
    [SerializeField, Min(1f)] private float poseSharpness = 14f;
    [SerializeField, Min(0.05f)] private float useDuration = 0.25f;
    [SerializeField] private bool useOnLeftClick = true;

    private Vector3 lastRootPosition;
    private Vector3 sway;
    private float moveStrength;
    private float bobTime;
    private float useUntil;

    private ItemData shownItem;
    private GameObject heldObject;
    private Transform staging;

    private void Awake()
    {
        if (movementRoot == null) movementRoot = transform;
        lastRootPosition = movementRoot.position;

        // Inactive parent: spawned held items don't run their scripts.
        staging = new GameObject("HeldItemStaging").transform;
        staging.SetParent(transform, false);
        staging.gameObject.SetActive(false);

        for (int i = 0; i < hands.Length; i++)
        {
            Hand hand = hands[i];
            if (hand == null || hand.transform == null) continue;

            hand.phase = i * Mathf.PI;

            // No rest pose set yet: use wherever the hand currently sits.
            if (!hand.rest.enabled)
                CaptureInto(hand.rest, hand.transform);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Movement speed from position change.
        Vector3 delta = movementRoot.position - lastRootPosition;
        delta.y = 0f;
        lastRootPosition = movementRoot.position;

        float targetMove = Mathf.Clamp01(delta.magnitude / dt / referenceSpeed);
        moveStrength = Mathf.Lerp(moveStrength, targetMove, 1f - Mathf.Exp(-8f * dt));

        bool sprinting = stamina != null && stamina.IsSprinting;
        bobTime += dt * bobFrequency * (sprinting ? sprintFrequencyMultiplier : 1f) * moveStrength;

        // Mouse sway.
        Vector2 look = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        Vector3 swayTarget = Vector3.ClampMagnitude(
            new Vector3(-look.x, -look.y, 0f) * swayAmount, maxSway);
        sway = Vector3.Lerp(sway, swayTarget, 1f - Mathf.Exp(-swaySmooth * dt));

        UpdateHeldItem();

        if (useOnLeftClick && Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
            PlayUse();

        bool usingNow = Time.time < useUntil;
        bool holding = heldObject != null;

        foreach (Hand hand in hands)
            if (hand != null && hand.transform != null)
                ApplyHand(hand, holding, usingNow, sprinting, dt);
    }

    /// <summary>Plays the "use" pose. The Interactor calls this when you interact.</summary>
    public void PlayUse()
    {
        useUntil = Time.time + useDuration;
    }

    private void ApplyHand(Hand hand, bool holding, bool usingNow, bool sprinting, float dt)
    {
        HandPose pose = hand.rest;

        if (usingNow && hand.use.enabled) pose = hand.use;
        else if (holding && hand.isRightHand && hand.hold.enabled) pose = hand.hold;

        float t = bobTime + hand.phase;
        float amp = moveStrength * (sprinting ? 1.5f : 1f);

        Vector3 bob = new Vector3(
            Mathf.Cos(t * 0.5f) * bobAmplitude.x,
            Mathf.Sin(t) * bobAmplitude.y,
            0f) * amp;

        bob.y += Mathf.Sin(Time.time * idleFrequency + hand.phase) * idleAmplitude;

        Vector3 targetPosition = pose.position + bob + sway;
        Quaternion targetRotation =
            Quaternion.Euler(pose.euler) *
            Quaternion.Euler(0f, 0f, Mathf.Sin(t) * bobRoll * moveStrength);

        float k = 1f - Mathf.Exp(-poseSharpness * dt);
        hand.transform.localPosition = Vector3.Lerp(hand.transform.localPosition, targetPosition, k);
        hand.transform.localRotation = Quaternion.Slerp(hand.transform.localRotation, targetRotation, k);
    }

    // ---------------- Held item ----------------

    private void UpdateHeldItem()
    {
        if (hotbar == null) return;

        ItemEntry entry = hotbar.SelectedEntry;
        ItemData item = entry != null ? entry.itemData : null;

        if (item == shownItem) return;
        shownItem = item;

        if (heldObject != null) Destroy(heldObject);
        heldObject = null;

        if (!showHeldItem || item == null || item.worldPrefab == null || holdSocket == null)
            return;

        heldObject = Instantiate(item.worldPrefab, staging);

        foreach (MonoBehaviour b in heldObject.GetComponentsInChildren<MonoBehaviour>(true))
            b.enabled = false;

        foreach (Collider c in heldObject.GetComponentsInChildren<Collider>(true))
            c.enabled = false;

        foreach (Rigidbody rb in heldObject.GetComponentsInChildren<Rigidbody>(true))
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
        }

        heldObject.transform.SetParent(holdSocket, false);
        heldObject.transform.localPosition = Vector3.zero;
        heldObject.transform.localRotation = Quaternion.identity;
    }

    // ---------------- Authoring helpers ----------------
    // In EDIT mode: move the hands in the Scene view, then right-click this
    // component's header and pick one of these.

    [ContextMenu("Capture REST pose")] private void CaptureRest() => Capture(h => h.rest);
    [ContextMenu("Capture HOLD pose")] private void CaptureHold() => Capture(h => h.hold);
    [ContextMenu("Capture USE pose")] private void CaptureUse() => Capture(h => h.use);

    private void Capture(System.Func<Hand, HandPose> pick)
    {
        foreach (Hand hand in hands)
            if (hand != null && hand.transform != null)
                CaptureInto(pick(hand), hand.transform);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private static void CaptureInto(HandPose pose, Transform hand)
    {
        pose.position = hand.localPosition;
        pose.euler = hand.localEulerAngles;
        pose.enabled = true;
    }
}
