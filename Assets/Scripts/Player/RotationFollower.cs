using UnityEngine;

public class RotationFollower : MonoBehaviour
{
    public Transform target; // The target to follow

    void Update()
    {
        if (target != null)
        {
            transform.rotation = target.rotation;
        }
    }
}
