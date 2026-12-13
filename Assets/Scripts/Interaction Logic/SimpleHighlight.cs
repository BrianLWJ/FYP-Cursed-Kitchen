using UnityEngine;

public class SimpleHighlighter : MonoBehaviour
{
    [Header("Highlight Settings")]
    [Tooltip("Renderer to highlight. If left empty, the first Renderer on this GameObject or its children is used.")]
    public Renderer targetRenderer;

    [Tooltip("Color to tint while highlighted.")]
    public Color highlightColor = Color.yellow;

    [Tooltip("Speed of the color transition.")]
    public float fadeSpeed = 10f;

    private Material targetMaterial;
    private Color originalColor;
    private bool isInitialized;

    private float targetFactor;
    private float currentFactor;

    public bool IsHighlighted { get; private set; }

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (isInitialized) return;

        if (targetRenderer == null)
            targetRenderer = GetComponentInChildren<Renderer>();

        if (targetRenderer != null)
        {
            // This creates a material instance for this object only.
            targetMaterial = targetRenderer.material;
            originalColor = targetMaterial.color;
            isInitialized = true;
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        if (!isInitialized) Initialize();

        IsHighlighted = highlighted;
        targetFactor = highlighted ? 1f : 0f;
    }

    private void Update()
    {
        if (!isInitialized || targetMaterial == null) return;

        currentFactor = Mathf.MoveTowards(
            currentFactor,
            targetFactor,
            fadeSpeed * Time.deltaTime);

        targetMaterial.color = Color.Lerp(
            originalColor,
            highlightColor,
            currentFactor);
    }

    private void OnDisable()
    {
        if (!isInitialized || targetMaterial == null) return;

        // Reset when disabled
        targetMaterial.color = originalColor;
        currentFactor = targetFactor = 0f;
        IsHighlighted = false;
    }
}
