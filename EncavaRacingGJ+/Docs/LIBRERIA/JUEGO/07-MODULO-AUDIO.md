# 🔊 07 — Módulo: Audio

> `AudioManager`, música, SFX, motor del bus, `AudioSettingsManager`, `OptionsMenu` y ajustes, con **comportamiento real verificado**.

## 🎵 AudioManager

**Archivo:** `_GameEncava/Audio/AudioManager.cs`

### Arquitectura

- **Singleton** con `DontDestroyOnLoad` (persiste entre escenas).
- Inicializa en `Awake` y llama `AudioSettingsManager.Instance?.ApplySavedSettings()`.
- Dos fuentes de música con crossfade mediante **DOTween**.
- Pool de **16 fuentes de audio SFX** que ciclan para no cortar sonidos en curso.
- Métodos para SFX 2D y 3D.
- Fuente del motor del bus (`busEngineCue`) con pitch **0.8 – 1.65**, activa solo en estado `Playing`.

### Cues de escena (12)

Algunos cues tienen `stopArrivalCue` y `navigationCue` **null** (sin asignar en el inspector). El audio SÍ está implementado y cableado; corregir afirmaciones obsoletas de "AudioManager vacío".

### Playlist

**14 canciones** configuradas. `PlayRandomMusic` evita repetir el índice actual.

### Eventos que consume

- `FareDelivered`: reproduce sonido de entrega con **dedup por `Time.frameCount`** (evita sonidos duplicados en el mismo frame).
- `NewHighScore`: sonido de récord.
- Otros eventos de estado de juego según cableado.

### Volumen y mixer

- `SetMixerFloat`: **no guarda si el mixer es null** (retorna temprano).
- A valor ≤ 0.0001 establece **-80 dB**.
- Los volúmenes se persisten mediante `AudioSettingsManager`.

## ⚙️ AudioSettingsManager

**Archivo:** `_GameEncava/Audio/AudioSettingsManager.cs`

Claves PlayerPrefs:
- `Audio_MasterVol`
- `Audio_MusicVol`
- `Audio_SFXVol`
- `Audio_AmbientVol`
- `Audio_UIVol`

Lee, aplica y guarda volúmenes; se invoca al iniciar `AudioManager`.

## ⚙️ OptionsMenu

**Archivo:** `_GameEncava/Audio/OptionsMenu.cs` (no en UI)

- Sliders de volumen reales; campo `public Slider uiSlider;` (sin typo en el nombre real).
- Lee los volúmenes guardados y actualiza los textos de la UI.
- **Bug confirmado:** `OnEnable` desactiva el gameplay y **nunca lo reactiva** (queda deshabilitado tras abrir opciones).
- `TryCloseActive()` es usado por `GameFlow.OnPauseInput` para cerrar opciones antes de alternar la pausa.

## 🎶 Otros componentes de audio

| Componente | Archivo | Rol |
|------------|---------|-----|
| `AmbientManager` | `_GameEncava/Audio/AmbientManager.cs` | ambiente de escena |
| `MusicInputHandler` | `_GameEncava/Audio/MusicInputHandler.cs` | `Q`/`E` cambian pista de música |
| `Scale_animation` | `_GameEncava/Audio/Scale_animation.cs` | `DOScale` yoyo en UI; `PlayScale()` / `StopScale()` |
| `Sound.cs`, `AudioCue.cs` | `_GameEncava/Audio/` | estructura de datos de sonidos y cues |

## 🔗 Integración

`GameFlow` cierra `OptionsMenu` antes de pausar (`OnPauseInput` → `TryCloseActive()`). `UIFlowController` añade listener de audio `PlayUIConfirm` a todos los botones bajo `ScreenManager` en `Awake`.

## ⚠️ Problemas conocidos

- `OptionsMenu.OnEnable` desactiva gameplay y no lo reactiva.
- Algunos cues de escena tienen referencias null (`stopArrivalCue`, `navigationCue`).

---

*Véase `JUEGO/08-MODULO-UI.md` para botones de UI con sonido, `JUEGO/03-MODULO-FLUJO.md` para `OnPauseInput`, `JUEGO/12-PENDIENTES-BUGS.md`.*
