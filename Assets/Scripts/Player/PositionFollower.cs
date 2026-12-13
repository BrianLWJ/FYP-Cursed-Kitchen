using UnityEngine;

public class PositionFollower : MonoBehaviour
{
    public Transform target; // The target to follow
    public Vector3 Offset; // The offset from the target's position

    void Update()
    {
        if (target != null)
        {
            transform.position = target.position + Offset;
        }
    }
}
