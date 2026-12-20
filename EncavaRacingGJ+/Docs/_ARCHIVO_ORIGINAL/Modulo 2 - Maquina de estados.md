## Módulo 2: Máquina de estados

**Objetivo:** una máquina de estados pequeña y reutilizable que sirva para un enemigo, para el jugador y para el flujo del juego (Menú → Juego → Pausa → Game Over).

**Idea clave:** en lugar de un montón de `if (isJumping && !isDashing && ...)`, cada comportamiento es un **estado** (una clase con `Enter`, `Tick`, `Exit`), y las **transiciones** son reglas "si pasa X, ve al estado Y".

### 2.1 Estructura

```
_Framework/StateMachine/
  Framework.StateMachine.asmdef   (refs: Framework.Core; Root Namespace: Framework.States)
  IState.cs
  StateMachine.cs
  DelegateState.cs
```

Una decisión de diseño: no usamos `StateMachine<T>` genérica. El "contexto" (el enemigo, el jugador) se pasa por constructor a cada estado. Es más simple de aprender y funciona igual.

### 2.2 `IState`

**`StateMachine/IState.cs`**

```csharp
namespace Framework.States
{
    public interface IState
    {
        void Enter();                 // al entrar al estado
        void Tick(float deltaTime);   // cada frame mientras está activo
        void Exit();                  // al salir del estado
    }
}
```

### 2.3 La máquina

**`StateMachine/StateMachine.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace Framework.States
{
    public class StateMachine
    {
        class Transition
        {
            public readonly IState To;
            public readonly Func<bool> Condition;

            public Transition(IState to, Func<bool> condition)
            {
                To = to;
                Condition = condition;
            }
        }

        readonly Dictionary<IState, List<Transition>> transitions = new();
        readonly List<Transition> anyTransitions = new();

        public IState Current { get; private set; }

        // (estado anterior, estado nuevo)
        public event Action<IState, IState> StateChanged;

        public void AddTransition(IState from, IState to, Func<bool> condition)
        {
            if (!transitions.TryGetValue(from, out var list))
                transitions[from] = list = new List<Transition>();
            list.Add(new Transition(to, condition));
        }

        // Transición que se evalúa desde CUALQUIER estado (ej: morir)
        public void AddAnyTransition(IState to, Func<bool> condition)
            => anyTransitions.Add(new Transition(to, condition));

        public void SetState(IState next)
        {
            if (next == null || next == Current) return;

            var previous = Current;
            previous?.Exit();
            Current = next;
            Current.Enter();
            StateChanged?.Invoke(previous, next);
        }

        public void Tick(float deltaTime)
        {
            var transition = FindTransition();
            if (transition != null) SetState(transition.To);
            Current?.Tick(deltaTime);
        }

        Transition FindTransition()
        {
            // Las transiciones "desde cualquiera" tienen prioridad
            foreach (var t in anyTransitions)
                if (t.Condition()) return t;

            if (Current != null && transitions.TryGetValue(Current, out var list))
                foreach (var t in list)
                    if (t.Condition()) return t;

            return null;
        }
    }
}
```

### 2.4 `DelegateState`: estados rápidos sin crear una clase

**`StateMachine/DelegateState.cs`**

```csharp
using System;

namespace Framework.States
{
    public class DelegateState : IState
    {
        readonly Action onEnter;
        readonly Action<float> onTick;
        readonly Action onExit;

        public DelegateState(Action enter = null, Action<float> tick = null, Action exit = null)
        {
            onEnter = enter;
            onTick = tick;
            onExit = exit;
        }

        public void Enter() => onEnter?.Invoke();
        public void Tick(float deltaTime) => onTick?.Invoke(deltaTime);
        public void Exit() => onExit?.Invoke();
    }
}
```

### 2.5 Conceptos nuevos

| Concepto | Explicación |
| --- | --- |
| `Func<bool>` | Una variable que guarda una función que no recibe nada y devuelve `bool`. Es la "condición" de la transición |
| Lambda `() => x > 3` | Una función sin nombre escrita en una línea. Aquí: "una función que devuelve si x > 3". Captura las variables de alrededor |
| `class Transition` anidada | Clase privada dentro de otra. Solo `StateMachine` la usa |
| `Dictionary<IState, List<Transition>>` | Para cada estado, la lista de transiciones que salen de él |
| `out var list` | Declara la variable al mismo tiempo que se llena en `TryGetValue` |
| `transitions[from] = list = new List<...>()` | Asignación encadenada: crea la lista, la guarda en la variable y en el diccionario |
| Parámetros opcionales y nombrados | `new DelegateState(enter: () => ...)`: `enter:` indica cuál parámetro estás pasando; los demás quedan en `null` |
| `previous?.Exit()` | Llama a `Exit` solo si `previous` no es `null` (primer estado) |

