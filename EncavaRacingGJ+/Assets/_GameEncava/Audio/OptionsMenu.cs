using Framework.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class OptionsMenu : MonoBehaviour
{
    static OptionsMenu activeInstance;

    /// <summary>Indica si el panel de ajustes está abierto actualmente.</summary>
    public static bool IsOpen => activeInstance != null && activeInstance.gameObject.activeInHierarchy;

    [Header("Input")]
    [SerializeField] InputReader input;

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

    bool hasGameFlow;

    private void Awake()
    {
        if (input == null)
        {
            var readers = Resources.FindObjectsOfTypeAll<InputReader>();
            if (readers != null && readers.Length > 0)
                input = readers[0];
        }

        hasGameFlow = FindFirstObjectByType<GameFlow>() != null;
    }

    private void OnEnable()
    {
        activeInstance = this;

        // Bloquear controles del personaje mientras el panel de settings esté abierto
        input?.DisableGameplay();

        if (masterSlider != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(masterSlider.gameObject);
    }

    private void OnDisable()
    {
        if (activeInstance == this)
            activeInstance = null;
    }

    private void Update()
    {
        // Respaldo si OptionsMenu se usa en una escena sin GameFlow
        if (!hasGameFlow && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    /// <summary>Cierra el panel de ajustes (misma acción que el botón Quit).</summary>
    public void Close()
    {
        gameObject.SetActive(false);
    }

    /// <summary>Cierra el panel de ajustes activo si está abierto. Devuelve true si lo cerró.</summary>
    public static bool TryCloseActive()
    {
        if (!IsOpen) return false;
        activeInstance.Close();
        return true;
    }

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
        musicText.text = $"Music: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnSFXChanged(float v)
    {
        AudioManager.Instance.SetSFXVolume(v);
        sfxText.text = $"SFX: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnAmbientChanged(float v)
    {
        AudioManager.Instance.SetAmbientVolume(v);
        ambientText.text = $"Ambient: {Mathf.RoundToInt(v * 100)}%";
    }
    private void OnUIChanged(float v)
    {
        AudioManager.Instance.SetUIVolume(v);
        uiText.text = $"UI: {Mathf.RoundToInt(v * 100)}%";
    }
}