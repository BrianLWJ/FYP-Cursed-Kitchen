using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ArcadeCookingStation))]
public class CookingStationVisuals : MonoBehaviour
{
    public enum StationVisualType
    {
        None,
        ChoppingBoard,
        Grill,
        Assembler
    }

    [System.Serializable]
    public class ItemVisual
    {
        public ItemData item;

        [Tooltip("Model-only prefab. No WorldItem, Collider, Rigidbody or PhotonView.")]
        public GameObject visualPrefab;

        public Vector3 localPosition = Vector3.zero;
        public Vector3 localRotation = Vector3.zero;
        public Vector3 localScale = Vector3.one;
    }

    [Header("Display")]
    [SerializeField] private Transform displayPoint;

    [Tooltip("Optional individual positions for assembly ingredients.")]
    [SerializeField] private Transform[] ingredientPoints;

    [Tooltip("Used when an ingredient has no individual display point.")]
    [SerializeField]
    private Vector3 ingredientSpacing = new Vector3(0.15f, 0f, 0f);

    [Header("Visual Mappings")]
    [SerializeField]
    private List<ItemVisual> itemVisuals = new List<ItemVisual>();

    [Header("Station Visual Type")]
    [Tooltip("Controls which special visuals this station uses.")]
    [SerializeField] private StationVisualType stationVisualType = StationVisualType.None;

    [Header("Chopping Board - Knife Animation")]
    [SerializeField] private Animator knifeAnimator;
    [SerializeField] private string knifeChopStateName = "Knife_Chop";
    [SerializeField] private bool loopChopAnimation = true;
    [SerializeField] private AudioSource choppingAudioSource; // 2D or 3D
    [SerializeField] private AudioClip knifeChopClip;

    [Header("Grill - Fire Effect")]
    [Tooltip("Particle system or looping VFX for fire. Enabled while processing.")]
    [SerializeField] private ParticleSystem grillFireEffect;
    [SerializeField] private AudioSource grillFireAudioSource;

    [Header("Assembler - Poof Effect")]
    [Tooltip("One-shot particle system to spawn when a dish completes.")]
    [SerializeField] private ParticleSystem assemblerPoofPrefab;
    [SerializeField] private Transform assemblerPoofPoint;

    [Header("Completion Sound")]
    [SerializeField] private AudioSource completionAudioSource;
    [SerializeField] private AudioClip completionDingClip;

    private ArcadeCookingStation station;

    private readonly List<GameObject> spawnedVisuals = new List<GameObject>();
    private readonly List<string> displayedIds = new List<string>();
    private readonly List<string> desiredIds = new List<string>();

    private bool wasReady;
    private bool initialized;
    private bool wasProcessing;

    private void Awake()
    {
        station = GetComponent<ArcadeCookingStation>();
    }

