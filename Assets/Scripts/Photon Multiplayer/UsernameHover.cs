
using UnityEngine;
using UnityEngine.EventSystems;

public class UsernameHover : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    public GameObject ChangeIndicator;

    void Start()
    {
        ChangeIndicator.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        ChangeIndicator.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ChangeIndicator.SetActive(false);
    }
}
