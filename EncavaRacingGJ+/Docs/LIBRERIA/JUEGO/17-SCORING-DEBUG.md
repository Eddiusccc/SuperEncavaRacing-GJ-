# 🧪 17 — Depuración de scoring

> `ScoringValidationDebug`: herramienta de prueba (`[ContextMenu]`) para forzar eventos y volcar estado de scoring y leaderboard por consola. Solo para desarrollo/testing.

**Archivo:** `_GameEncava/Scoring/ScoringValidationDebug.cs`

## ¿Qué es?

MonoBehaviour con menú contextual (`[ContextMenu]`) en el inspector. Permite simular entregas, forzar Game Over, probar idempotencia de `TryFinishRun`, insertar scores de prueba y volcar el leaderboard y el `PlayerPrefs` crudo. **No forma parte del flujo de juego normal.**

## Campos serializados

| Campo | Valor por defecto | Uso |
|-------|-------------------|-----|
| `passengers` | 1 | Pasajeros simulados en entrega de prueba. |
| `reward` | 100 | Recompensa simulada en entrega de prueba. |

## Opciones del menú contextual

| Opción | Qué hace |
|--------|----------|
| **TEST 0: volcar estado** | Muestra `RunScore.LastResult`, `RunScore.Stats` (pasajeros, dinero, paradas, entregas, segundos) y cantidad de entradas del leaderboard. |
| **TEST 1: simular entrega** | Publica `FareDelivered(1, 2, passengers, reward, 0, 1)` y vuelca estado. |
| **TEST 1: forzar GameOver** | Llama `GameFlow.RequestGameOver()` (solo si estado es `Playing`). |
| **TEST 1: cerrar run dos veces** | Llama `TryFinishRun()` dos veces y verifica que el leaderboard suba máximo 1 entrada (comprueba idempotencia). |
| **TEST 3: insertar scores de prueba** | Inserta 4 entradas de prueba (100, 900, 500, 900) con `LeaderboardEntry` y vuelca. |
| **TEST 3: volcar leaderboard + PlayerPrefs** | Muestra orden actual del leaderboard y el valor crudo de `PlayerPrefs` bajo clave `SuperBusRacing_Leaderboard_v1`. |

## Requisitos en escena

- `RunScore.Instance` y `LeaderboardService.Instance` deben existir (son singletons).
- Para forzar Game Over, debe haber un `GameFlow` en escena.

## Uso

1. Añade `ScoringValidationDebug` a un GameObject en escena.
2. En el inspector, usa los menús contextuales (clic derecho sobre el componente) para ejecutar cada prueba.
3. Revisa la Consola de Unity para el volcado.

> Solo para pruebas. No dejar este componente activo en builds de producción sin revisar.

---

*Véase `JUEGO/10-MODULO-SCORING-LEADERBOARD.md` para `RunScore`, `LeaderboardService` y `LeaderboardEntry`.*
