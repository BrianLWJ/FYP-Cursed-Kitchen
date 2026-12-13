using UnityEngine;

[CreateAssetMenu(
    fileName = "CookingProcess",
    menuName = "Food/Arcade Cooking/Process")]
public class CookingProcessSO : ScriptableObject
{
    public ItemData inputItem;
    public ItemData outputItem;

    [Min(0.1f)]
    public float duration = 1.5f;
}
