
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Enemies/Weeping Angel Data")]
public class WeepingAngelDataSO : EnemyDataSO
{
    [Header("Weeping Angel")]
    [Tooltip("Half of the player's view angle.")]
    [Range(10f, 90f)]
    public float viewHalfAngle = 60f;

    [Min(1f)]
    public float maxSightDistance = 80f;

    [Tooltip("Walls, doors and props that block visibility.")]
    public LayerMask obstructionMask = ~0;

    [Min(0.1f)]
    public float attackCooldown = 2f;

    [Header("Chase")]
    public float loseSightSeconds = 5f;
}