### 2.6 Ejemplo 1: un enemigo simple (Patrullar → Perseguir)

Carpeta `_Samples/StateMachine_Demo/` con `Samples.StateMachineDemo.asmdef` que referencia `Framework.Core`, `Framework.Input` y `Framework.StateMachine`.

**`EnemyStates.cs`**

```csharp
using Framework.States;
using UnityEngine;

public class IdleState : IState
{
    public void Enter() => Debug.Log("Enemigo: quieto");
    public void Tick(float deltaTime) { }
    public void Exit() { }
}

public class ChaseState : IState
{
    readonly Transform self;
    readonly Transform target;
    readonly float speed;

    public ChaseState(Transform self, Transform target, float speed)
    {
        this.self = self;
        this.target = target;
        this.speed = speed;
    }

    public void Enter() => Debug.Log("Enemigo: persiguiendo");

    public void Tick(float deltaTime)
    {
        Vector3 goal = new Vector3(target.position.x, self.position.y, target.position.z);
        self.position = Vector3.MoveTowards(self.position, goal, speed * deltaTime);

        Vector3 dir = goal - self.position;
        if (dir.sqrMagnitude > 0.001f)
            self.rotation = Quaternion.LookRotation(dir);
    }

    public void Exit() { }
}
```

**`EnemyAI.cs`**

```csharp
using Framework.States;
using UnityEngine;

public class EnemyAI : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float chaseRange = 8f;
    [SerializeField] float speed = 3f;

    readonly StateMachine fsm = new();

    void Awake()
    {
        var idle = new IdleState();
        var chase = new ChaseState(transform, target, speed);

        fsm.AddTransition(idle, chase, () => InRange());
        fsm.AddTransition(chase, idle, () => !InRange());

        fsm.SetState(idle);
    }

    bool InRange()
        => Vector3.Distance(transform.position, target.position) < chaseRange;

    void Update() => fsm.Tick(Time.deltaTime);
}
```

| Función de Unity | Qué hace |
| --- | --- |
| `Vector3.Distance(a, b)` | Distancia entre dos puntos |
| `Vector3.MoveTowards(actual, meta, maxPaso)` | Acerca `actual` a `meta` sin pasarse. `maxPaso` es la distancia máxima por llamada |
| `Quaternion.LookRotation(dir)` | Rotación que mira en la dirección `dir` |
| `sqrMagnitude` | Longitud al cuadrado. Más rápido que `magnitude` y suficiente para comparar con un umbral |

**Prueba:** crea un cubo `Enemy` con `EnemyAI`, otro cubo `Target`, y arrastra `Target` al campo. Mueve el `Target` en la escena (en Play) y observa los logs y el movimiento.

### 2.7 Ejemplo 2: el flujo del juego (Menú → Juego → Pausa → Game Over)

Este sí lo usarás en tu proyecto real: va en `_Game/Flow/GameFlow.cs`.

```
        start                    pause
 Menu ─────────► Playing ◄──────────────► Paused
  ▲                │  │                      │
  │ menu           │  └─► GameOver           │ menu
  └────────────────┴────────┬────────────────┘
                            │ start (reintentar)
                            └──────► Playing
```

**`GameFlow.cs`**

