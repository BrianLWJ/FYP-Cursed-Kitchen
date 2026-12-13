
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Enemies/Informant Data")]
public class InformantDataSO : EnemyDataSO
{
    [Header("Enemy Alert")]
    [Min(1f)]
    public float broadcastRange = 30f;

    [Min(1f)]
    public float alertDuration = 12f;

    [Header("Combat")]
    [Min(0.1f)]
    public float attackCooldown = 2f;
}
