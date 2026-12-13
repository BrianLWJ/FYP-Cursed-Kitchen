
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PhotonView))]
public class CustomizationInteractor : MonoBehaviourPun
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private SkinnedMeshRenderer playerRenderer;

    [Header("Interaction")]
    [SerializeField] private float interactDistance = 5f;
    [SerializeField] private Key interactKey = Key.E;

    [Header("UI")]
    [SerializeField] private bool showPrompt = true;
    [SerializeField] private Font uiFont;

    private ChangeColor targetedColor;
    private ChangeFace targetedFace;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    private static readonly int BaseColorID =
        Shader.PropertyToID("_BaseColor");

    private static readonly int ColorID =
        Shader.PropertyToID("_Color");

    // PERSISTENT CUSTOMIZATION DATA
    private Color savedBodyColor = Color.white;
    private string savedFaceMaterial = "";

    private bool hasSavedColor;
    private bool hasSavedFace;

    // Prevent duplicate persistent local players
    private static CustomizationInteractor localPlayerInstance;
    public static CustomizationInteractor LocalPlayer => localPlayerInstance;


    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (playerRenderer == null)
            playerRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);

        // Every network player must survive scene transitions.
        if (PhotonNetwork.InRoom)
        {
            DontDestroyOnLoad(gameObject);
        }

        // Only register the local player as the local instance.
        if (IsLocalPlayer)
        {
            if (localPlayerInstance != null &&
                localPlayerInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            localPlayerInstance = this;
        }
    }


    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        RestoreCustomization();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsLocalPlayer)
            return;

        // Reacquire references if necessary.
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (playerRenderer == null)
            playerRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);

        RestoreCustomization();
    }

    private void Update()
    {
        if (!IsLocalPlayer)
            return;

        targetedColor = null;
        targetedFace = null;

        if (playerCamera == null ||
            !playerCamera.isActiveAndEnabled)
            return;

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            interactDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            targetedColor =
                hit.collider.GetComponentInParent<ChangeColor>();

            targetedFace =
                hit.collider.GetComponentInParent<ChangeFace>();
        }

        if (targetedColor == null && targetedFace == null)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard != null &&
            keyboard[interactKey].wasPressedThisFrame)
        {
            TryCustomize();
        }
    }

    // INTERACTION

    private void TryCustomize()
    {
        if (targetedColor != null)
        {
            Color color = targetedColor.SelectedColor;

            if (PhotonNetwork.InRoom)
            {
                photonView.RPC(
                    nameof(RPC_ChangeColor),
                    RpcTarget.AllBufferedViaServer,
                    color.r,
                    color.g,
                    color.b,
                    color.a
                );
            }
            else
            {
                ApplyBodyColor(color);
            }
        }
        else if (targetedFace != null)
        {
            Material faceMaterial =
                targetedFace.SelectedFaceMaterial;

            if (faceMaterial == null)
                return;

            string materialName = faceMaterial.name;

            if (PhotonNetwork.InRoom)
            {
                photonView.RPC(
                    nameof(RPC_ChangeFace),
                    RpcTarget.AllBufferedViaServer,
                    materialName
                );
            }
            else
            {
                ApplyFace(faceMaterial);
            }
        }
    }

    // COLOR SYNC

    [PunRPC]
    private void RPC_ChangeColor(
        float r, float g, float b, float a)
    {
        ApplyBodyColor(new Color(r, g, b, a));
    }

    // FACE SYNC

    [PunRPC]
    private void RPC_ChangeFace(string materialName)
    {
        Material material = FindFaceMaterial(materialName);

        if (material != null)
        {
            ApplyFace(material);
        }
        else
        {
            Debug.LogWarning(
                "[CustomizationInteractor] Could not find face material: "
                + materialName
            );
        }
    }

    private Material FindFaceMaterial(string materialName)
    {
        Material[] availableMaterials =
            Resources.FindObjectsOfTypeAll<Material>();

        foreach (Material material in availableMaterials)
        {
            if (material.name == materialName ||
                material.name == materialName + " (Instance)")
            {
                return material;
            }
        }

        return null;
    }

    // BODY COLOR - ELEMENT 0

    private void ApplyBodyColor(Color color)
    {
        if (playerRenderer == null)
            return;

        // SAVE COLOR
        savedBodyColor = color;
        hasSavedColor = true;

        Material[] materials = playerRenderer.sharedMaterials;

        if (materials.Length < 1 || materials[0] == null)
            return;

        Material bodyMaterial = materials[0];

        MaterialPropertyBlock block =
            new MaterialPropertyBlock();

        playerRenderer.GetPropertyBlock(block, 0);

        if (bodyMaterial.HasProperty(BaseColorID))
            block.SetColor(BaseColorID, color);

        if (bodyMaterial.HasProperty(ColorID))
            block.SetColor(ColorID, color);

        playerRenderer.SetPropertyBlock(block, 0);
    }

    // FACE - ELEMENT 1

    private void ApplyFace(Material faceMaterial)
    {
        if (playerRenderer == null || faceMaterial == null)
            return;

        Material[] materials = playerRenderer.sharedMaterials;

        if (materials.Length < 2)
        {
            Debug.LogWarning(
                "[CustomizationInteractor] Renderer needs two material elements. Element 0 = Color, Element 1 = Face."
            );
            return;
        }

        // SAVE FACE
        savedFaceMaterial = faceMaterial.name;
        hasSavedFace = true;

        materials[1] = faceMaterial;

        playerRenderer.sharedMaterials = materials;

        playerRenderer.SetPropertyBlock(null, 1);
    }

    // RESTORE CUSTOMIZATION AFTER SCENE LOAD

    private void RestoreCustomization()
    {
        if (!IsLocalPlayer)
            return;

        if (playerRenderer == null)
        {
            playerRenderer =
                GetComponentInChildren<SkinnedMeshRenderer>(true);
        }

        if (playerRenderer == null)
        {
            Debug.LogWarning(
                "[CustomizationInteractor] Player renderer not found."
            );
            return;
        }

        if (hasSavedColor)
        {
            ApplyBodyColorWithoutSaving(savedBodyColor);
        }

        if (hasSavedFace)
        {
            Material faceMaterial =
                FindFaceMaterial(savedFaceMaterial);

            if (faceMaterial != null)
            {
                ApplyFaceWithoutSaving(faceMaterial);
            }
            else
            {
                Debug.LogWarning(
                    "[CustomizationInteractor] Saved face material not found: "
                    + savedFaceMaterial
                );
            }
        }
    }

    private void ApplyBodyColorWithoutSaving(Color color)
    {
        if (playerRenderer == null)
            return;

        Material[] materials = playerRenderer.sharedMaterials;

        if (materials.Length < 1 || materials[0] == null)
            return;

        Material bodyMaterial = materials[0];

        MaterialPropertyBlock block =
            new MaterialPropertyBlock();

        playerRenderer.GetPropertyBlock(block, 0);

        if (bodyMaterial.HasProperty(BaseColorID))
            block.SetColor(BaseColorID, color);

        if (bodyMaterial.HasProperty(ColorID))
            block.SetColor(ColorID, color);

        playerRenderer.SetPropertyBlock(block, 0);
    }

    private void ApplyFaceWithoutSaving(Material faceMaterial)
    {
        if (playerRenderer == null || faceMaterial == null)
            return;

        Material[] materials = playerRenderer.sharedMaterials;

        if (materials.Length < 2)
            return;

        materials[1] = faceMaterial;

        playerRenderer.sharedMaterials = materials;

        playerRenderer.SetPropertyBlock(null, 1);
    }

    // UI

    private void OnGUI()
    {
        if (!showPrompt || !IsLocalPlayer)
            return;

        if (targetedColor == null && targetedFace == null)
            return;

        string message = targetedColor != null
            ? "[E] CHANGE COLOR"
            : "[E] CHANGE FACE";

        float scale = Mathf.Clamp(
            Screen.height / 1080f,
            0.8f,
            2.5f
        );

        float width = 400f * scale;
        float height = 85f * scale;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(28f * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        if (uiFont != null)
            style.font = uiFont;

        style.normal.textColor = Color.white;

        GUI.Box(
            new Rect(
                (Screen.width - width) / 2f,
                Screen.height - height - 280f,
                width,
                height
            ),
            message,
            style
        );
    }

    private void OnDestroy()
    {
        if (localPlayerInstance == this)
        {
            localPlayerInstance = null;
        }
    }
}
