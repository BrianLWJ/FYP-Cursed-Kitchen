using UnityEngine;

public class HorrorSceneController : MonoBehaviour
{
    [Header("Music")]
    [SerializeField] private AudioClip horrorMusic;
    [SerializeField] private float crossfadeTime = 2f;

    private void Start()
    {
        if (AudioManager.Instance != null && horrorMusic != null)
        {
            AudioManager.Instance.CrossfadeMusic(horrorMusic, crossfadeTime);
        }
    }
}
