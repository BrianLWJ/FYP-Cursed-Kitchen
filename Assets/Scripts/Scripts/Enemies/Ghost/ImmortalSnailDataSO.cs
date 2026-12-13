
using UnityEngine;

[CreateAssetMenu(
    menuName = "Game/Enemies/Immortal Snail Data")]
public class ImmortalSnailDataSO : EnemyDataSO
{
    [Header("Immortal Snail")]
    [Min(1f)]
    public float ghostDetectionRange = 8f;

    [Min(0.1f)]
    public float ghostSpeed = 2f;

    [Min(0.1f)]
    public float attackCooldown = 3f;

    [Min(0.1f)]
    public float stoppingDistance = 1f;

    [Header("Chase")]
    public float loseSightSeconds = 5f;
}
