using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class PickupAudio : MonoBehaviour
{
    [Header("SFX")]
    [SerializeField] private AudioClip pickupClip;

    [Tooltip("If true, will use a local AudioSource on this object (3D). " +
             "If false, will use AudioManager (2D UI-style sound).")]
    [SerializeField] private bool useLocalSource = true;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        if (useLocalSource)
        {
            // Configure for 3D pickup sound
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 1f; // 3D
        }
    }

    /// <summary>
    /// Call this from your pickup logic when the item is successfully taken.
    /// </summary>
    public void PlayPickupSound()
    {
        if (pickupClip == null)
            return;

        if (useLocalSource && audioSource != null)
        {
            audioSource.PlayOneShot(pickupClip);
        }
        else if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(pickupClip);
        }
    }
}

