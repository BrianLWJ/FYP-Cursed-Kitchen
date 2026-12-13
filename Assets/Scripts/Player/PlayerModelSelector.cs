using UnityEngine;

public class PlayerModelSelector : MonoBehaviour
{
    [Header("Model Variants")]
    [SerializeField] private GameObject[] models; // children under PlayerVisuals

    private Animator activeAnimator;
    public Animator ActiveAnimator => activeAnimator;

    private int activeIndex = -1;

    /// <summary>
    /// Call this when you know which model index this player should use.
    /// </summary>
    public void ApplyModel(int modelIndex)
    {
        if (models == null || models.Length == 0)
        {
            Debug.LogWarning("[PlayerModelSelector] No models assigned.", this);
            return;
        }

        if (modelIndex < 0 || modelIndex >= models.Length)
            modelIndex = 0;

        activeIndex = modelIndex;
        activeAnimator = null;

        for (int i = 0; i < models.Length; i++)
        {
            bool enable = (i == modelIndex);
            if (models[i] != null)
            {
                models[i].SetActive(enable);

                if (enable)
                    activeAnimator = models[i].GetComponent<Animator>();
            }
        }

        if (activeAnimator == null)
        {
            Debug.LogWarning("[PlayerModelSelector] Active model has no Animator.", this);
        }
    }

    private void Awake()
    {
        // Fallback: if you don't explicitly call ApplyModel yet, use the first active one
        if (activeAnimator == null && models != null && models.Length > 0)
        {
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i] != null && models[i].activeSelf)
                {
                    activeIndex = i;
                    activeAnimator = models[i].GetComponent<Animator>();
                    break;
                }
            }
        }
    }
}