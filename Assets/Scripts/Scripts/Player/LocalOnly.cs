using Photon.Pun;
using UnityEngine;

/// <summary>
/// Put on the ROOT of the Player prefab (next to the PhotonView).
/// Switches things off on copies of the player that belong to other people.
/// </summary>
public class LocalOnly : MonoBehaviourPun
{
    [SerializeField] private Behaviour[] behaviours;   // Interactor, PlayerStamina, PlayerInput...
    [SerializeField] private GameObject[] objects;

    private void Start()
    {
        if (photonView.IsMine) return;

        foreach (Behaviour b in behaviours)
            if (b != null) b.enabled = false;

        foreach (GameObject o in objects)
            if (o != null) o.SetActive(false);
    }
}
