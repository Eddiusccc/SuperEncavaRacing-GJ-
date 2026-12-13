using System;
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;
using UnityEngine.Audio;
using DG.Tweening;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Referencia al AudioMixer")]
    public AudioMixer audioMixer;

    [Header("Sonidos (SFX y efectos)")]
    public Sound[] sounds;

    [Header("Música (playlist)")]
    public Sound[] playlist;
    public float fadeTransition = 1.5f;
    [HideInInspector] public int currentPlaylistIndex = 0;

    [Header("Configuración")]
    public bool dontDestroyOnLoad = true;
    public int sfxPoolSize = 16;
    public float sfx3DMinDistance = 3f;
    public float sfx3DMaxDistance = 40f;

    [Header("Motor del autobús")]
    [Range(0.5f, 2f)] public float enginePitchAtIdle = 0.8f;
    [Range(0.5f, 3f)] public float enginePitchAtMaxSpeed = 1.65f;

    // Búsqueda rápida por nombre
    private readonly Dictionary<string, Sound> _soundsDict = new Dictionary<string, Sound>();
    private readonly Dictionary<string, Sound> _playlistDict = new Dictionary<string, Sound>();
    private readonly HashSet<string> _missingSfxWarnings = new HashSet<string>();

    // Pool de fuentes para SFX simultáneos
    private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
    private int _nextSfxSource;
    private AudioSource _musicSourceA;
    private AudioSource _musicSourceB;
    private AudioSource _activeMusicSource;
    private AudioSource _busEngineSource;
    private Sound _busEngineSound;
    private int _lastPassengerRewardFrame = -1;

    private void Awake()
    {
        // Singleton con DontDestroyOnLoad (no se reinicia al cambiar escena)
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (dontDestroyOnLoad)
            DontDestroyOnLoad(gameObject);

        InitializeDictionaries();
        SetupMusicSources();
        SetupBusEngineSource();
        CreateSFXPool();

        // Aplicar ajustes guardados al iniciar
        AudioSettingsManager.Instance?.ApplySavedSettings();
    }

    private void InitializeDictionaries()
    {
        _soundsDict.Clear();
        _playlistDict.Clear();

        if (sounds != null)
            foreach (var s in sounds)
                if (s != null && !string.IsNullOrEmpty(s.name) && !_soundsDict.ContainsKey(s.name))
                    _soundsDict[s.name] = s;

        if (playlist != null)
            foreach (var s in playlist)
                if (s != null && !string.IsNullOrEmpty(s.name) && !_playlistDict.ContainsKey(s.name))
                    _playlistDict[s.name] = s;
    }

    private void SetupMusicSources()
    {
        _musicSourceA = CreateMusicSource("MusicSource A");
        _musicSourceB = CreateMusicSource("MusicSource B");
    }

    private AudioSource CreateMusicSource(string sourceName)
    {
        var sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        var source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.outputAudioMixerGroup = GetMixerGroup("Music");
        return source;
    }

    private void ConfigureMusicSource(AudioSource source, Sound sound)
    {
        source.clip = sound.clip;
        source.volume = sound.volume;
        source.pitch = sound.pitch;
        source.loop = sound.isLoop;
        source.outputAudioMixerGroup = sound.outputGroup != null
            ? sound.outputGroup
            : GetMixerGroup("Music");
    }

    private void SetupBusEngineSource()
    {
        var sourceObject = new GameObject("BusEngineSource");
        sourceObject.transform.SetParent(transform, false);
        _busEngineSource = sourceObject.AddComponent<AudioSource>();
        _busEngineSource.playOnAwake = false;
        _busEngineSource.loop = true;
        _busEngineSource.spatialBlend = 1f;
        _busEngineSource.minDistance = sfx3DMinDistance;
        _busEngineSource.maxDistance = Mathf.Max(sfx3DMinDistance, sfx3DMaxDistance);
        _busEngineSource.rolloffMode = AudioRolloffMode.Logarithmic;
        _busEngineSource.enabled = false;
    }

    void OnEnable()
    {
        EventBus.Subscribe<RunFinished>(OnRunFinished);
        EventBus.Subscribe<NewHighScore>(OnNewHighScore);
        EventBus.Subscribe<UpgradeBought>(OnUpgradeBought);
        EventBus.Subscribe<FareDelivered>(OnFareDelivered);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<RunFinished>(OnRunFinished);
        EventBus.Unsubscribe<NewHighScore>(OnNewHighScore);
        EventBus.Unsubscribe<UpgradeBought>(OnUpgradeBought);
        EventBus.Unsubscribe<FareDelivered>(OnFareDelivered);
    }

    private void CreateSFXPool()
    {
        _sfxPool.Clear();
        for (int i = 0; i < Mathf.Max(1, sfxPoolSize); i++)
        {
            var sourceObject = new GameObject($"SFXSource {i + 1}");
            sourceObject.transform.SetParent(transform, false);
            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.outputAudioMixerGroup = GetMixerGroup("SFX");
            source.enabled = false;
            _sfxPool.Add(source);
        }
    }

    private AudioMixerGroup GetMixerGroup(string groupName)
    {
        if (audioMixer == null) return null;
        var groups = audioMixer.FindMatchingGroups(groupName);
        return groups.Length > 0 ? groups[0] : null;
    }

    // ================= SFX =================

    /// <summary> Reproduce un SFX 2D (UI, botones, etc.) </summary>
    public void PlaySFX(string name)
    {
        if (string.IsNullOrEmpty(name) || !_soundsDict.TryGetValue(name, out var sound) || sound == null || sound.clip == null)
        {
            WarnMissingSFX(name);
            return;
        }

        var source = GetFreeSFXSource();
        source.clip = sound.clip;
        source.volume = sound.volume;
        source.pitch = sound.pitch;
        source.loop = sound.isLoop;
        source.outputAudioMixerGroup = sound.outputGroup != null ? sound.outputGroup : GetMixerGroup("SFX");
        source.spatialBlend = 0f; // 2D
        source.Play();
    }

    /// <summary> Reproduce un SFX en una posición del mundo (3D) </summary>
    public void PlaySFXAtPoint(string name, Vector3 position, float spatialBlend = 1f)
    {
        if (string.IsNullOrEmpty(name) || !_soundsDict.TryGetValue(name, out var sound) || sound == null || sound.clip == null)
        {
            WarnMissingSFX(name);
            return;
        }

        var source = GetFreeSFXSource();
        source.transform.position = position;
        source.spatialBlend = spatialBlend;
        source.minDistance = sfx3DMinDistance;
        source.maxDistance = Mathf.Max(sfx3DMinDistance, sfx3DMaxDistance);
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.clip = sound.clip;
        source.volume = sound.volume;
        source.pitch = sound.pitch;
        source.loop = sound.isLoop;
        source.outputAudioMixerGroup = sound.outputGroup != null ? sound.outputGroup : GetMixerGroup("SFX");
        source.Play();
    }

    public void PlaySFXRandomPitch(string name, float pitchVariation)
    {
        if (string.IsNullOrEmpty(name) || !_soundsDict.TryGetValue(name, out var sound) || sound == null || sound.clip == null)
        {
            WarnMissingSFX(name);
            return;
        }

        var source = GetFreeSFXSource();
        source.clip = sound.clip;
        source.volume = sound.volume;
        source.pitch = UnityEngine.Random.Range(sound.pitch - pitchVariation, sound.pitch + pitchVariation);
        source.loop = sound.isLoop;
        source.outputAudioMixerGroup = sound.outputGroup != null ? sound.outputGroup : GetMixerGroup("SFX");
        source.spatialBlend = 0f;
        source.Play();
    }

    public void StopSFX(string name)
    {
        if (!_soundsDict.TryGetValue(name, out var sound) || sound == null || sound.clip == null) return;
        foreach (var src in _sfxPool)
            if (src.clip == sound.clip)
                src.Stop();
    }

    private AudioSource GetFreeSFXSource()
    {
        foreach (var src in _sfxPool)
            if (!src.isPlaying)
            {
                src.Stop();
                src.enabled = true;
                return src;
            }

        // El pool es acotado: al llenarse, reutiliza la siguiente fuente en vez de crecer sin límite.
        var sourceToReuse = _sfxPool[_nextSfxSource];
        _nextSfxSource = (_nextSfxSource + 1) % _sfxPool.Count;
        sourceToReuse.Stop();
        sourceToReuse.enabled = true;
        return sourceToReuse;
    }

    private void WarnMissingSFX(string name)
    {
        string missingName = name ?? "<null>";
        if (_missingSfxWarnings.Add(missingName))
            Debug.LogWarning($"[AudioManager] SFX '{missingName}' no encontrado.");
    }

    public void SetBusEngineActive(bool active)
    {
        if (_busEngineSource == null) return;

        if (!active)
        {
            _busEngineSource.Stop();
            _busEngineSource.enabled = false;
            return;
        }

        if (!_soundsDict.TryGetValue("BusEngine", out _busEngineSound) ||
            _busEngineSound == null || _busEngineSound.clip == null)
        {
            WarnMissingSFX("BusEngine");
            return;
        }

        if (_busEngineSource.isPlaying) return;

        _busEngineSource.clip = _busEngineSound.clip;
        _busEngineSource.volume = _busEngineSound.volume;
        _busEngineSource.pitch = Mathf.Clamp(_busEngineSound.pitch * enginePitchAtIdle, 0.01f, 3f);
        _busEngineSource.outputAudioMixerGroup = _busEngineSound.outputGroup != null
            ? _busEngineSound.outputGroup
            : GetMixerGroup("SFX");
        _busEngineSource.loop = true;
        _busEngineSource.enabled = true;
        _busEngineSource.Play();
    }

    public void UpdateBusEngine(float speedRatio, Vector3 position)
    {
        if (_busEngineSource == null || !_busEngineSource.isPlaying) return;

        _busEngineSource.transform.position = position;
        float pitch = Mathf.Lerp(enginePitchAtIdle, enginePitchAtMaxSpeed, Mathf.Clamp01(speedRatio));
        _busEngineSource.pitch = Mathf.Clamp(_busEngineSound.pitch * pitch, 0.01f, 3f);
    }

    void OnRunFinished(RunFinished _) => PlaySFX("GameOver");
    void OnNewHighScore(NewHighScore _) => PlaySFX("NewRecord");
    void OnUpgradeBought(UpgradeBought _) => PlaySFX("UpgradeBought");
    void OnFareDelivered(FareDelivered _)
    {
        if (_lastPassengerRewardFrame == Time.frameCount) return;
        _lastPassengerRewardFrame = Time.frameCount;
        PlaySFX("PassengerReward");
    }

    // ================= MÚSICA / PLAYLIST =================

    public void PlayMusic(string name, float transition = -1f)
    {
        if (!_playlistDict.TryGetValue(name, out var sound) || sound == null || sound.clip == null) return;
        float t = transition < 0 ? fadeTransition : transition;
        CrossfadeTo(sound, t);
    }

    public void PlayNextMusic()
    {
        if (playlist == null || playlist.Length < 2) return;
        for (int i = 1; i <= playlist.Length; i++)
        {
            int next = (currentPlaylistIndex + i) % playlist.Length;
            if (playlist[next] == null || playlist[next].clip == null) continue;
            CrossfadeTo(playlist[next], fadeTransition);
            return;
        }
    }

    public void PlayPreviousMusic()
    {
        if (playlist == null || playlist.Length < 2) return;
        for (int i = 1; i <= playlist.Length; i++)
        {
            int next = (currentPlaylistIndex - i + playlist.Length) % playlist.Length;
            if (playlist[next] == null || playlist[next].clip == null) continue;
            CrossfadeTo(playlist[next], fadeTransition);
            return;
        }
    }

    public void PlayRandomMusic()
    {
        if (playlist == null || playlist.Length == 0) return;
        int index = -1;
        int start = UnityEngine.Random.Range(0, playlist.Length);
        for (int i = 0; i < playlist.Length; i++)
        {
            int candidate = (start + i) % playlist.Length;
            if (playlist[candidate] == null || playlist[candidate].clip == null) continue;
            if (playlist.Length > 1 && candidate == currentPlaylistIndex) continue;
            index = candidate;
            break;
        }
        if (index < 0 && currentPlaylistIndex >= 0 && currentPlaylistIndex < playlist.Length &&
            playlist[currentPlaylistIndex] != null && playlist[currentPlaylistIndex].clip != null)
            index = currentPlaylistIndex;
        if (index < 0) return;
        currentPlaylistIndex = index;
        CrossfadeTo(playlist[index], fadeTransition);
    }

    public void StopMusic(float fadeOut = 1f)
    {
        if (_activeMusicSource == null) return;
        var source = _activeMusicSource;
        DOTween.Kill(source);
        source.DOFade(0f, fadeOut).SetUpdate(true).OnComplete(() => source.Stop());
    }

    public void PauseMusic(float fadeOut = 1f)
    {
        if (_activeMusicSource == null) return;
        var source = _activeMusicSource;
        DOTween.Kill(source);
        source.DOFade(0f, fadeOut).SetUpdate(true).OnComplete(() => source.Pause());
    }

    public void ResumeMusic(float fadeIn = 1f)
    {
        if (_activeMusicSource == null || currentPlaylistIndex < 0 || currentPlaylistIndex >= playlist.Length) return;
        var sound = playlist[currentPlaylistIndex];
        if (sound == null) return;
        DOTween.Kill(_activeMusicSource);
        _activeMusicSource.volume = 0f;
        _activeMusicSource.UnPause();
        _activeMusicSource.DOFade(sound.volume, fadeIn).SetUpdate(true);
    }

    public bool IsMusicPlaying()
    {
        return _activeMusicSource != null && _activeMusicSource.isPlaying;
    }

    private void CrossfadeTo(Sound next, float transition)
    {
        if (next == null || next.clip == null) return;
        currentPlaylistIndex = Array.IndexOf(playlist, next);
        var outgoing = _activeMusicSource;
        var incoming = outgoing == _musicSourceA ? _musicSourceB : _musicSourceA;

        DOTween.Kill(_musicSourceA);
        DOTween.Kill(_musicSourceB);
        if (incoming.isPlaying) incoming.Stop();

        ConfigureMusicSource(incoming, next);
        incoming.volume = 0f;
        incoming.Play();
        _activeMusicSource = incoming;
        incoming.DOFade(next.volume, transition).SetUpdate(true);

        if (outgoing != null && outgoing.isPlaying)
            outgoing.DOFade(0f, transition).SetUpdate(true).OnComplete(() => outgoing.Stop());
    }

    // ================= VOLÚMENES POR CATEGORÍA =================

    public void SetMasterVolume(float linearVolume)
        => SetMixerFloat("MasterVolumeParameter", linearVolume, value => SaveVolume(settings => settings.SaveMasterVolume(value)));

    public void SetMusicVolume(float linearVolume)
        => SetMixerFloat("MusicVolumeParameter", linearVolume, value => SaveVolume(settings => settings.SaveMusicVolume(value)));

    public void SetSFXVolume(float linearVolume)
        => SetMixerFloat("SFXVolumeParameter", linearVolume, value => SaveVolume(settings => settings.SaveSFXVolume(value)));

    public void SetAmbientVolume(float linearVolume)
        => SetMixerFloat("AmbientVolumeParameter", linearVolume, value => SaveVolume(settings => settings.SaveAmbientVolume(value)));

    public void SetUIVolume(float linearVolume)
        => SetMixerFloat("UIVolumeParameter", linearVolume, value => SaveVolume(settings => settings.SaveUIVolume(value)));

    private static void SaveVolume(Action<AudioSettingsManager> saveAction)
    {
        var settings = AudioSettingsManager.Instance;
        if (settings != null)
            saveAction(settings);
    }

    private void SetMixerFloat(string parameter, float linearVolume, Action<float> saveAction = null)
    {
        if (audioMixer == null) return;
        float dB = LinearToDecibel(linearVolume);
        audioMixer.SetFloat(parameter, dB);
        saveAction?.Invoke(linearVolume);
    }

    public static float LinearToDecibel(float linear)
    {
        if (linear <= 0.0001f) return -80f;
        return Mathf.Log10(linear) * 20f;
    }

    public static float DecibelToLinear(float dB)
    {
        return Mathf.Pow(10f, dB / 20f);
    }

    public Sound GetSound(string name)
    {
        return _soundsDict.TryGetValue(name, out var s) ? s : null;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}