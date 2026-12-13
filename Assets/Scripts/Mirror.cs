using UnityEngine;
using UnityEngine.Rendering;

/// Put this on the MIRROR CAMERA (a separate camera, not tagged MainCamera, no AudioListener).
/// The mirror camera sits where the viewer's eye would be if it were reflected behind the
/// mirror, and its frustum is fitted exactly to the mirror quad. The output is flipped
/// horizontally, so it maps onto the quad's normal UVs and behaves like a real mirror.
[DefaultExecutionOrder(1000)] // run after the player camera / Cinemachine have moved
[RequireComponent(typeof(Camera))]
public class BigMirror : MonoBehaviour
{
    /// The local player's camera. Set this from your Player script (see snippet below).
    public static Camera LocalPlayerCamera { get; set; }

    [Header("Mirror")]
    [Tooltip("The quad that displays the mirror. Width/height come from its scale.")]
    public Transform mirrorSurface;
    public Renderer mirrorRenderer;
    [Tooltip("Size of the mesh at scale 1. A Unity Quad is 1x1.")]
    public Vector2 meshSize = Vector2.one;
    [Tooltip("A Unity Quad is visible from its -Z side. Untick for meshes visible from +Z.")]
    public bool surfaceFacesNegativeZ = true;

    [Header("Cameras")]
    [Tooltip("Optional. If empty, LocalPlayerCamera or Camera.main is used.")]
    public Camera playerCamera;
    public Camera mirrorCamera;

    [Header("Texture")]
    public RenderTexture mirrorTexture;
    public bool autoCreateTexture = true;
    public int textureHeight = 1024;

    [Header("Settings")]
    public float clipOffset = 0.03f;
    [Tooltip("Flip the image so it behaves like a real mirror (left/right swapped).")]
    public bool flipHorizontal = true;

    [Header("Performance")]
    [Tooltip("0 = unlimited")]
    public float maxRenderDistance = 30f;
    public bool onlyRenderWhenVisible = true;

    private readonly Plane[] frustumPlanes = new Plane[6];
    private bool ownsTexture;
    private bool invertCulling;

    private void Awake()
    {
        if (mirrorCamera == null)
            mirrorCamera = GetComponent<Camera>();

        if (mirrorCamera == null || mirrorSurface == null)
        {
            Debug.LogError("Mirror setup incomplete!");
            enabled = false;
            return;
        }

        if (mirrorRenderer == null)
            mirrorRenderer = mirrorSurface.GetComponent<Renderer>();

        // The mirror camera must never act as a second listener / main camera
        var listener = mirrorCamera.GetComponent<AudioListener>();
        if (listener != null) listener.enabled = false;

        if (mirrorTexture == null && autoCreateTexture)
            CreateTexture();

        if (mirrorTexture == null)
        {
            Debug.LogError("BigMirror: no RenderTexture assigned!");
            enabled = false;
            return;
        }

        mirrorCamera.targetTexture = mirrorTexture;
        mirrorCamera.enabled = false; // enabled on demand in LateUpdate
    }

    private void CreateTexture()
    {
        float w = Mathf.Abs(mirrorSurface.lossyScale.x) * meshSize.x;
        float h = Mathf.Abs(mirrorSurface.lossyScale.y) * meshSize.y;
        int height = Mathf.Clamp(textureHeight, 64, 2048);
        int width = Mathf.Clamp(Mathf.RoundToInt(height * (w / Mathf.Max(h, 0.0001f))), 64, 2048);

        mirrorTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = "BigMirrorRT"
        };
        mirrorTexture.Create();
        ownsTexture = true;

