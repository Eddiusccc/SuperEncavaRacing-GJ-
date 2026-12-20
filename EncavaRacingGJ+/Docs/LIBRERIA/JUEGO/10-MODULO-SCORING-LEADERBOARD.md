# 🏆 10 — Módulo: Scoring y leaderboard

> `RunScore`, objetivos, `RunResult` y `LeaderboardService`, con la **fórmula exacta** y los **valores de escena**.

## 📊 RunScore

**Archivo:** `_GameEncava/Scoring/RunScore.cs`

### Valores de escena (objetivos base)

| Objetivo | Meta | Bonus |
|----------|------|-------|
| Tiempo sobrevivido | 120 s | +250 |
| Pasajeros entregados | 12 | +300 |
| Paradas visitadas | 5 | +200 |
| Dinero ganado | 200 | +400 |
| Objetivos personalizados | (ninguno) | — |

### Fórmula de puntuación

```
score = pasajerosDelivered * 100
        + dineroGanado * 0.5
        + (dineroGanado / max(pasajerosDelivered, 1)) * 25
        + bonus de objetivos completados
```

### Estructuras

- `RunStats`: `SurvivedSeconds`, `Deliveries`, `PassengersDelivered`, `StopsVisited`, `MoneyEarned` (solo de esta run, sin dinero persistente ni mejoras compradas).
- `IRunObjective`: contrato extensible; un objetivo nuevo solo lee de `RunStats`.
- `ThresholdObjective`, `ObjectiveConfig`: objetivos concretos basados en umbrales.
- `RunResult`: desglose de puntuación y textos de objetivos.

### Flujo

- `BeginRun()` / `TryFinishRun()` son **idempotentes**.
- `survivedSeconds += Time.deltaTime` (se detiene en pausa).
- Escucha `FareDelivered`, `BusArrivedAtStop`, eventos de dinero, etc.
- `PublishScore()` publica `ScoreChanged` con **dedup** mediante `lastPublishedScore`; al terminar publica forzadamente aunque no haya cambiado.
- `TryFinishRun()` publica `ScoreChanged` + `RunFinished` después de que `LeaderboardService` procese su handler.

## 🏅 LeaderboardService

**Archivo:** `_GameEncava/Scoring/LeaderboardService.cs`

| Campo | Valor en escena | Default script |
|-------|-----------------|----------------|
| `prefsKey` | `SuperBusRacing_Leaderboard_v1` | — |
| `maxEntries` | 10 | 3 |
| prefijo editor | `Editor_` | — |

### Comportamiento

- Ordena por **score descendente**, luego por fecha (ordinal).
- `NewHighScore` solo cuando es el **nuevo primer puesto**.
- `Clear()` borra el leaderboard.
- Persiste mediante PlayerPrefs (clave + prefijo en editor).
- Maneja `RunFinished` y publica `NewHighScore`.

## 🖥️ Pantallas relacionadas

| Pantalla | Qué hace con scoring |
|----------|----------------------|
| `GameOverScreen` | `OnShown` llama `TryFinishRun` como fallback; muestra score, breakdown, objetivos, récord; `"No Saves Found"` si no hay guardado; empuja al leaderboard |
| `LeaderboardScreen` | muestra máximo 3 entradas, formato top-3 |
| `MainMenuScreen` / `PauseScreen` | acceso al leaderboard |

## ⚠️ Problemas conocidos

- `RunScore` usa comillas `#` en comentarios antiguos del código (documentar con `//` en la doc actual — ya corregido).
- `LeaderboardScreen` limita a 3 aunque el servicio permite 10 en escena.

---

*Véase `JUEGO/03-MODULO-FLUJO.md` (fin de run), `JUEGO/09-MODULO-GUARDADO.md` (persistencia), `JUEGO/08-MODULO-UI.md` (pantallas), `JUEGO/12-PENDIENTES-BUGS.md`.*
