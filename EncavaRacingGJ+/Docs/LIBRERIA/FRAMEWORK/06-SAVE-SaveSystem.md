# 💾 FRAMEWORK / 06 — Save: SaveSystem

**Archivos:** `_Frameworks/Save/SaveManager.cs`, `_Frameworks/Save/SaveRegistry.cs`, `_Frameworks/Save/ISaveable.cs`  
**Namespace:** `Framework.Save` (salvo `ISaveable`, que vive en `_Frameworks/Save/ISaveable.cs` bajo `Framework.Save`)

## Piezas del framework

### `ISaveable`
Interfaz que cualquier sistema guardable debe implementar. Permite registrar el sistema en el registro de guardado y serializar su estado.

### `SaveContainer`
Contenedor serializable con dos listas paralelas: `keys` (identificadores) y `payloads` (datos serializados, normalmente JSON).

### `SaveManager`
MonoBehaviour persistente entre escenas (singleton) que gestiona la carga y guarda mediante `PlayerPrefs`. Registra sistemas `ISaveable`, guarda por claves y slots, y expone eventos `GameSaved` / `GameLoaded`.

### `SaveRegistry`
Registro de sistemas guardables por identificador.

## Cómo lo usa el juego (`_GameEncava/Save/SaveController.cs`)

`SaveController` está cableado en la escena con `saveManager` y `flow`, y `saveSlot = 0`:

- **Carga:** en `Start()` llama `saveManager.Load(saveSlot)` (sin guarda de null sobre `saveManager` → posible `NullReferenceException` si no está asignado).
- **Guarda:** al terminar la partida (`GameOver`), al entrar a la tienda (`Shop`), al salir de la aplicación (`OnApplicationQuit`) y al pausar con aplicación en segundo plano (`OnApplicationPause(true)`).
- **Limpieza:** `ClearSave()` borra el guardado y también el leaderboard.
- **Reset:** `Reset()` reinicia el estado de guardado.

### Save IDs reales (ejemplo de integración)

- `Wallet` → `game.wallet`
- `UpgradeService` → `game.upgrades`
- `ReputationService` → persiste niveles/puntos por parada (implementa `ISaveable`; ver JUEGO/05 y JUEGO/09)

> El guardado **sí está activo y cableado** en la escena actual. Corregir afirmaciones obsoletas que decían que no se usaba.

## Problemas conocidos

- `SaveController.Start()` no valida que `saveManager` no sea null antes de llamar `Load`.
- `ReputationService.ResetForNewRun()` está vacío: la reputación persiste entre runs (ver JUEGO/12, B-27).
- `ClearSave()` también limpia el leaderboard, efecto colateral a tener en cuenta.

---

*Véase `JUEGO/09-MODULO-GUARDADO.md` para el flujo de guardado real de Super Bus Racing.*
