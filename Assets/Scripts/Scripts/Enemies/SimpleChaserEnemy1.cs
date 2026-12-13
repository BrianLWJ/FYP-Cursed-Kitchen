
using UnityEngine;
using UnityEngine.AI;

public class SimpleChaserEnemy : EnemyBase
{
    [SerializeField, Min(0.1f)]
    private float attackCooldown = 2f;

    private NavMeshAgent agent;
    private float nextAttack;

    protected override void OnInit()
    {
        agent = GetComponent<NavMeshAgent>();

        ApplySpeed();
    }

    private void ApplySpeed()
    {
        if (agent != null)
            agent.speed = MoveSpeed;
    }

    protected override void Tick()
    {
        if (Target == null)
        {
            Stop();
            return;
        }

        Vector3 targetPosition = Target.transform.position;

        float distance = Vector3.Distance(
            transform.position,
            targetPosition
        );

        if (!IsHostile || distance > DetectionRange)
        {
            Stop();
            return;
        }

        MoveToward(targetPosition);

        if (distance <= Data.catchDistance &&
            Time.time >= nextAttack)
        {
            nextAttack = Time.time + attackCooldown;
            Target.Kill(Data.displayName);
        }
    }

    private void MoveToward(Vector3 position)
    {
        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.SetDestination(position);
            return;
        }

        Vector3 flat = new Vector3(
            position.x,
            transform.position.y,
            position.z
        );

        transform.position = Vector3.MoveTowards(
            transform.position,
            flat,
            MoveSpeed * Time.deltaTime
        );

        transform.LookAt(flat);
    }

    private void Stop()
    {
        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }
}
