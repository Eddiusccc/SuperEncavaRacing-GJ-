# ⏱️ 03 — Módulo: Flujo de juego

> `GameFlow`, `RunTimer`, `RunResetter` y el arranque de run, con los **valores reales de escena** y los comportamientos exactos del código.

## 🎮 GameFlow

**Archivo:** `_GameEncava/Flow/GameFlow.cs`

### Estados y transición inicial
Usa el enum `GameState` del framework (`Menu`, `Playing`, `Paused`, `GameOver`, `Shop`, `PerkSelection`). En escena: `startingState = 0` → **Menu**.

### Transiciones principales (comportamiento real)

| Desde | Hacia | Qué dispara |
|-------|-------|-------------|
| Menu | Playing | iniciar partida (reset de run) |
| Playing | Paused | pulsar Pausa (`Escape`) |
| Paused | Playing | reanudar |
| Paused | Menu | salir al menú |
| Playing | GameOver | tiempo agotado (`RunTimer`) |
| GameOver | Menu / Shop / Playing | reintentar, tienda o nuevo juego |
| Playing | Shop | `RequestShop` |
| Shop | Playing | `RequestResume` |
| Playing | PerkSelection | condiciones de entrega cumplidas (`PerkService`) |
| PerkSelection | Playing | `RequestResume` |

### Detalles exactos del código

- **`OnPauseInput`:** primero intenta cerrar `OptionsMenu` mediante `TryCloseActive()`. Solo alterna pausa (`Playing` ↔ `Paused`) si el estado es `Playing` o `Paused`. Publica `GameplayInputChanged` para bloquear/liberar el cursor (`CursorStateSwitcher`).
- **`RequestShop`:** **sin guarda**. Llama directamente `FindAnyObjectByType<ShopScreen>().ChangeContainersFirstTime()`. Si no hay `ShopScreen` en escena, lanza excepción (bug documentado en JUEGO/12).
- **`Start`:** configura música y motor del bus al arrancar.
- Publica `GameStateChanged(previous, current)` en cada cambio de estado.

## ⏱️ RunTimer

**Archivo:** `_GameEncava/Flow/RunTimer.cs`

### Valores de escena vs defaults del script

| Campo | Escena | Default script |
|-------|--------|----------------|
| `startTime` | 200 s | 90 s |
| `crashPenalty` | 0 | 2 |
| `bonusTimePerPerk` | 4 | — |

### Comportamiento

- Cuenta hacia atrás el tiempo de la run. Publica `TimeChanged` (y el ciclo día/noche lo lee desde aquí porque `timeSource = RunTimer`).
- Al recibir `PerkApplied`, si el perk tiene `stat == TimeBonus`, suma `bonusTimePerPerk * multiplier` al tiempo restante.
- Se pausa y reanuda con el estado de juego (`GameStateChanged`).
- Cuando el tiempo llega a 0, dispara Game Over.
- `survivedSeconds += Time.deltaTime` se acumula solo mientras no está pausado (se usa en scoring).

## 🔄 RunResetter

**Archivo:** `_GameEncava/Flow/RunResetter.cs`

### Valores de escena

- `startPosition = (-80.91, 7.89, -194.5)`
- Referencias cableadas: `bus`, `fareBoard`, `cityRouteManager`, `roadStreamer`, `perkService`, `splineSpawner`

### Secuencia de reset (al iniciar run)

1. Obtiene pose de spawn con `SplineSpawnSelector.TryGetRandomSpawnPose`. Si falla, usa `startPosition`.
2. Pone el bus en la pose y pone a cero sus velocidades (lineal y angular).
3. Llama `bus.ResetRuntimeState()` (reset de boost, cooldown, dirección, datos visuales).
4. `Physics.SyncTransforms()`.
5. Limpia `FareBoard`.
6. Llama `InitCityRoutes`, `InitRoad` y `ResetRunPerks`.

### Bug conocido

`CityRouteManager` **también** ejecuta `InitCityRoutes` al recibir `GameStateChanged`, por lo que la inicialización de rutas se ejecuta **dos veces** al iniciar una run (ver JUEGO/12).

## 💾 SaveController (en el flujo)

**Archivo:** `_GameEncava/Save/SaveController.cs`

- `saveManager` y `flow` cableados en escena; `saveSlot = 0`.
- `Start()` llama `saveManager.Load(saveSlot)` **sin guarda de null** sobre `saveManager`.
- Guarda en `GameOver`, al entrar a `Shop`, en `OnApplicationQuit` y en `OnApplicationPause(true)`.
- `ClearSave()` borra el guardado y también el leaderboard.
- `Reset()` reinicia el estado de guardado.

---

*Véase `JUEGO/01-VISION-BUCLES.md` para el recorrido general y `JUEGO/12-PENDIENTES-BUGS.md` para los bugs de este módulo.*
