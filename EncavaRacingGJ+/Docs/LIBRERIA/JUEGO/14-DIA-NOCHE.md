# 🌙 14 — Día y noche

> `DayNightCycle`, `DayNightProfile` y el reloj del HUD (`DayClockWidget`), con **valores reales de escena**.

## ☀️ DayNightCycle

**Archivo:** `_GameEncava/World/DayNightCycle.cs`  
**Ubicación en escena:** `Directional Light`

Avanza el sol desde el amanecer hasta la noche a medida que transcurre el tiempo de la partida (`RunTimer`). Los colores, curvas e intensidades se configuran en un `DayNightProfile`.

### Valores reales de escena

| Campo | Valor en escena | Significado |
|-------|-----------------|-------------|
| `sun` | cableado (`Directional Light`) | luz que hace de sol |
| `profile` | `DayNightProfile.asset` | colores y curvas |
| `timeSource` | 0 (`RunTimer`) | fuente de tiempo |
| `dayLengthSeconds` | 90 | duración del día completo en segundos |
| `startHour` | 5 | hora de amanecer (5:00) |
| `endHour` | 19.5 | hora de anochecer (19:30) |
| `publishTimeEvents` | 1 | publica `DayTimeChanged` |
| `controlAmbient` | 1 | controla luz ambiental |
| `controlSkybox` | 1 | controla skybox |

### Comportamiento

- Calcula el progreso del ciclo desde `RunTimer` (o tiempo independiente si `timeSource = Independent`).
- Rota el sol según `sunPitch` / `sunYaw` del perfil; aplica color, intensidad, luz ambiental y skybox.
- Publica `DayTimeChanged(hours, hour24, minute)` cada minuto.
- **Se reinicia solo al empezar una run nueva**; NO se reinicia al reanudar desde pausa ni desde selección de perks.
- Progreso **monótono**: no retrocede al pausar.

## 🎨 DayNightProfile

**Archivo:** `_GameEncava/World/DayNightProfile.cs`  
**Asset:** `_GameEncava/World/DayNightProfile.asset`  
`[CreateAssetMenu(menuName = "Super Bus Racing/Day Night Profile", fileName = "DayNightProfile")]`

### Campos principales

| Campo | Descripción |
|-------|-------------|
| `sunPitch` (`AnimationCurve`) | ángulo X del sol a lo largo del día (0 = horizonte amanecer, 90 = cenit, 180 = horizonte atardecer) |
| `sunYaw` | giro horizontal del sol |
| Color e intensidad del sol | curvas de color e intensidad a lo largo del día |
| Luz ambiental | color e intensidad ambiental |
| Skybox | configuración del skybox por hora |

Se pueden crear múltiples perfiles (día normal, lluvioso, etc.) duplicando el asset.

## 🕒 DayClockWidget

**Archivo:** `_GameEncava/UI/DayClockWidget.cs`

Consume `DayTimeChanged` y muestra la hora del día en el HUD. Formato 12h / 24h según `DayTimeChanged.Hour12`, `Hour24`, `Minute`.

## 🔗 Integración

- `RunTimer` es la fuente de tiempo (`timeSource = 0`).
- `DayNightCycle` lee `RunTimer` y avanza el sol.
- `DayClockWidget` muestra la hora derivada.
- Al iniciar run nueva (`RunResetter` / `GameFlow`), el ciclo se reinicia; al pausar o abrir perks, sigue avanzando (no se reinicia).

## ⚠️ Limitaciones conocidas

- No hay integración automática con `GameFlow` para detener el ciclo en menú (sigue ligado a `RunTimer` mientras exista).
- El progreso es monótono: si el timer se detiene, el sol se detiene.

---

*Véase `JUEGO/03-MODULO-FLUJO.md` (reinicio de run), `JUEGO/08-MODULO-UI.md` (widgets HUD), `JUEGO/11-GUIA-MONTAJE.md`.*
