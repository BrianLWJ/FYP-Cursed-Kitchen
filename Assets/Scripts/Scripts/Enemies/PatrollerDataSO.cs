
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Enemies/Patroller Data")]
public class PatrollerDataSO : EnemyDataSO
{
    [Header("Patrol")]
    [Min(1f)]
    public float patrolRadius = 25f;

    [Range(0.1f, 1f)]
    public float patrolSpeedMultiplier = 0.5f;

    [Min(0f)]
    public float waitMin = 1.5f;

    [Min(0f)]
    public float waitMax = 4f;

    [Header("Senses")]
    [Range(10f, 90f)]
    public float sightHalfAngle = 55f;

    [Min(0f)]
    public float eyeHeight = 1.5f;

    [Min(0f)]
    public float hearingRange = 4f;

    [Min(0f)]
    public float loseSightSeconds = 5f;

    [Tooltip("Walls and objects that block vision.")]
    public LayerMask obstructionMask = ~0;

    [Min(0.1f)]
    public float attackCooldown = 2f;
}
