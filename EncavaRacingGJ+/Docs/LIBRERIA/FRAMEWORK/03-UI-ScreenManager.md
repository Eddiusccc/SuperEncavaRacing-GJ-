# 🖥️ FRAMEWORK / 03 — UI: ScreenManager

**Archivo:** `_Frameworks/UI/ScreenManager.cs`  
**Namespace:** `Framework.UI`  
**Tipo:** `MonoBehaviour` (debe estar en escena, típicamente junto a `UIFlowController` del juego)

## ¿Qué es?

Gestiona una **pila (Stack) de pantallas activas** (`UIScreen`). Permite navegación estructurada con `Push`, `Pop` y `Clear`, manteniendo historial de navegación. Las pantallas se ocultan con `CanvasGroup` (no con `SetActive(false)`), para que sigan vivas, reciban eventos del `EventBus` y solo queden invisibles e ininteractivas.

## API pública

| Miembro | Descripción |
|---------|-------------|
| `Current` | Pantalla en la cima de la pila (o `null`). |
| `ActiveScreensCount` | Cantidad de pantallas apiladas. |
| `Push(UIScreen screen)` | Añade una pantalla a la pila y la muestra. |
| `Pop()` | Quita la pantalla actual y muestra la anterior. |
| `Clear()` | Vacía la pila y oculta todas las pantallas. |

## Comportamiento en `Awake`

Recorre la lista serializada `screens`; para cada pantalla no nula activa su GameObject (esto dispara su `Awake`, que la deja invisible con el `CanvasGroup`) y la registra en el diccionario `byType` claveada por tipo.

## Uso en el juego

`_GameEncava/UI/UIFlowController.cs` usa `ScreenManager` para mapear cada `GameState` a su pantalla correspondiente (menú, juego, pausa, game over, tienda, selección de perks, leaderboard…). Véase `JUEGO/08-MODULO-UI.md`.

---

*Véase `FRAMEWORK/04-UI-UIScreen.md` para la base de cada pantalla.*