```csharp
public class GameFlow : MonoBehaviour
{
    [SerializeField] InputReader input;
    readonly StateMachine fsm = new();
    IState menuState;
    IState playing;
    GameState current = GameState.Menu;

    bool startRequested, pauseRequested, gameOverRequested, menuRequested;

    // Métodos públicos: Los botones de la UI los llaman
    public void RequestStart()      => startRequested = true;
    public void RequestPauseToggle() => pauseRequested = true;
    public void RequestGameOver()   => gameOverRequested = true;
    public void RequestMenu()       => menuRequested = true;

    void Awake()
    {
        menuState = new DelegateState(enter: () => Enter(GameState.Menu, 1f, false));
        playing = new DelegateState(enter: () => Enter(GameState.Playing, 1f, true));
        var paused = new DelegateState(enter: () => Enter(GameState.Paused, 0f, false));
        var gameOver = new DelegateState(enter: () => Enter(GameState.GameOver, 0f, false));

        fsm.AddTransition(menuState, playing,  () => startRequested);
        fsm.AddTransition(playing,   paused,   () => pauseRequested);
        fsm.AddTransition(paused,    playing,  () => pauseRequested);
        fsm.AddTransition(playing,   gameOver, () => gameOverRequested);
        fsm.AddTransition(paused,    menuState,() => menuRequested);
        fsm.AddTransition(gameOver,  menuState,() => menuRequested);
        fsm.AddTransition(gameOver,  playing,  () => startRequested);
    }

    // Start (y no Awake) para que la UI ya esté subscrita cuando publiquemos

    // Start corre cuando todos ya hicieron su Awake / OnEnable
    void Start() => fsm.SetState(menuState);

    void OnEnable() => input.PausePressed += OnPausePressed;
    void OnDisable() => input.PausePressed -= OnPausePressed;
    void OnDestroy() => Time.timeScale = 1f; // Restaura el congelado de pantalla

    void OnPausePressed()
    {
        if (current == GameState.Playing || current == GameState.Paused)
            pauseRequested = true;
    }

    // unscaledDeltaTime: sigue contando aunque el juego esté en pausa
    void Update()
    {
        // Tiempo real entre frames, ignora timeScale. Sive para UI y menús
        fsm.Tick(Time.unscaledDeltaTime); 
    }

    void Enter(GameState next, float timeScale, bool gameplayInput)
    {
        startRequested = pauseRequested = gameOverRequested = menuRequested = false;

        Time.timeScale = timeScale;
        if (gameplayInput) input.EnableGameplay();
        else input.DisableGameplay();

        var previous = current;
        current = next;
        EventBus.Publish(new GameStateChanged(previous, next));
    }

    [ContextMenu("Test: Start")]        void TestStart()    => RequestStart();
    [ContextMenu("Test: Game Over")]    void TestGameOver() => RequestGameOver();
    [ContextMenu("Test: Menu")]         void TestMenu()     => RequestMenu();

}
```

**Cómo funciona:**

- Los botones y eventos no cambian el estado directamente: **activan una bandera** (`startRequested`...).
- Las **transiciones** leen esas banderas. Al entrar a cualquier estado, `Enter(...)` apaga todas las banderas para que no se arrastren.
- Cada estado decide tres cosas: el `Time.timeScale` (0 congela el juego), si el input de gameplay está activo, y publica `GameStateChanged` para que la UI reaccione.

| Función de Unity | Qué hace |
| --- | --- |
| `Time.timeScale` | Velocidad del tiempo del juego. `1` normal, `0` congelado. Afecta a `Time.deltaTime`, la física y las animaciones |
| `Time.unscaledDeltaTime` | Tiempo real entre frames, ignora `timeScale`. Sirve para UI y menús durante la pausa |
| `Start` vs `Awake` | `Awake` y `OnEnable` pueden ejecutarse en distinto orden entre objetos; `Start` corre cuando todos ya hicieron su `Awake`/`OnEnable` |
| `OnDestroy` | Se llama al destruir el objeto. Aquí restauramos `timeScale` para no dejar el editor congelado |

**Nota de diseño:** `HealthChanged` no dice *quién* cambió de vida. Si el enemigo también publica ese evento, la barra del jugador reaccionaría a él. Cuando tengas enemigos con `Health`, añade un campo `GameObject Owner` al evento y haz que `HealthBar` filtre por el jugador.

### 2.8 Prueba: logger de estados

**`GameStateLogger.cs`** en la demo:

```csharp
using Framework.Core;
using UnityEngine;

public class GameStateLogger : MonoBehaviour
{
    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnChanged);

    void OnChanged(GameStateChanged e)
        => Debug.Log($"Estado: {e.Previous} -> {e.Current}");
}
```

1. Escena con un objeto `Flow` con `GameFlow` (arrastra el asset `InputReader`) y `GameStateLogger`.
2. Play: debe salir `Menu -> Menu` (estado inicial).
3. Clic derecho en `GameFlow` → **Test: Start**: `Menu -> Playing`.
4. Pulsa **Escape**: `Playing -> Paused`. Otra vez: `Paused -> Playing`.
5. **Test: Game Over**, luego **Test: Menu**.

### 2.9 Errores comunes

| Síntoma | Causa |
| --- | --- |
| El juego queda congelado al salir del Play | `timeScale` en 0. Verifica el `OnDestroy`, o pon `Time.timeScale = 1` en consola |
| Escape no hace nada | Falta arrastrar `InputReader`, o el estado actual es Menu/GameOver (solo pausa en Playing/Paused) |
| El estado cambia dos veces seguidas | Una transición "desde cualquiera" siempre verdadera. Revisa condiciones |
| El logger no recibe el primer estado | Estás publicando en `Awake`. Hazlo en `Start` |

### 2.10 Checkpoint

- [x] El enemigo cambia entre quieto y persecución según la distancia.
- [x] El flujo Menu → Playing → Paused → Playing → GameOver → Menu funciona en el log.
- [x] Sabes explicar por qué las transiciones leen banderas en vez de que cada botón cambie el estado.

---
