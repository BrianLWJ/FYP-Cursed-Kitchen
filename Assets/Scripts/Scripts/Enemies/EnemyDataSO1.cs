
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Enemy Data")]
public class EnemyDataSO : ScriptableObject
{
    [Header("Identity")]
    public string enemyId;
    public string displayName = "Enemy";

    [Tooltip("Prefab with a script inheriting EnemyBase.")]
    public GameObject prefab;

    [Tooltip("Photon Resources path, e.g. Enemies/WeepingAngel")]
    public string resourcePath;

    [Header("Base Stats")]
    [Min(0f)] public float moveSpeed = 3.5f;
    [Min(0f)] public float detectionRange = 20f;
    [Min(0.3f)] public float catchDistance = 1.5f;

    [Header("Behaviour")]
    public bool isHostile = true;

    [Header("Informant Alert")]
    public bool canInvestigateInformant = true;

    [Min(0.1f)]
    public float alertRecheckInterval = 1f;

    [Min(0f)]
    public float alertInvestigationWait = 3f;

    [Range(0.1f, 1f)]
    public float alertMovementSpeedMultiplier = 0.8f;

    [Header("Spawning")]
    [Range(0f, 1f)] public float baseSpawnChance = 1f;
    [Min(0f)] public float minDistanceFromStart = 25f;

    public string Id =>
        string.IsNullOrWhiteSpace(enemyId) ? name : enemyId;
}
