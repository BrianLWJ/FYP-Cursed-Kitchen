
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class NetworkDroppedItem : MonoBehaviour
{
    public Rigidbody Body { get; private set; }

    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private bool initialized;

    private void Awake()
    {
        Body = GetComponent<Rigidbody>();
    }

    public void SetAuthority(bool authoritative)
    {
        if (Body == null)
            return;

        Body.isKinematic = !authoritative;
    }

    public void ApplyNetworkState(
        Vector3 position,
        Quaternion rotation)
    {
        targetPosition = position;
        targetRotation = rotation;
        initialized = true;
    }

    private void Update()
    {
        if (!initialized)
            return;

        if (Body == null || !Body.isKinematic)
            return;

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            Time.deltaTime * 12f
        );

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            Time.deltaTime * 12f
        );
    }
}
