
using UnityEngine;

public class ChangeColor : MonoBehaviour
{
    [Header("Customization")]
    [SerializeField] private Color selectedColor = Color.orange;

    public Color SelectedColor => selectedColor;
}
