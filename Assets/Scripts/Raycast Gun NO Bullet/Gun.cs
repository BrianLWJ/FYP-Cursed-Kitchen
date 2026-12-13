using UnityEngine;
using UnityEngine.Events;

public class Gun : MonoBehaviour
{
    [Header("Custom Gun Configurations")]
    public UnityEvent OnShoot;
    public float FireCD;
    [Tooltip("Semi unchecked or Auto Checked")]
    public bool Auto;
    private float currentCD;

    void Start()
    {
        currentCD = FireCD;
    }

    void Update()
    {
        if (Auto)
        {
            if (Input.GetMouseButton(0))
            {
                if (currentCD <= 0f)
                {
                    OnShoot?.Invoke();
                    currentCD = FireCD;
                }
            }
        }
        else
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (currentCD <= 0f)
                {
                    OnShoot?.Invoke();
                    currentCD = FireCD;
                }
            }
        }
        currentCD -= Time.deltaTime;
    }
}
