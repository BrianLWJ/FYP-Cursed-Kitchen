
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(PhotonView))]
public class EnemyNetworkAuthority : MonoBehaviourPunCallbacks
{
    private NavMeshAgent agent;

    private bool wasMaster;

    public bool HasAuthority =>
        !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        UpdateAuthority();
    }

    public override void OnMasterClientSwitched(
        Photon.Realtime.Player newMasterClient)
    {
        UpdateAuthority();
    }

    private void Update()
    {
        bool isMaster = HasAuthority;

        if (isMaster != wasMaster)
            UpdateAuthority();
    }

    private void UpdateAuthority()
    {
        wasMaster = HasAuthority;

        if (agent == null)
            return;

        if (wasMaster)
        {
            if (!agent.enabled)
            {
                agent.enabled = true;

                if (NavMesh.SamplePosition(
                    transform.position,
                    out NavMeshHit hit,
                    3f,
                    NavMesh.AllAreas))
                {
                    agent.Warp(hit.position);
                }
            }
        }
        else
        {
            agent.enabled = false;
        }
    }
}
