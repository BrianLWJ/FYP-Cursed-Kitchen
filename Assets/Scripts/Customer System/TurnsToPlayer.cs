using UnityEngine;
using Photon.Pun;

public class TurnsToPlayer : MonoBehaviourPun
{
    [Header("Rotation Settings")]
    [SerializeField] private bool onlyRotateForOthers = false;
    [SerializeField] private bool lockVerticalRotation = false;
    [SerializeField] private bool reverse180Rotation = false;

    private Transform targetCamera;

    private void LateUpdate()
    {
        // Find the local player's camera.
        if (targetCamera == null)
        {
            Camera mainCamera = Camera.main;

            if (mainCamera != null)
                targetCamera = mainCamera.transform;
        }

        if (targetCamera == null)
            return;

        // Optionally prevent the local player from seeing their own object rotate.
        if (onlyRotateForOthers && photonView.IsMine)
            return;

        Vector3 direction = targetCamera.position - transform.position;

        if (lockVerticalRotation)
            direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);

        // Rotate 180 degrees around the Y axis.
        if (reverse180Rotation)
            targetRotation *= Quaternion.Euler(0f, 180f, 0f);

        transform.rotation = targetRotation;
    }
}