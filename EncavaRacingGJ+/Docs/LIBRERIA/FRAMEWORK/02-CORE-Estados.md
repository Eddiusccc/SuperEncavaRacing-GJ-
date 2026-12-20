# 🎮 FRAMEWORK / 02 — Core: Estados y StateMachine

**Archivos:** `_Frameworks/StateMachine/StateMachine.cs`, `IState.cs`, `DelegateState.cs`  
**Namespace:** `Framework.States`

## ¿Qué es?

Una máquina de estados finita genérica y reutilizable. Un estado implementa `IState` con `Enter()`, `Tick(float deltaTime)` y `Exit()`. `StateMachine` almacena transiciones condicionales por estado de origen, además de transiciones "any state" (activas desde cualquier estado), y expone el evento `StateChanged(IState previous, IState current)`.

## Piezas clave

### `IState`
```csharp
public interface IState
{
    void Enter();   // al entrar al estado
    void Tick(float deltaTime); // cada frame mientras está activo
    void Exit();    // al salir del estado
}
```

### `DelegateState`
Estado construido a partir de delegados (`Action` / `Action<float>`), útil para definir estados rápidos sin crear clases.

### `StateMachine`
- `Current`: estado activo.
- `StateChanged`: evento lanzado al cambiar de estado.
- Se registran transiciones con destino y una condición (`Func<bool>`).
- Las transiciones `anyTransition` se evalúan desde cualquier estado.

## Uso en el juego

El juego no usa `StateMachine` directamente para el flujo principal; usa `GameFlow` (`_GameEncava/Flow/GameFlow.cs`) sobre el enum de estados del framework:

**Archivo:** `_Frameworks/Core/Events/GameStateChanged.cs`  
**Namespace:** `Framework.Core`

```csharp
public enum GameState
{
    Menu,
    Playing,
    Paused,
    GameOver,
    Shop,
    PerkSelection
}

public readonly struct GameStateChanged
{
    public readonly GameState Previous;
    public readonly GameState Current;
    public GameStateChanged(GameState previus, GameState current) { ... }
}
```

`GameFlow` inicializa con `startingState` (en escena: `0` = `Menu`), publica `GameStateChanged` en cada transición y `GameplayInputChanged` para activar/desactivar el input de gameplay. Véase `JUEGO/03-MODULO-FLUJO.md` para las transiciones exactas.

## Problemas conocidos

- El nombre del parámetro del constructor de `GameStateChanged` está escrito como `previus` (typo en el código fuente).
- `GameFlow.RequestShop` no guarda precondiciones y llama `FindAnyObjectByType<ShopScreen>().ChangeContainersFirstTime()` directamente (ver JUEGO/12).

---

*Véase `JUEGO/03-MODULO-FLUJO.md` para el uso real de estos estados en Super Bus Racing.*
