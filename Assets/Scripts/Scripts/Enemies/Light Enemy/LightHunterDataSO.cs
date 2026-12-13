
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Enemies/Light Hunter Data")]
public class LightHunterDataSO : EnemyDataSO
{
    [Header("Light Hunter")]
    [Min(1f)]
    public float lightDetectionRange = 25f;

    [Min(0.1f)]
    public float loseTargetTime = 5f;

    [Min(0.1f)]
    public float attackCooldown = 2f;
}