        if (mirrorRenderer != null)
        {
            Material mat = mirrorRenderer.material; // instance
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mirrorTexture); // URP
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mirrorTexture); // Built-in
        }
    }

    private Camera ResolvePlayerCamera()
    {
        if (LocalPlayerCamera != null && LocalPlayerCamera.isActiveAndEnabled)
            return LocalPlayerCamera;

        if (playerCamera != null && playerCamera.isActiveAndEnabled)
            return playerCamera;

        Camera main = Camera.main;
        return (main != null && main != mirrorCamera) ? main : null;
    }

    private void SetRendering(bool on)
    {
        if (mirrorCamera.enabled != on)
            mirrorCamera.enabled = on;
    }

    private void LateUpdate()
    {
        Camera pc = ResolvePlayerCamera();
        if (pc == null || mirrorSurface == null)
        {
            SetRendering(false);
            return;
        }

        Vector3 P = mirrorSurface.position;
        Vector3 N = mirrorSurface.forward * (surfaceFacesNegativeZ ? -1f : 1f); // faces the viewer
        Vector3 U = mirrorSurface.up;
        Vector3 R = mirrorSurface.right;

        Vector3 eye = pc.transform.position;
        float side = Vector3.Dot(eye - P, N);

        // Behind the mirror, or too close to the plane
        if (side <= 0.01f)
        {
            SetRendering(false);
            return;
        }

        // Too far away
        if (maxRenderDistance > 0f &&
            (eye - P).sqrMagnitude > maxRenderDistance * maxRenderDistance)
        {
            SetRendering(false);
            return;
        }

        // Not in the player's view
        if (onlyRenderWhenVisible && mirrorRenderer != null)
        {
            GeometryUtility.CalculateFrustumPlanes(pc, frustumPlanes);
            if (!GeometryUtility.TestPlanesAABB(frustumPlanes, mirrorRenderer.bounds))
            {
                SetRendering(false);
                return;
            }
        }

        SetRendering(true);

        // Mirror camera: reflected eye position, looking through the mirror
        Vector3 reflectedEye = eye - 2f * side * N;
        Transform ct = mirrorCamera.transform;
        ct.SetPositionAndRotation(reflectedEye, Quaternion.LookRotation(N, U));

        mirrorCamera.depth = pc.depth - 1f; // render before the player camera
        mirrorCamera.clearFlags = pc.clearFlags;
        mirrorCamera.backgroundColor = pc.backgroundColor;
        mirrorCamera.nearClipPlane = pc.nearClipPlane;
        mirrorCamera.farClipPlane = pc.farClipPlane;

        // Off-axis frustum fitted exactly to the mirror quad
        float hw = Mathf.Abs(mirrorSurface.lossyScale.x) * meshSize.x * 0.5f;
        float hh = Mathf.Abs(mirrorSurface.lossyScale.y) * meshSize.y * 0.5f;
        float near = mirrorCamera.nearClipPlane;
        float far = mirrorCamera.farClipPlane;

        Vector3 camRight = ct.right;
        Vector3 camUp = ct.up;

        float left = float.MaxValue, right = float.MinValue;
        float bottom = float.MaxValue, top = float.MinValue;

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iy = -1; iy <= 1; iy += 2)
            {
                Vector3 corner = P + R * (ix * hw) + U * (iy * hh);
                Vector3 rel = corner - reflectedEye;
                float x = Vector3.Dot(rel, camRight) * near / side;
                float y = Vector3.Dot(rel, camUp) * near / side;

                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }

        // Swapping left/right flips the image horizontally = real mirror behaviour
        Matrix4x4 proj = flipHorizontal
            ? Matrix4x4.Frustum(right, left, bottom, top, near, far)
            : Matrix4x4.Frustum(left, right, bottom, top, near, far);

        mirrorCamera.projectionMatrix = proj;
        invertCulling = flipHorizontal; // flipping x inverts triangle winding

        // Oblique near plane: hide anything behind the mirror
        Matrix4x4 w2c = mirrorCamera.worldToCameraMatrix;
        Vector3 cameraPoint = w2c.MultiplyPoint(P + N * clipOffset);
        Vector3 cameraNormal = w2c.MultiplyVector(N).normalized;
        Vector4 clipPlane = new Vector4(
            cameraNormal.x,
            cameraNormal.y,
            cameraNormal.z,
            -Vector3.Dot(cameraPoint, cameraNormal));

        mirrorCamera.projectionMatrix = mirrorCamera.CalculateObliqueMatrix(clipPlane);
    }

    // Built-in render pipeline
    private void OnPreCull() { GL.invertCulling = invertCulling; }
    private void OnPostRender() { GL.invertCulling = false; }

    // URP / HDRP (OnPreCull/OnPostRender are not called there)
    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam == mirrorCamera) GL.invertCulling = invertCulling;
    }

    private void OnEndCamera(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam == mirrorCamera) GL.invertCulling = false;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        GL.invertCulling = false;

        if (mirrorCamera != null)
            mirrorCamera.ResetProjectionMatrix();
    }

    private void OnDestroy()
    {
        if (ownsTexture && mirrorTexture != null)
        {
            mirrorTexture.Release();
            Destroy(mirrorTexture);
        }
    }
}