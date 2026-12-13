using UnityEngine;

public class RoomDoors : MonoBehaviour
{
    public enum Direction
    {
        North,
        South,
        East,
        West
    }

    [Header("Door Mode")]
    [Tooltip("OFF: the door objects are doors. They are enabled when a connection is open.\n" +
             "ON: the door objects BLOCK the opening. They are disabled when a connection is open " +
             "and enabled everywhere that is closed.")]
    [SerializeField] private bool doorsBlockOpening = false;

    [Header("Door GameObjects")]
    [SerializeField] private GameObject northDoor;
    [SerializeField] private GameObject southDoor;
    [SerializeField] private GameObject eastDoor;
    [SerializeField] private GameObject westDoor;

    public bool DoorsBlockOpening => doorsBlockOpening;

    /// <summary>Lets the map generator force blocker mode on or off.</summary>
    public void SetBlockerMode(bool value)
    {
        doorsBlockOpening = value;
    }

    /// <param name="enabled">true = this side is OPEN (connected), false = this side is CLOSED.</param>
    public void SetDoor(Direction direction, bool enabled)
    {
        GameObject door = GetDoor(direction);

        if (door != null)
            door.SetActive(doorsBlockOpening ? !enabled : enabled);
    }

    public void CloseAllDoors()
    {
        SetDoor(Direction.North, false);
        SetDoor(Direction.South, false);
        SetDoor(Direction.East, false);
        SetDoor(Direction.West, false);
    }

    private GameObject GetDoor(Direction direction)
    {
        switch (direction)
        {
            case Direction.North: return northDoor;
            case Direction.South: return southDoor;
            case Direction.East: return eastDoor;
            case Direction.West: return westDoor;
            default: return null;
        }
    }
}