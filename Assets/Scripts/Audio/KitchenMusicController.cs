using System.Collections;
using UnityEngine;

public class KitchenMusicController : MonoBehaviour
{
    [SerializeField] private AudioClip[] kitchenTracks;
    [SerializeField] private float crossfadeTime = 2f;

    private int currentIndex;
    private bool running;

    private void Start()
    {
        if (kitchenTracks == null || kitchenTracks.Length == 0)
            return;

        running = true;
        StartCoroutine(PlaylistLoop());
    }

    private IEnumerator PlaylistLoop()
    {
        AudioManager.Instance.CrossfadeMusic(kitchenTracks[currentIndex], crossfadeTime);

        while (running)
        {
            AudioClip current = kitchenTracks[currentIndex];
            if (current == null)
            {
                yield return null;
                continue;
            }

            // Wait until near the end of the track
            float waitTime = Mathf.Max(0f, current.length - crossfadeTime);
            yield return new WaitForSeconds(waitTime);

            currentIndex = (currentIndex + 1) % kitchenTracks.Length;
            AudioManager.Instance.CrossfadeMusic(kitchenTracks[currentIndex], crossfadeTime);
        }
    }

    private void OnDisable()
    {
        running = false;
    }
}
