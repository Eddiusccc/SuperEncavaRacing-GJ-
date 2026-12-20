# 📱 FRAMEWORK / 04 — UI: UIScreen

**Archivo:** `_Frameworks/UI/UIScreen.cs`  
**Namespace:** `Framework.UI`  
**Tipo:** `MonoBehaviour` abstracto de base, `[RequireComponent(typeof(CanvasGroup))]`

## ¿Qué es?

Clase base para pantallas de UI. Oculta con `CanvasGroup` en lugar de `SetActive(false)` porque **un objeto desactivado no recibe eventos del `EventBus`**; con `CanvasGroup` la pantalla sigue activa, solo invisible y sin interacción.

## API y comportamiento

| Miembro | Descripción |
|---------|-------------|
| `firstSelected` | Objeto o botón que se selecciona automáticamente al abrir (ideal para teclado/mando). |
| `IsVisible` | `true` si la pantalla está mostrada. |
| `Show()` | Establece visible (`alpha = 1`, `interactable = true`, `blocksRaycasts = true`). |
| `Hide()` | Establece invisible (`alpha = 0`, `interactable = false`, `blocksRaycasts = false`). |
| `Awake()` | Obtiene el `CanvasGroup` y llama `SetVisible(false)`. |

## Uso en el juego

Todas las pantallas de Super Bus Racing heredan de `UIScreen` o integran su lógica de visibilidad: `ShopScreen`, `GameOverScreen`, `PauseScreen`, `PerkSeleccionScreen`, `LeaderboardScreen`, `MainMenuScreen`, etc. Véase `JUEGO/08-MODULO-UI.md`.

---

*Véase `FRAMEWORK/03-UI-ScreenManager.md` para la pila que contiene estas pantallas.*
