# 🚌 JUEGO — Documentación específica de Super Bus Racing

> Esta carpeta describe la **arquitectura real y los sistemas de Super Bus Racing**, tal como están implementados en `Assets/_GameEncava/` y la escena `Assets/Scenes/Mapa_Valencia.unity`. No contiene diseño planeado: solo código y configuración actuales.

## 📋 Índice de documentos

| Documento | Qué cubre |
|-----------|-----------|
| `01-VISION-BUCLES.md` | Visión general, bucles de juego y estado real por sistema |
| `02-ARQUITECTURA-ESCENA.md` | Raíces de la escena, objetos, asmdefs y flujo de eventos real |
| `03-MODULO-FLUJO.md` | `GameFlow`, `RunTimer`, `RunResetter`, arranque de run |
| `04-MODULO-BUS-CONDUCCION.md` | `BusConfig`, `BusMotor`, `BusStats`, `BusGroundCheck`, `BusBodyTilt`, `BusCameraFX` |
| `05-MODULO-RUTAS-PASAJEROS.md` | `CityRouteManager`, `BusStop`, `FareBoard`, tarifas, reputación |
| `06-MODULO-ECONOMIA-MEJORAS.md` | `Wallet`, mejoras, perks, tienda |
| `07-MODULO-AUDIO.md` | `AudioManager`, música, SFX, motor, opciones de audio |
| `08-MODULO-UI.md` | `UIFlowController`, pantallas, widgets del HUD |
| `09-MODULO-GUARDADO.md` | `SaveController` y persistencia real |
| `10-MODULO-SCORING-LEADERBOARD.md` | `RunScore`, objetivos, `LeaderboardService` |
| `11-GUIA-MONTAJE.md` | Montaje paso a paso con objetos, prefabs y valores reales |
| `12-PENDIENTES-BUGS.md` | Bugs corregidos, abiertos, mejoras y deuda técnica |
| `13-SPLINES-CARRETERA.md` | `SplineRoadBuilder`, `SplineJunction`, `RoadStreamer`, `SplineSpawnSelector` |
| `14-DIA-NOCHE.md` | `DayNightCycle`, `DayNightProfile`, reloj del HUD |
| `15-PASAJEROS-VISUALES.md` | `PassengerHandler`, `PoolFactory`, `Passenger`, `Billboard` |
| `16-MODULO-BUS-VISUAL.md` | `BusSpriteSteering`, `BusWheelController`, `BusWheelVisual` |
| `17-SCORING-DEBUG.md` | `ScoringValidationDebug`: pruebas de scoring y leaderboard |
| `18-AUDIO-DATOS.md` | `AudioCue` y `Sound`: estructuras de datos de audio |

## 🏗️ Arquitectura en 30 segundos

- **Framework** (`Assets/_Frameworks/`): EventBus, estado, UI, input, save, interacción, diálogo, cámara. Reutilizable en otros proyectos.
- **Juego** (`Assets/_GameEncava/`): bus, rutas, economía, audio, UI de juego, scoring. Compila en `Assembly-CSharp` (sin namespace propio).
- **Comunicación**: `EventBus` con eventos `struct`. El juego define sus propios eventos (`BusArrivedAtStop`, `FareDelivered`, `PerkApplied`, `RunFinished`, `NewHighScore`, `TargetDestinationChanged`, etc.) además de los del framework.
- **Escena activa**: `Mapa_Valencia.unity` (la única en build settings).
- **Guardado**: activo y cableado mediante `SaveController` + `SaveManager`/`SaveRegistry`/`ISaveable`.

## ⚠️ Documentos históricos (fuera de LIBRERIA)

Los originales en `EncavaRacingGJ+/Docs/` (fuera de `LIBRERIA/`) se mantienen como referencia de la Game Jam, pero pueden estar desactualizados. En caso de conflicto, prevalece `LIBRERIA/JUEGO/`.

---

*Sincronizado con `Assets/_GameEncava/` y `Assets/_Frameworks/`. Véase `Docs/LIBRERIA/README.md` para convenciones y camino de lectura.*
