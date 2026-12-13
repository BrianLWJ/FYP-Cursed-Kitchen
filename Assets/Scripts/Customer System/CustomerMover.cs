using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class CustomerMover : MonoBehaviour
{
    [Header("Target Seat")]
    [SerializeField] private Transform targetSeat;

    [SerializeField] private float stopDistance = 0.2f;

    private NavMeshAgent agent;
    private bool arrived;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        if (targetSeat != null)
        {
            SetTargetSeat(targetSeat);
        }
    }

    public void SetTargetSeat(Transform seat)
    {
        targetSeat = seat;
        arrived = false;

        if (agent == null || seat == null)
            return;

        if (!agent.isOnNavMesh)
        {
            Debug.LogWarning(
                $"Customer '{name}' is not on a NavMesh.",
                this);
            return;
        }

        agent.stoppingDistance = stopDistance;
        agent.SetDestination(seat.position);
    }

    private void Update()
    {
        if (arrived || targetSeat == null || agent == null)
            return;

        if (!agent.pathPending &&
            agent.remainingDistance <= stopDistance &&
            (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f))
        {
            OnArrivedAtSeat();
        }
    }

    private void OnArrivedAtSeat()
    {
        arrived = true;
        agent.ResetPath();

        // Snap exactly to the seat position
        transform.position = targetSeat.position;

        // Face table
        Vector3 forward = targetSeat.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        Debug.Log(
            $"Customer '{name}' arrived at seat '{targetSeat.name}'.");
    }
}
