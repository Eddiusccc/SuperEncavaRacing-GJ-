# 🔊 18 — Estructuras de datos de audio

> `AudioCue` y `Sound`: clases/ScriptableObjects que definen los datos de sonidos y cues usados por `AudioManager`. Están en `_GameEncava/Audio/`.

**Archivos:** `_GameEncava/Audio/AudioCue.cs`, `_GameEncava/Audio/Sound.cs`

## 🎧 AudioCue

**Tipo:** `ScriptableObject` (`[CreateAssetMenu(fileName = "NewAudioCue", menuName = "Audio/SFX Cue")]`)

| Campo | Rango / tipo | Descripción |
|-------|--------------|-------------|
| `clip` | `AudioClip` | Clip de audio. |
| `volume` | 0–1 | Volumen del cue. |
| `pitch` | 0.01–3 | Pitch del cue. |
| `loop` | bool | ¿Se repite en bucle? |
| `outputGroup` | `AudioMixerGroup` | Grupo de mezclador de salida. |

Es el tipo de dato para los cues de SFX configurados en el inspector de `AudioManager`.

## 🔊 Sound

**Tipo:** `class` serializable (`[Serializable]`)

| Campo | Rango / tipo | Descripción |
|-------|--------------|-------------|
| `name` | string | Nombre del sonido. |
| `clip` | `AudioClip` | Clip de audio. |
| `source` | `AudioSource` | `[HideInInspector]` fuente asignada en tiempo de ejecución. |
| `volume` | 0–1 | Volumen. |
| `pitch` | 0.01–3 | Pitch. |
| `isLoop` | bool | ¿Bucle? |
| `isPlayAwake` | bool | ¿Reproduce al despertar? |
| `outputGroup` | `AudioMixerGroup` | Grupo de mezclador (se asigna en inspector). |
| `author` | string | Autor (metadato). |
| `songName` | string | Nombre de la canción (metadato, usado en playlist). |

Se usa para definir entradas de música y SFX en listas serializadas de `AudioManager`.

---

*Véase `JUEGO/07-MODULO-AUDIO.md` para `AudioManager` y cómo consume estas estructuras.*
