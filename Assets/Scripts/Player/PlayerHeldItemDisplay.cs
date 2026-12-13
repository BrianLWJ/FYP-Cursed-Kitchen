using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class PlayerHeldItemDisplay : MonoBehaviourPun, IPunObservable
{
    [System.Serializable]
    public class HeldVisual
    {
        public ItemData item;

        [Tooltip("Model-only prefab. No WorldItem, PhotonView or physics.")]
        public GameObject visualPrefab;

        public Vector3 localPosition = Vector3.zero;
        public Vector3 localRotation = Vector3.zero;
        public Vector3 localScale = Vector3.one;
    }

    [Header("References")]
    [SerializeField] private PlayerHotbar hotbar;
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Animator characterAnimator;

    [Header("Item Visuals")]
    [SerializeField]
    private List<HeldVisual> itemVisuals =
        new List<HeldVisual>();

    [Header("Held Item Hint")]
    [SerializeField] private bool showDropHint = true;

    [Header("UI")]
    [SerializeField] private Font uiFont;

    private string selectedItemId = "";
    private string displayedItemId = "";
    private GameObject currentVisual;

    private bool isShowingItem;
    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private void Awake()
    {
        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();

        if (characterAnimator == null)
            characterAnimator = GetComponentInChildren<Animator>(true);

        // Remote players must not read this client's inventory or input.
        if (!IsLocalPlayer && hotbar != null)
            hotbar.enabled = false;
    }

    private void LateUpdate()
    {
        if (IsLocalPlayer)
        {
            ItemEntry entry = hotbar != null
                ? hotbar.SelectedEntry
                : null;

            selectedItemId =
                entry != null &&
                entry.itemData != null &&
                entry.amount > 0
                    ? entry.itemData.Id
                    : "";
        }

        ApplyVisual(selectedItemId);
    }

    private void ApplyVisual(string itemId)
    {
        if (displayedItemId == itemId)
            return;

        displayedItemId = itemId;

        if (currentVisual != null)
        {
            currentVisual.SetActive(false);
            Destroy(currentVisual);
            currentVisual = null;
        }

        if (string.IsNullOrEmpty(itemId) || holdPoint == null)
        {
            UpdateShowItemAnimatorFlag(false);
            return;
        }

        HeldVisual settings = itemVisuals.Find(
            visual =>
                visual != null &&
                visual.item != null &&
                visual.item.Id == itemId);

        if (settings == null || settings.visualPrefab == null)
        {
            Debug.LogWarning(
                $"Held display on '{name}': no visual mapped for '{itemId}'.",
                this);
            UpdateShowItemAnimatorFlag(false);
            return;
        }

        currentVisual = Instantiate(
            settings.visualPrefab,
            holdPoint,
            false);

        Transform visualTransform = currentVisual.transform;

        visualTransform.localPosition = settings.localPosition;
        visualTransform.localRotation =
            Quaternion.Euler(settings.localRotation);
        visualTransform.localScale = settings.localScale;

        // NEW: we now have a visual, so tell the animator to show it
        UpdateShowItemAnimatorFlag(true);
    }

    // NEW: helper to avoid spamming the Animator
    private void UpdateShowItemAnimatorFlag(bool show)
    {
        if (isShowingItem == show)
            return;

        isShowingItem = show;

        if (!IsLocalPlayer || characterAnimator == null)
            return;

        characterAnimator.SetBool("ShowItem", show);
    }

    public void OnPhotonSerializeView(
        PhotonStream stream,
        PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // Send this player's selection.
            stream.SendNext(selectedItemId);
        }
        else
        {
            // Receive the remote player's selection.
            selectedItemId = (string)stream.ReceiveNext();
        }
    }

    // -------- Right-side held item hint --------

    private void OnGUI()
    {
        if (!showDropHint || !IsLocalPlayer || hotbar == null)
            return;

        ItemEntry selected = hotbar.SelectedEntry;

        if (selected == null ||
            selected.itemData == null ||
            selected.amount <= 0)
        {
            return;
        }

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.7f,
            2f);

        float width = Mathf.Min(
            320f * scale,
            Screen.width - 40f);

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(23f * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(15, 15, 12, 12)
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        string message =
            $"Holding: {selected.itemData.displayName}\n" +
            $"[{hotbar.DropKeyLabel}] Drop one";

        float height = Mathf.Max(
            95f * scale,
            style.CalcHeight(new GUIContent(message), width));

        Rect panel = new Rect(
            Screen.width - width - 25f * scale,
            Screen.height * 0.65f,
            width,
            height);

        GUI.Box(panel, message, style);
    }
}