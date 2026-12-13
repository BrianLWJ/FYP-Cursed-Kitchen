using UnityEngine;
using System.Collections;
using System.Collections.Generic;
public class Entity : MonoBehaviour
{
    [SerializeField] private float StartingHealth;
    private float health;

    public float Health
    {
        get
        {
            return health;
        }
        set
        {
            health = value;
            Debug.Log(health);

            if (health <= 0f)
            {
                Destroy(gameObject);    //Object Pooling Edit if Needed
            }
        }
    }
    void Start()
    {
        Health = StartingHealth;
    }
}
