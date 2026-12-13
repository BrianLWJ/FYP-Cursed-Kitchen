using UnityEngine;

public class CustomerSeat : MonoBehaviour
{
    [Tooltip("Optional: which table this seat belongs to.")]
    public Transform table;

    public bool IsOccupied { get; private set; }

    public void SetOccupied(bool value)
    {
        IsOccupied = value;
    }
}
