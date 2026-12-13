using UnityEngine;

public class AudioSettingsManager : MonoBehaviour
{
    public static AudioSettingsManager Instance { get; private set; }

    private const string PrefMaster = "Audio_MasterVol";
    private const string PrefMusic = "Audio_MusicVol";
    private const string PrefSFX = "Audio_SFXVol";
    private const string PrefAmbient = "Audio_AmbientVol";
    private const string PrefUI = "Audio_UIVol";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public float GetSavedVolume(string key, float defaultValue = 1f)
    {
        return PlayerPrefs.GetFloat(key, defaultValue);
    }

    public void SaveMasterVolume(float v) => PlayerPrefs.SetFloat(PrefMaster, v);
    public void SaveMusicVolume(float v) => PlayerPrefs.SetFloat(PrefMusic, v);
    public void SaveSFXVolume(float v) => PlayerPrefs.SetFloat(PrefSFX, v);
    public void SaveAmbientVolume(float v) => PlayerPrefs.SetFloat(PrefAmbient, v);
    public void SaveUIVolume(float v) => PlayerPrefs.SetFloat(PrefUI, v);

    public void ApplySavedSettings()
    {
        if (AudioManager.Instance == null || AudioManager.Instance.audioMixer == null) return;

        AudioManager.Instance.SetMasterVolume(GetSavedVolume(PrefMaster, 1f));
        AudioManager.Instance.SetMusicVolume(GetSavedVolume(PrefMusic, 1f));
        AudioManager.Instance.SetSFXVolume(GetSavedVolume(PrefSFX, 1f));
        AudioManager.Instance.SetAmbientVolume(GetSavedVolume(PrefAmbient, 1f));
        AudioManager.Instance.SetUIVolume(GetSavedVolume(PrefUI, 1f));
    }
}