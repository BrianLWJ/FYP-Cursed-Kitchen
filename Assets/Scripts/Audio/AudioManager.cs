using System.Collections;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Music Sources (for crossfade)")]
    [SerializeField] private AudioSource musicSourceA;
    [SerializeField] private AudioSource musicSourceB;

    [Header("SFX Sources")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource[] loopingSfxSources;

    private AudioSource _currentMusicSource;
    private AudioSource _nextMusicSource;
    private Coroutine _crossfadeRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        _currentMusicSource = musicSourceA;
        _nextMusicSource = musicSourceB;
    }

    // -------- SFX --------

    public void PlaySFX(AudioClip clip)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip); // Mixer SFX group controls loudness
    }

    public void PlayLoopingSFX(AudioClip clip, int channel)
    {
        if (loopingSfxSources == null ||
            channel < 0 ||
            channel >= loopingSfxSources.Length)
            return;

        var src = loopingSfxSources[channel];
        if (src == null) return;

        if (src.clip == clip && src.isPlaying) return;

        src.Stop();
        src.clip = clip;
        src.loop = true;
        src.volume = 1f; // let Mixer attenuate, not script
        src.Play();
    }

    public void StopLoopingSFX(int channel)
    {
        if (loopingSfxSources == null ||
            channel < 0 ||
            channel >= loopingSfxSources.Length)
            return;

        var src = loopingSfxSources[channel];
        if (src == null) return;

        src.Stop();
        src.clip = null;
    }

    // -------- Music --------

    public void PlayMusicImmediate(AudioClip clip)
    {
        if (clip == null || _currentMusicSource == null) return;

        _currentMusicSource.Stop();
        _currentMusicSource.clip = clip;
        _currentMusicSource.loop = true;
        _currentMusicSource.volume = 1f; // Mixer controls loudness
        _currentMusicSource.Play();
    }

    public void CrossfadeMusic(AudioClip newClip, float fadeTime = 1.5f)
    {
        if (newClip == null ||
            _currentMusicSource == null ||
            _nextMusicSource == null)
            return;

        if (_currentMusicSource.clip == newClip && _currentMusicSource.isPlaying)
            return;

        if (_crossfadeRoutine != null)
            StopCoroutine(_crossfadeRoutine);

        _crossfadeRoutine = StartCoroutine(CrossfadeRoutine(newClip, fadeTime));
    }

    private IEnumerator CrossfadeRoutine(AudioClip newClip, float fadeTime)
    {
        float targetVolume = 1f; // full; Mixer will reduce if needed

        _nextMusicSource.clip = newClip;
        _nextMusicSource.loop = true;
        _nextMusicSource.volume = 0f;
        _nextMusicSource.Play();

        float t = 0f;
        float startVolCurrent = _currentMusicSource.volume;

        while (t < fadeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fadeTime);

            _currentMusicSource.volume = Mathf.Lerp(startVolCurrent, 0f, k);
            _nextMusicSource.volume = Mathf.Lerp(0f, targetVolume, k);

            yield return null;
        }

        _currentMusicSource.Stop();

        var temp = _currentMusicSource;
        _currentMusicSource = _nextMusicSource;
        _nextMusicSource = temp;

        _currentMusicSource.volume = targetVolume;
        _nextMusicSource.volume = 0f;

        _crossfadeRoutine = null;
    }
}