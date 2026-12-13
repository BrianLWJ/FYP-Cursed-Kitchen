using UnityEngine;

/// <summary>Bar made of LineRenderer points. Fewer points as the value drops. Works for stamina, HP...</summary>
[RequireComponent(typeof(LineRenderer))]
public class LineRendererBar : MonoBehaviour
{
    [Header("Source (optional). Or call SetFill() yourself, e.g. for HP.")]
    [SerializeField] private PlayerStamina stamina;

    [Header("Shape")]
    [SerializeField, Min(2)] private int totalPoints = 20;
    [SerializeField, Min(0.01f)] private float length = 1f;
    [SerializeField] private Vector3 direction = Vector3.right;
    [SerializeField, Min(0.001f)] private float width = 0.03f;

    [Header("Look")]
    [SerializeField] private Color fullColor = new Color(0.4f, 1f, 0.4f);
    [SerializeField] private Color emptyColor = new Color(1f, 0.3f, 0.2f);

    private LineRenderer line;

    private void Awake() => Setup();

    private void OnEnable()
    {
        if (stamina != null) stamina.Changed += SetFill;
    }

    private void OnDisable()
    {
        if (stamina != null) stamina.Changed -= SetFill;
    }

    private void Start()
    {
        SetFill(stamina != null ? stamina.Fill : 1f);
    }

    private void Setup()
    {
        if (line != null) return;

        line = GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.startWidth = line.endWidth = width;
    }

    public void SetFill(float fill)
    {
        Setup();
        fill = Mathf.Clamp01(fill);

        float exact = fill * (totalPoints - 1);
        int visible = Mathf.Clamp(Mathf.CeilToInt(exact) + 1, 2, totalPoints);

        line.positionCount = visible;
        Vector3 dir = direction.normalized;

        for (int i = 0; i < visible; i++)
        {
            // Last point sits exactly at the fill position so it shrinks smoothly.
            float t = Mathf.Min(i, exact) / (totalPoints - 1);
            line.SetPosition(i, dir * (length * t));
        }

        line.startColor = line.endColor = Color.Lerp(emptyColor, fullColor, fill);
        line.enabled = fill > 0.001f;
    }
}
