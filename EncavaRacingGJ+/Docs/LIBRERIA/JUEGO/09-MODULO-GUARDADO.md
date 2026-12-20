# 💾 09 — Módulo: Guardado

> `SaveController`, `SaveManager`, `SaveRegistry` y `ISaveable`: cómo persiste Super Bus Racing, con los **save ids reales** y los momentos de carga/guarda.

## 🗄️ Piezas del framework

| Clase | Archivo | Namespace | Rol |
|-------|---------|-----------|-----|
| `ISaveable` | `_Frameworks/Save/ISaveable.cs` | `Framework.Save` | interfaz de sistemas guardables |
| `SaveManager` | `_Frameworks/Save/SaveManager.cs` | `Framework.Save` | singleton persistente, PlayerPrefs, `SaveContainer` |
| `SaveRegistry` | `_Frameworks/Save/SaveRegistry.cs` | `Framework.Save` | registro de saveables por id |
| `SaveContainer` | dentro de `SaveManager.cs` | `Framework.Save` | claves y payloads serializados |

## 🎮 SaveController (uso real del juego)

**Archivo:** `_GameEncava/Save/SaveController.cs`

Cableado en escena con `saveManager`, `flow` y `saveSlot = 0`.

| Momento | Acción |
|---------|--------|
| `Start()` | `saveManager.Load(saveSlot)` (**sin null guard** sobre `saveManager`) |
| `GameOver` | guarda la partida |
| entrar a `Shop` | guarda la partida |
| `OnApplicationQuit()` | guarda |
| `OnApplicationPause(true)` | guarda (app en segundo plano) |
| `ClearSave()` | borra guardado **y leaderboard** |
| `Reset()` | reinicia estado de guardado |

> El guardado **sí está activo y cableado** en la escena actual. Corregir afirmaciones obsoletas de "el guardado no se usa".

## 🔑 Save IDs reales

| Sistema | Save id |
|---------|---------|
| `Wallet` | `game.wallet` |
| `UpgradeService` | `game.upgrades` |
| `ReputationService` | niveles/puntos por parada (`ISaveable`) |

## 🔁 Cómo añadir un sistema guardable

1. Implementar `ISaveable` en la clase del sistema.
2. Registrarlo en `SaveRegistry` con un id único.
3. Serializar su estado en el payload (JSON) al guardar y restaurarlo al cargar.
4. Asignar la referencia a `SaveController` si debe guardar en Game Over/tienda/salida.

## ⚠️ Problemas conocidos

| ID | Problema |
|----|----------|
| — | `SaveController.Start()` llama `saveManager.Load` sin comprobar null |
| B-27 | `ReputationService.ResetForNewRun()` vacío: la reputación persiste entre runs |
| — | `ClearSave()` también borra el leaderboard (efecto colateral) |

---

*Véase `FRAMEWORK/06-SAVE-SaveSystem.md` para el framework de guardado; `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md` para `game.wallet`/`game.upgrades`; `JUEGO/12-PENDIENTES-BUGS.md`.*
