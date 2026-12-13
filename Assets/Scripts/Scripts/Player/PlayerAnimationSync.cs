using System.Collections;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class PlayerAnimationSync : MonoBehaviourPun, IPunObservable
{
    [SerializeField] private Animator characterAnimator;
    [SerializeField, Min(0.01f)] private float pingBoolDuration = 0.1f;

    private static readonly int IsMoving = Animator.StringToHash("IsMoving");
    private static readonly int IsAirborne = Animator.StringToHash("IsAirborne");
    private static readonly int Jump = Animator.StringToHash("jump");
    private static readonly int Ping = Animator.StringToHash("Ping");

    private Coroutine pingResetRoutine;

    public void PlayJump()
    {
        if (PhotonNetwork.InRoom && !photonView.IsMine)
            return;

        if (characterAnimator != null)
            characterAnimator.SetTrigger(Jump);

        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(RpcPlayJumpAnimation), RpcTarget.Others);
    }

    public void PlayPing()
    {
        if (PhotonNetwork.InRoom && !photonView.IsMine)
            return;

        PlayPingLocally();

        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(RpcPlayPingAnimation), RpcTarget.Others);
    }

    [PunRPC]
    private void RpcPlayJumpAnimation(PhotonMessageInfo info)
    {
        if (info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr ||
            characterAnimator == null)
        {
            return;
        }

        // Start the gesture before the next movement update arrives.
        characterAnimator.SetBool(IsAirborne, true);
        characterAnimator.SetTrigger(Jump);
    }

    [PunRPC]
    private void RpcPlayPingAnimation(PhotonMessageInfo info)
    {
        if (info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr)
        {
            return;
        }

        PlayPingLocally();
    }

    private void PlayPingLocally()
    {
        if (characterAnimator == null)
            return;

        if (pingResetRoutine != null)
            StopCoroutine(pingResetRoutine);

        characterAnimator.SetBool(Ping, true);
        pingResetRoutine = StartCoroutine(ResetPingBool());
    }

    private IEnumerator ResetPingBool()
    {
        yield return new WaitForSeconds(pingBoolDuration);

        if (characterAnimator != null)
            characterAnimator.SetBool(Ping, false);

        pingResetRoutine = null;
    }

    public void OnPhotonSerializeView(
        PhotonStream stream,
        PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(characterAnimator != null &&
                            characterAnimator.GetBool(IsMoving));
            stream.SendNext(characterAnimator != null &&
                            characterAnimator.GetBool(IsAirborne));
        }
        else
        {
            bool moving = (bool)stream.ReceiveNext();
            bool airborne = (bool)stream.ReceiveNext();

            if (characterAnimator == null)
                return;

            characterAnimator.SetBool(IsMoving, moving);
            characterAnimator.SetBool(IsAirborne, airborne);
        }
    }
}