    private void LateUpdate()
    {
        // 1) Handle ingredient / dish visuals (existing behavior)
        desiredIds.Clear();

        if (station.HasReadyOutput)
        {
            if (!string.IsNullOrEmpty(station.OutputItemId))
                desiredIds.Add(station.OutputItemId);
        }
        else
        {
            foreach (string id in station.IngredientIds)
                desiredIds.Add(id);
        }

        bool changed =
            !initialized ||
            wasReady != station.HasReadyOutput ||
            displayedIds.Count != desiredIds.Count;

        if (!changed)
        {
            for (int i = 0; i < desiredIds.Count; i++)
            {
                if (desiredIds[i] != displayedIds[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        if (initialized && !wasReady && station.HasReadyOutput && completionAudioSource != null && completionDingClip != null)
        {
            completionAudioSource.PlayOneShot(completionDingClip);
        }

        if (changed)
            RebuildVisuals();

        // 2) Processor / Assembler special visuals
        UpdateSpecialVisuals();
    }

    private void RebuildVisuals()
    {
        ClearVisuals();

        initialized = true;
        wasReady = station.HasReadyOutput;

        displayedIds.Clear();
        displayedIds.AddRange(desiredIds);

        Transform origin = displayPoint != null
            ? displayPoint
            : transform;

        for (int i = 0; i < desiredIds.Count; i++)
        {
            string id = desiredIds[i];

            ItemVisual settings = itemVisuals.Find(
                entry =>
                    entry != null &&
                    entry.item != null &&
                    entry.item.Id == id);

            if (settings == null ||
                settings.visualPrefab == null)
            {
                Debug.LogWarning(
                    $"[{name}] No station visual mapped for '{id}'.",
                    this);

                continue;
            }

            Transform parent = origin;
            Vector3 spacing = Vector3.zero;

            // Finished items use the main DisplayPoint.
            if (!station.HasReadyOutput)
            {
                if (ingredientPoints != null &&
                    i < ingredientPoints.Length &&
                    ingredientPoints[i] != null)
                {
                    parent = ingredientPoints[i];
                }
                else
                {
                    spacing = ingredientSpacing * i;
                }
            }

            GameObject visual = Instantiate(
                settings.visualPrefab,
                parent,
                false);

            visual.transform.localPosition =
                settings.localPosition + spacing;

            visual.transform.localRotation =
                Quaternion.Euler(settings.localRotation);

            visual.transform.localScale =
                settings.localScale;

            spawnedVisuals.Add(visual);
        }
    }

    private void ClearVisuals()
    {
        foreach (GameObject visual in spawnedVisuals)
        {
            if (visual == null)
                continue;

            visual.SetActive(false);
            Destroy(visual);
        }

        spawnedVisuals.Clear();
    }

    private void OnDisable()
    {
        ClearVisuals();
        displayedIds.Clear();
        initialized = false;

        // Stop any ongoing effects
        if (knifeAnimator != null)
            knifeAnimator.speed = 0f;

        if (grillFireEffect != null)
            grillFireEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>
    /// Handles additional visuals based on station type (chopping board, grill, assembler).
    /// </summary>
    private void UpdateSpecialVisuals()
    {
        // Chopping board and grill rely on Processor behavior
        switch (stationVisualType)
        {
            case StationVisualType.ChoppingBoard:
                UpdateKnifeAnimation();
                break;

            case StationVisualType.Grill:
                UpdateGrillFire();
                break;

            case StationVisualType.Assembler:
                UpdateAssemblerPoof();
                break;

            case StationVisualType.None:
            default:
                // No special visuals
                break;
        }
    }

    /// Knife animation for chopping boards while processing.

    private bool knifeWasProcessing;

    private void UpdateKnifeAnimation()
    {
        if (knifeAnimator == null)
            return;

        bool isProcessing = station.IsProcessing;

        knifeAnimator.SetBool("IsCutting", isProcessing);

        // On transition from not processing → processing, play chop sound
        if (isProcessing && !knifeWasProcessing)
        {
            if (choppingAudioSource != null && knifeChopClip != null)
                choppingAudioSource.PlayOneShot(knifeChopClip);
        }

        knifeWasProcessing = isProcessing;
    }

    /// <summary>
    /// Fire effect for grill while processing.
    /// </summary>
    private void UpdateGrillFire()
    {
        if (grillFireEffect == null)
            return;

        bool isProcessing = station.IsProcessing;

        if (grillFireAudioSource != null)
        {
            if (isProcessing && !grillFireAudioSource.isPlaying)
                grillFireAudioSource.Play();
            else if (!isProcessing && grillFireAudioSource.isPlaying)
                grillFireAudioSource.Stop();
        }

        if (isProcessing)
        {
            if (!grillFireEffect.isPlaying)
                grillFireEffect.Play();
        }
        else
        {
            if (grillFireEffect.isPlaying)
                grillFireEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// <summary>
    /// One-shot poof when assembler creates a dish (transition to Ready).
    /// </summary>
    private void UpdateAssemblerPoof()
    {
        // We want to detect the moment the station becomes Ready.
        // Use HasReadyOutput + a small state machine.

        bool isProcessingNow = station.IsProcessing;
        bool isReadyNow = station.HasReadyOutput;

        // Detect Processing -> Ready transition
        if (wasProcessing && isReadyNow)
        {
            TriggerAssemblerPoof();
        }

        wasProcessing = isProcessingNow;
    }

    private void TriggerAssemblerPoof()
    {
        if (assemblerPoofPrefab == null)
            return;

        Transform spawnPoint = assemblerPoofPoint != null
            ? assemblerPoofPoint
            : (displayPoint != null ? displayPoint : transform);

        ParticleSystem ps = Instantiate(
            assemblerPoofPrefab,
            spawnPoint.position,
            spawnPoint.rotation);

        ps.Play();

        // Auto-destroy when done
        Destroy(ps.gameObject, ps.main.duration + ps.main.startLifetime.constantMax + 0.5f);
    }
}