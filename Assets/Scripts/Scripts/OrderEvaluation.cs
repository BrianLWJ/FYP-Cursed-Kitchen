using System.Collections.Generic;
using UnityEngine;

public class OrderEvaluation : MonoBehaviour
{
    [Tooltip("Keeps this GameObject (and its contents) alive across scene loads.")]
    [SerializeField] private bool persistAcrossScenes = true;

    [Header("Enemy Movement")]
    [SerializeField, Min(0f)]
    private float enemySpeedMultiplier = 1f;

    [Header("Enemy Detection")]
    [SerializeField, Min(0f)]
    private float enemyDetectionMultiplier = 1f;

    [Header("Enemy Spawning")]
    [Tooltip("Adds or subtracts a flat number of enemies from the minimum spawn amount.")]
    [SerializeField]
    private int minimumEnemyAdjustment = 0;

    [Tooltip("Maximum number of enemies allowed per map.")]
    [SerializeField, Min(0)]
    private int maximumEnemyLimit = 15;

    [Tooltip("Multiplier applied to individual enemy spawn chances.")]
    [SerializeField, Min(0f)]
    private float spawnRateMultiplier = 1f;

    [Header("Aggression Increments (per wrong dish)")]
    [Tooltip("How much to increase enemy speed multiplier for each wrong accepted dish.")]
    [SerializeField, Min(0f)]
    private float wrongDishSpeedIncrement = 0.1f;

    [Tooltip("How much to increase enemy detection multiplier for each wrong accepted dish.")]
    [SerializeField, Min(0f)]
    private float wrongDishDetectionIncrement = 0.1f;

    [Tooltip("How much to increase spawn rate multiplier for each wrong accepted dish.")]
    [SerializeField, Min(0f)]
    private float wrongDishSpawnRateIncrement = 0.1f;

    // Exposed read‑only properties for other systems (AI/spawner)
    public float EnemySpeedMultiplier => enemySpeedMultiplier;
    public float EnemyDetectionMultiplier => enemyDetectionMultiplier;
    public float SpawnRateMultiplier => spawnRateMultiplier;

    private static OrderEvaluation instance;
    public static OrderEvaluation Instance => instance;

    private void Awake()
    {
        if (persistAcrossScenes)
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            instance = this;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    /// <summary>
    /// Applies a flat adjustment to the minimum enemy count.
    /// Does not use percentages or modify the maximum count.
    /// </summary>
    public int GetMinimumEnemies(int baseAmount)
    {
        return Mathf.Max(0, baseAmount + minimumEnemyAdjustment);
    }

    /// <summary>
    /// Returns the maximum enemy count without percentage modification.
    /// </summary>
    public int GetMaxEnemies(int baseAmount)
    {
        return Mathf.Min(baseAmount, maximumEnemyLimit);
    }

    /// <summary>
    /// Applies the spawn rate multiplier to an enemy's individual weight.
    /// </summary>
    public float GetSpawnChance(float baseChance)
    {
        return Mathf.Max(0f, baseChance * spawnRateMultiplier);
    }

    /// <summary>
    /// Call this when a wrong dish is successfully accepted by a customer.
    /// Increases aggression multipliers, which will be read in the horror scene.
    /// </summary>
    public void ApplyWrongDishPenalty()
    {
        enemySpeedMultiplier = Mathf.Max(0f, enemySpeedMultiplier + wrongDishSpeedIncrement);
        enemyDetectionMultiplier = Mathf.Max(0f, enemyDetectionMultiplier + wrongDishDetectionIncrement);
        spawnRateMultiplier = Mathf.Max(0f, spawnRateMultiplier + wrongDishSpawnRateIncrement);
    }

    /// <summary>
    /// Optional: reset aggression back to baseline values (e.g. between runs).
    /// </summary>
    public void ResetAggression(
        float baseSpeedMultiplier,
        float baseDetectionMultiplier,
        float baseSpawnRateMultiplier)
    {
        enemySpeedMultiplier = Mathf.Max(0f, baseSpeedMultiplier);
        enemyDetectionMultiplier = Mathf.Max(0f, baseDetectionMultiplier);
        spawnRateMultiplier = Mathf.Max(0f, baseSpawnRateMultiplier);
    }
}