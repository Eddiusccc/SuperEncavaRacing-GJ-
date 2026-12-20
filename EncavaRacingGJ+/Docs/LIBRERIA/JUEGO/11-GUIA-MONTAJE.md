# 🏗️ 11 — Guía de montaje

> Cómo montar la escena jugable de Super Bus Racing, con los **objetos, prefabs y valores reales** de `Mapa_Valencia.unity`. No es un montaje ideal genérico: es el montaje real del proyecto.

## 0. Antes de empezar

- Unity `6000.3.13f1`, URP.
- Escena: `Assets/Scenes/Mapa_Valencia.unity` (la única en build settings).
- `AudioScene`, `Mapa_Andes`, `UpgradeScene` existen pero están deshabilitadas.
- `Main Level Scene.unity` no existe.

## 1. Bus (`'Encava '`)

| Componente | Referencia / valor real |
|------------|-------------------------|
| `Rigidbody` | masa 3, interpolación, detección continua |
| `BoxCollider` | `(1.7, 1.721, 4.697)`, centro `(0, 0.956, 0.018)` |
| `BusMotor` | `config = BusConfig.asset`, `input = InputReader.asset`, `ground = BusGroundCheck`, `useFrictionlessContact = 1` |
| `BusGroundCheck` | 4 probes, `groundMask 128` |
| `BusBodyTilt` | en `BodyTilt Pivot` |
| `BusCameraFX` | `extraFov = 14` |
| `LookRotator` | `CameraTarget` como targets |
| `Interactor` | presente pero **desactivado** |
| Tag/capa | `Player` (6) |

## 2. Vía y carretera

- `SplineContener` en escena como contenedor de splines.
- `SplineRoadBuilder` y `SplineJunction` para definir carriles/junturas (prefab `ViaSpline.prefab` como referencia).
- `TrackStreamer` (`_GameEncava/Track/RoadStreamer.cs`): `roadSegmentPrefab`, `totalSegments 6`, `segmentLength 60`, `stopSpacing 300`, `parSpeed 20`, pool tráfico 15, intervalo 2.5 s, 3 carriles X.
- `SplineSpawnSelector`: 12 entradas con `splineContainer {864161803}`, pesos `2,1,0.01,1,2,0,...`, `heightOffset 0.6`, `snapToGround`, `groundMask todo`, `minDistanceFromStops 12`, `maxAttempts 12`. **Entrada índice 4 tiene `roadBuilder` null** → verificar cómo lo trata el código antes de confiar en ese spawn.

## 3. Rutas y paradas

- `RoutesManager` con `CityRouteManager`: 8 paradas, `initialActiveCalls 2`, `maxActiveCalls 3`, `parSpeed 16`, `min/maxPassengers (1,4)`, `spawnIntervalRange (3,8)`, `difficultyInterval 60`.
- Prefabs `Route_Parada.prefab` y `Parada Plantilla.prefab` (`BusStop`, `stopIndex`, `stopName`). `Parada Terminal.prefab` no existe.
- `FareBoard`: `baseCapacity 10`, `baseBonusTime 4`, `reputation` cableado.
- `ReputationService`: `pointsPerLevel 100`, `onTime 25`, `late 15`.
- `PassengerHandler`: `Passenger.prefab`, `initialPoolSize 30`.
- `WaypointArrow` (`Objective_Arrow`) para el marcador de destino.

## 4. Economía

- `EconomyManager` con `Wallet` (`startingMoney 500`).
- `UpgradeService`: 6 assets `UD - *`, `bus` y `wallet` cableados.
- `PerkService`: 6 de 7 assets en `perkPool` (falta `HandlingBoost`), `deliveriesPerPerk 2`.
- `SaveController`: `saveManager`, `flow` cableados, `saveSlot 0`.

## 5. Flujo

- `GameManager` con `GameFlow` (`startingState 0 = Menu`), `RunTimer` (escena 200 s, crashPenalty 0, bonusPerPerk 4), `RunResetter` (`startPosition (-80.91, 7.89, -194.5)`, refs cableadas).
- `RunScore`: objetivos 120/12/5/200 con bonus 250/300/200/400.
- `LeaderboardService`: `prefsKey SuperBusRacing_Leaderboard_v1`, `maxEntries 10`.

## 6. Día/noche

- `Directional Light` con `DayNightCycle`: `sun` cableado, `profile = DayNightProfile.asset`, `timeSource RunTimer`, `dayLengthSeconds 90`, `startHour 5`, `endHour 19.5`, `publishTimeEvents`, `controlAmbient`, `controlSkybox`.
- `DayClockWidget` en HUD consume `DayTimeChanged`.

## 7. Audio

- `AudioManager` (mixer, 12 cues, 14 canciones, pool 16 SFX, `busEngineCue`).
- `AudioSettingsManager`, `OptionsMenu` (bug: no reactiva gameplay), `MusicInputHandler` (Q/E), `AmbientManager`, `Scale_animation`.

## 8. UI

- `UI Canvas.prefab` instancia: `ScreenManager`, `UIFlowController`, pantallas y HUD.
- Pantallas: `MainMenuScreen`, `PauseScreen`, `GameOverScreen`, `ShopScreen`, `PerkSeleccionScreen`, `LeaderboardScreen`.
- Widgets: `TimerWidget`, `MoneyWidget`, `SpeedWidget`, `PassengersWidget`, `ScoreWidget`, `DayClockWidget`, `CityStopsWidget`, `WaypointArrow`.

## 9. Diálogo y cámara

- `DialogueRunner`, `DialogueUI`, `NpcDialogue` (framework `Framework.Dialogue`).
- `CameraRig`, `CM_ThirdPerson`, `CameraRigSwitcher`, `CursorStateSwitcher`, `LookRotator`.

## ✅ Checklist al dar Play

- [ ] `Mapa_Valencia.unity` es la única escena habilitada.
- [ ] `SplineSpawnSelector` tiene referencias; entrada 4 null no bloquea el spawn (o se maneja).
- [ ] `SaveController.saveManager` no es null.
- [ ] `CityRouteManager` tiene 8 paradas cableadas.
- [ ] `FareBoard.reputation`, `UpgradeService.bus/wallet`, `PerkService.bus` cableados.
- [ ] UI Canvas tiene `ScreenManager` + `UIFlowController`.
- [ ] Timer arranca en 200 s; día va 5:00 → 19:30.

## ⚠️ Errores comunes al montar

- Falta `SplineSpawnSelector` → `RunResetter` cae a `startPosition`.
- `saveManager` null en `SaveController.Start()` → `NullReferenceException`.
- Más datos de mejoras que contenedores en `ShopScreen` → `IndexOutOfRange` (`RefreshContainers`).
- `HandlingBoost` no en `perkPool` → nunca se ofrece ese perk.

---

*Véase `JUEGO/12-PENDIENTES-BUGS.md`, `JUEGO/13-SPLINES-CARRETERA.md`, `JUEGO/14-DIA-NOCHE.md`, `JUEGO/15-PASAJEROS-VISUALES.md`.*
