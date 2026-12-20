# 🏙️ 02 — Arquitectura de la escena

> Objetos, raíces, componentes y flujo de eventos **reales** de `Assets/Scenes/Mapa_Valencia.unity` (la única escena habilitada en build settings). No describe diseño planeado.

## 🌳 Raíces confirmadas en la escena

| Raíz | Componentes principales / rol |
|------|-------------------------------|
| `GameManager` | `GameFlow`, `RunTimer`, `RunResetter` (flujo de juego) |
| `Directional Light` | `DayNightCycle` (ciclo día/noche) |
| `AudioManager` | música, SFX, motor, mixer |
| `AudioSettings` | `AudioSettingsManager` |
| `AmbientManager` | ambiente |
| `EconomyManager` | `Wallet`, `UpgradeService`, `PerkService`, `ReputationService`, `SaveController` |
| `RoutesManager` | `CityRouteManager`, `FareBoard`, `BusStop` instances |
| `SplineContener` | contenedor de vías/splines |
| `SplineSpawnSelector` | 12 entradas de spawn del bus |
| `TrackStreamer` | `RoadStreamer` (carretera por segmentos, tráfico) |
| `LeaderboardService` | leaderboard persistente |
| `SaveManager` | persistencia (singleton) |
| `EventSystem`, `Global Volume`, `Main Camera`, `CM_ThirdPerson`, `CameraRig`, `Dialogue`, `Objective_Arrow` | sistemas de soporte |
| `UI Canvas.prefab` (instancia) | `ScreenManager`, `UIFlowController`, pantallas y HUD |
| `'Encava '` (bus) | `BusMotor`, `BusGroundCheck`, `BusBodyTilt`, `BusCameraFX`, `LookRotator`, `InputDebug`, `Interactor` (desactivado) |

> `'Encava '` es el nombre del GameObject del bus (incluye espacio al final). Tag y capa `Player` (6).

## 🧱 Ensamblados (`.asmdef`)

| Asmdef | Contenido |
|--------|-----------|
| `Framework.Core`, `Framework.UI`, `Framework.Save`, `Framework.StateMachine`, `Framework.Input`, `Framework.Interaction`, `Framework.CameraRig`, `Framework.Dialogue` | código de `_Frameworks/` |
| `Framework.Inventory` | vacío (sin scripts) |
| `SplineRoadBuilder`, `SplineRoadBuilder.Editor` | editor de splines |
| Todos los demás de `_GameEncava/` | `Assembly-CSharp` (sin namespace propio) |

## 📡 Flujo de eventos real (EventBus)

El juego usa eventos `struct` propios (sin namespace, en `_GameEncava/`) además de los del framework (`_Frameworks/Core/Events/`).

| Evento | Publicado por | Consumido por |
|--------|---------------|---------------|
| `BusArrivedAtStop` (stopIndex) | `BusStop` | `FareBoard`, `RunScore`, `PassengerHandler`, `CityRouteManager` |
| `FareDelivered` (origen, destino, pasajeros, recompensa, bonusTime, timeRatio) | `FareBoard` | `RunTimer` (bonus tiempo), `Wallet`, `RunScore`, `ReputationService`, `PerkService`, `AudioManager` |
| `PerkApplied` (perk) | `PerkService` | `RunTimer`, `FareBoard` |
| `RunFinished` | `RunScore` | `LeaderboardService`, `AudioManager` |
| `NewHighScore` | `LeaderboardService` | `AudioManager` |
| `TimeChanged` (time) | `RunTimer` | `TimerWidget`, `DayNightCycle` (publica `TimeChanged`) |
| `ScoreChanged` (score) | `RunScore` | `ScoreWidget` |
| `DayTimeChanged` (hours, hour24, minute) | `DayNightCycle` | `DayClockWidget` |
| `FaresChanged` (onboard, capacity) | `FareBoard` | `PassengersWidget` |
| `PickupStopsCountChanged` / `DropoffStopsCountChanged` | `CityRouteManager` | `CityStopsWidget` |
| `GameStateChanged` (previous, current) | `GameFlow` | UI, `Flow`, `RunResetter`, `RunTimer`, `RunScore`, `CityRouteManager`, `DayNightCycle`, `SaveController` |
| `TargetDestinationChanged` | `CityRouteManager` | `WaypointArrow` (`Objective_Arrow`) |
| `GameplayInputChanged` (enable) | `GameFlow` | `CursorStateSwitcher`, `InputReader` |
| `MoneyChanged` | `Wallet` | `MoneyWidget` (vía eventos del juego) |
| `HealthChanged` | (framework) | `HealthWidget` (si se usa) |
| `InteractPromptChanged` | `Interactor` | `InteractPromtWidget` (si se usa) |
| `SaveEvents.GameSaved` / `GameLoaded` | `SaveController` | (framework) |

### Montado pero no integrado (o parcialmente)

| Elemento | Estado |
|----------|--------|
| `HandlingBoost` perk asset | existe, pero no está en `perkPool` de escena |
| `Interactor` del bus | componente presente pero desactivado |
| `DialogueRunner` / `DialogueUI` / `NpcDialogue` | framework presente; uso en escena por verificar |
| `InputDebug`, `UITestPublisher` | solo depuración |
| `CityCallsUpdated` | duplicado: `_Frameworks/Core/Events/` (sin namespace, mutable) vs `_GameEncava/Routes/RouteEvents.cs` (bug B-23) |
| `Parada Terminal.prefab` | no existe como prefab; es una instancia de parada renombrada en escena |

## 🔗 Acoplamientos notables

- Los eventos del juego viven en el espacio de nombres global y son públicos; cualquier sistema puede suscribirse, lo que facilita la extensión pero acopla implícitamente.
- `CityRouteManager` y `RunResetter` ambos llaman `InitCityRoutes` ante `GameStateChanged` → doble inicialización (ver JUEGO/12).
- `RunScore` publica `ScoreChanged` con dedup (`lastPublishedScore`) y publicación forzada al terminar.

---

*Véase `JUEGO/11-GUIA-MONTAJE.md` para el montaje paso a paso y `JUEGO/12-PENDIENTES-BUGS.md` para los bugs de arquitectura.*
