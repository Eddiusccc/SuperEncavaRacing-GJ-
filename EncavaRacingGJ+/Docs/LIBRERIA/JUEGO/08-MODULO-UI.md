# 🖥️ 08 — Módulo: UI

> `UIFlowController`, pantallas y widgets del HUD, con la jerarquía real de `UI Canvas.prefab` y el comportamiento exacto de cada pantalla.

## 🏗️ Jerarquía de `UI Canvas.prefab`

La instancia en escena lleva `ScreenManager` y `UIFlowController`. Pantallas (empezando ocultas con `CanvasGroup`):

| Pantalla | Clase | Archivo | Estado inicial |
|----------|-------|---------|----------------|
| Menú principal | `MainMenuScreen` | `MainManuScreen.cs` (clase `MainMenuScreen`) | oculta |
| Juego / HUD | — | widgets sueltos | visible |
| Pausa | `PauseScreen` | `PauseScreen.cs` | oculta |
| Game Over | `GameOverScreen` | `GameOverScreen.cs` | oculta |
| Tienda | `ShopScreen` | `ShopScreen.cs` | oculta |
| Selección de perk | `PerkSeleccionScreen` | `PerkSelectionScreen.cs` (clase anidada `PerkButton`) | oculta |
| Leaderboard | `LeaderboardScreen` | `LeaderboardScreen.cs` | oculta |

Hijos notables: botones de confirmar, menú, reintentar, settings, leaderboard, borrar guardar, textos de puntuación/breakdown/objetivos/récord, `PostIts`, `Logo`, `Money` (con `MoneyLabel`), `TitleText`, `Locker`, `Upgrade_Screen`, `Button Refresh`, `Shop_StartRunButton`, etc.

## 🎛️ UIFlowController

**Archivo:** `_GameEncava/UI/UIFlowController.cs`

- Mapea cada `GameState` a su pantalla correspondiente.
- En `Awake`: añade listener de audio `PlayUIConfirm` a **todos los `Button` bajo `ScreenManager`**.
- Sonido en el cambio de selección (navegación).
- Pop a HUD desde `Paused` o `PerkSelection`.
- En `Start`: sincroniza con `GameFlow`.

## 📺 Pantallas y comportamiento

### GameOverScreen
- `OnShown` llama `TryFinishRun` como fallback si la puntuación no se cerró.
- Muestra `ScoreLabel`, `BreakdownLabel`, `ObjectivesLabel`, `RecordLabel`, textos "Game Over".
- `"No Saves Found"` si no hay partidas guardadas.
- Empuja la puntuación al leaderboard.
- Botones: Reintentar, Menú, Tienda, Leaderboard.

### MainMenuScreen (archivo `MainManuScreen.cs`, clase `MainMenuScreen`)
- Borrar guardar con confirmación.
- Ver leaderboard.
- Iniciar partida.

### PauseScreen
- Botones: Resumir, Menú, Ajustes, Leaderboard.

### PerkSeleccionScreen / PerkButton
- `RequestPerkSelection` abre la selección; `RequestResume` vuelve al juego.
- Botón de confirmar habilitado solo con selección.
- `Setup(null)` retorna temprano y deja botones obsoletos (bug).
- `OnPerkSelected(index)` indexa `currentChoices.Length` sin null guard (bug potencial).

### ShopScreen
- Ver `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md` (bug `RefreshContainers` fuera de rango, `ChangeContainersFirstTime`, `BuyUpgrade`).

### LeaderboardScreen
- Muestra **máximo 3 entradas**, formato top-3.
- Abre desde menú, pausa y game over.

## 🧩 Widgets del HUD

| Widget | Archivo | Evento que consume | Qué muestra |
|--------|---------|--------------------|-------------|
| `TimerWidget` | `_GameEncava/UI/TimerWidget.cs` | `TimeChanged` | tiempo restante |
| `MoneyWidget` | `_GameEncava/UI/MoneyWidget.cs` | `MoneyChanged` | dinero |
| `SpeedWidget` | `_GameEncava/UI/SpeedWidget.cs` | `BusSpeedChanged` | velocidad |
| `PassengersWidget` | `_GameEncava/UI/PassengersWidget.cs` | `FaresChanged` | pasajeros a bordo / capacidad |
| `ScoreWidget` | `_Frameworks/UI/Widget/ScoreWidget.cs` | `ScoreChanged` | puntuación |
| `DayClockWidget` | `_GameEncava/UI/DayClockWidget.cs` | `DayTimeChanged` | hora del día |
| `CityStopsWidget` | `_GameEncava/UI/CityStopsWidget.cs` | conteos de paradas | paradas recogida/entrega |
| `WaypointArrow` | `_GameEncava/UI/WaypointArrow.cs` | `TargetDestinationChanged` | flecha y distancia al destino |
| `UITestPublisher` | `_GameEncava/UI/UITestPublisher.cs` | — | solo prueba/depuración |
| `Billboard` | `_GameEncava/Visual25D/Billboard.cs` | — | visual 2.5D de pasajeros |

## 🔊 Sonido en UI

Todos los botones bajo `ScreenManager` reciben `PlayUIConfirm` al `Awake` de `UIFlowController`. Los cambios de selección en navegación también suenan.

## ⚠️ Problemas conocidos

| ID | Problema |
|----|----------|
| B-24 | clase `InteractPromtWidget` (typo) en `_Frameworks/UI/Widget/InteractPromptWidget.cs` |
| B-25 | archivo `MainManuScreen.cs` vs clase `MainMenuScreen` |
| — | `ShopScreen.RefreshContainers` IndexOutOfRange posible |
| — | `PerkSeleccionScreen.Setup(null)` deja botones obsoletos |

---

*Véase `FRAMEWORK/03-UI-ScreenManager.md`, `04-UI-UIScreen.md`, `11-UI-WIDGETS-E-INTERFACES.md`; `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md` para tienda y perks; `JUEGO/12-PENDIENTES-BUGS.md`.*
