
using UnityEngine;

public class ChangeFace : MonoBehaviour
{
    [Header("Face Customization")]
    [SerializeField] private Material selectedFaceMaterial;

    public Material SelectedFaceMaterial =>
        selectedFaceMaterial;
}
