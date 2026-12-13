using UnityEngine;
using Photon.Pun;

public class PlayerMirror : MonoBehaviourPun
{
    [SerializeField] private Camera playerCam;

    private void Start()
    {
        if (photonView.IsMine)
        {
            BigMirror.LocalPlayerCamera = playerCam;
        }
        else
        {
            playerCam.enabled = false;

            var al = playerCam.GetComponent<AudioListener>();
            if (al != null)
                al.enabled = false;
        }
    }
}