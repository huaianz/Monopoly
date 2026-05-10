using UnityEngine;
using UnityEngine.Audio;
using System;

public enum LoopMode
{
    ListLoop,
    SingleLoop
}

public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    [Header("BGM Settings")]
    [SerializeField] private AudioClip[] bgmClips;
    [SerializeField] private AudioMixerGroup audioMixerGroup;
    [SerializeField, Range(0f, 1f)] private float defaultVolume = 0.5f;
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private LoopMode defaultLoopMode = LoopMode.ListLoop;
    [SerializeField] private float crossFadeDuration = 1f;

    [Header("References")]
    [SerializeField] private AudioSource mainAudioSource;
    [SerializeField] private AudioSource fadeAudioSource;

    public int CurrentClipIndex { get; private set; }
    public string CurrentClipName => bgmClips != null && CurrentClipIndex < bgmClips.Length
        ? bgmClips[CurrentClipIndex].name
        : string.Empty;
    public bool IsPlaying => mainAudioSource.isPlaying;
    public float Volume { get; private set; }
    public LoopMode CurrentLoopMode { get; private set; }
    public int TotalClips => bgmClips?.Length ?? 0;

    public event Action OnClipChanged;
    public event Action<bool> OnPlayStateChanged;
    public event Action<float> OnVolumeChanged;
    public event Action<LoopMode> OnLoopModeChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeAudioSources();
    }

    private void Start()
    {
        Volume = defaultVolume;
        CurrentLoopMode = defaultLoopMode;
        SetVolume(Volume);

        if (playOnStart && bgmClips != null && bgmClips.Length > 0)
        {
            Play(0);
        }
    }

    private void Update()
    {
        if (IsPlaying && !mainAudioSource.loop)
        {
            if (mainAudioSource.time >= mainAudioSource.clip.length - 0.1f)
            {
                HandleClipEnd();
            }
        }
    }

    private void InitializeAudioSources()
    {
        if (mainAudioSource == null)
        {
            mainAudioSource = gameObject.AddComponent<AudioSource>();
            mainAudioSource.playOnAwake = false;
            mainAudioSource.loop = false;
        }

        if (fadeAudioSource == null)
        {
            fadeAudioSource = gameObject.AddComponent<AudioSource>();
            fadeAudioSource.playOnAwake = false;
            fadeAudioSource.loop = false;
        }

        if (audioMixerGroup != null)
        {
            mainAudioSource.outputAudioMixerGroup = audioMixerGroup;
            fadeAudioSource.outputAudioMixerGroup = audioMixerGroup;
        }
    }

    public void Play(int index)
    {
        if (bgmClips == null || bgmClips.Length == 0) return;
        if (index < 0 || index >= bgmClips.Length) return;

        CurrentClipIndex = index;
        PlayClipWithFade(bgmClips[index]);
        OnClipChanged?.Invoke();
    }

    public void Play()
    {
        if (bgmClips == null || bgmClips.Length == 0) return;

        mainAudioSource.UnPause();
        OnPlayStateChanged?.Invoke(true);
    }

    public void Pause()
    {
        mainAudioSource.Pause();
        OnPlayStateChanged?.Invoke(false);
    }

    public void Stop()
    {
        mainAudioSource.Stop();
        fadeAudioSource.Stop();
        OnPlayStateChanged?.Invoke(false);
    }

    public void TogglePlayPause()
    {
        if (IsPlaying)
            Pause();
        else
            Play();
    }

    public void Next()
    {
        if (bgmClips == null || bgmClips.Length == 0) return;

        int nextIndex = CurrentClipIndex + 1;
        if (nextIndex >= bgmClips.Length)
            nextIndex = 0;

        Play(nextIndex);
    }

    public void Previous()
    {
        if (bgmClips == null || bgmClips.Length == 0) return;

        int prevIndex = CurrentClipIndex - 1;
        if (prevIndex < 0)
            prevIndex = bgmClips.Length - 1;

        Play(prevIndex);
    }

    public void SetVolume(float volume)
    {
        Volume = Mathf.Clamp01(volume);
        mainAudioSource.volume = Volume;
        OnVolumeChanged?.Invoke(Volume);
    }

    public void SetLoopMode(LoopMode loopMode)
    {
        CurrentLoopMode = loopMode;
        mainAudioSource.loop = loopMode == LoopMode.SingleLoop;
        OnLoopModeChanged?.Invoke(CurrentLoopMode);
    }

    public void ToggleLoopMode()
    {
        SetLoopMode(CurrentLoopMode == LoopMode.ListLoop ? LoopMode.SingleLoop : LoopMode.ListLoop);
    }

    private void PlayClipWithFade(AudioClip clip)
    {
        if (crossFadeDuration <= 0f)
        {
            mainAudioSource.clip = clip;
            mainAudioSource.loop = CurrentLoopMode == LoopMode.SingleLoop;
            mainAudioSource.Play();
            OnPlayStateChanged?.Invoke(true);
            return;
        }

        StopAllCoroutines();
        StartCoroutine(CrossFadeCoroutine(clip));
    }

    private System.Collections.IEnumerator CrossFadeCoroutine(AudioClip newClip)
    {
        float timer = 0f;
        float startVolume = mainAudioSource.volume;

        fadeAudioSource.clip = mainAudioSource.clip;
        fadeAudioSource.time = mainAudioSource.time;
        fadeAudioSource.volume = startVolume;
        fadeAudioSource.Play();

        mainAudioSource.clip = newClip;
        mainAudioSource.loop = CurrentLoopMode == LoopMode.SingleLoop;
        mainAudioSource.volume = 0f;
        mainAudioSource.Play();

        while (timer < crossFadeDuration)
        {
            timer += Time.deltaTime;
            float progress = timer / crossFadeDuration;

            fadeAudioSource.volume = Mathf.Lerp(startVolume, 0f, progress);
            mainAudioSource.volume = Mathf.Lerp(0f, Volume, progress);

            yield return null;
        }

        fadeAudioSource.Stop();
        mainAudioSource.volume = Volume;
        OnPlayStateChanged?.Invoke(true);
    }

    private void HandleClipEnd()
    {
        if (CurrentLoopMode == LoopMode.SingleLoop)
        {
            mainAudioSource.time = 0f;
            mainAudioSource.Play();
        }
        else
        {
            Next();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}