using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class OptionsMenu : MonoBehaviour
{
    [Header("Sliders")]
    public Slider masterSlider;
    public Slider musicSlider;
    public Slider sfxSlider;
    public Slider ambientSlider;
    public Slider uiSlider;  // typo a propósito para que lo corrijas: public Slider uiSlider;

    [Header("Texto opcional")]
    public TMP_Text masterText;
    public TMP_Text musicText;
    public TMP_Text sfxText;
    public TMP_Text ambientText;
    public TMP_Text uiText;

    private void Start()
    {
        // Cargar valores guardados
        masterSlider.value = AudioSettingsManager.Instance.GetSavedVolume("Audio_MasterVol", 1f);
        musicSlider.value = AudioSettingsManager.Instance.GetSavedVolume("Audio_MusicVol", 1f);
        sfxSlider.value = AudioSettingsManager.Instance.GetSavedVolume("Audio_SFXVol", 1f);
        ambientSlider.value = AudioSettingsManager.Instance.GetSavedVolume("Audio_AmbientVol", 1f);
        uiSlider.value = AudioSettingsManager.Instance.GetSavedVolume("Audio_UIVol", 1f);

        // Asignar listeners
        masterSlider.onValueChanged.AddListener(OnMasterChanged);
        musicSlider.onValueChanged.AddListener(OnMusicChanged);
        sfxSlider.onValueChanged.AddListener(OnSFXChanged);
        ambientSlider.onValueChanged.AddListener(OnAmbientChanged);
        uiSlider.onValueChanged.AddListener(OnUIChanged);
    }

    private void OnMasterChanged(float v)
    {
        AudioManager.Instance.SetMasterVolume(v);
        masterText.text = $"Master: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnMusicChanged(float v)
    {
        AudioManager.Instance.SetMusicVolume(v);
        musicText.text = $"Música: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnSFXChanged(float v)
    {
        AudioManager.Instance.SetSFXVolume(v);
        sfxText.text = $"SFX: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnAmbientChanged(float v)
    {
        AudioManager.Instance.SetAmbientVolume(v);
        ambientText.text = $"Ambiente: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnUIChanged(float v)
    {
        AudioManager.Instance.SetUIVolume(v);
        uiText.text = $"UI: {Mathf.RoundToInt(v * 100)}%";
    }
}