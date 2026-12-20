using UnityEngine;

public class AmbientManager : MonoBehaviour
{
    public static AmbientManager Instance { get; private set; }

    [Header("Zonas de reverberación (arrastrar desde la escena)")]
    public AudioReverbZone[] reverbZones;

    [Header("Fuentes ambientales 3D (viento, público, motor, etc.)")]
    public AudioSource[] ambientSources;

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

    /// <summary> Activa/desactiva una zona de reverb por su nombre </summary>
    public void SetReverbZoneActive(string zoneName, bool active)
    {
        foreach (var z in reverbZones)
            if (z.name == zoneName) z.enabled = active;
    }

    /// <summary> Activa/desactiva todas las zonas de reverb </summary>
    public void SetAllReverbZones(bool active)
    {
        foreach (var z in reverbZones)
            z.enabled = active;
    }

    /// <summary> Ejemplo: ajustar volumen de una fuente ambiental por nombre </summary>
    public void SetAmbientSourceVolume(string sourceName, float linearVolume)
    {
        foreach (var s in ambientSources)
            if (s.name == sourceName)
                s.volume = linearVolume;
    }
}