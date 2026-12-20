# Guía maestra: Framework modular para Game Jams en Unity 6.3 LTS

Esta guía es para trabajar **sin el chat**. Va de lo micro a lo macro: primero las piezas pequeñas (interfaces, eventos, datos) y después los módulos que se construyen encima. Todo el código está pensado para Unity 6.3 LTS.

## Cómo usar esta guía

Cada módulo sigue la misma estructura:

1. **Objetivo**: qué problema resuelve.
2. **Estructura**: carpetas, assembly y referencias.
3. **Paso a paso**: archivos con su código, en orden.
4. **Funciones y conceptos nuevos**: qué hace cada cosa que aparece.
5. **Prueba**: cómo comprobar que funciona.
6. **Errores comunes**.

Reglas de trabajo:

- Haz **un módulo por sesión** y no avances hasta que su prueba funcione.
- Copia el código tal cual la primera vez. Entenderlo viene mejor después de verlo funcionar.
- Si un error de compilación aparece, léelo de arriba hacia abajo: el **primer** error suele causar los demás.

### Tiempo estimado

| Módulo | Horas aprox. |
| --- | --- |
| Preparación + fundamentos | 2 a 3 |
| 1. Core + Input | 3 a 4 |
| 2. Máquina de estados | 2 a 3 |
| 3. Movimiento 3D + Cámaras | 5 a 7 |
| 4. Movimiento 2D | 3 a 4 |
| 5. UI / HUD | 3 a 4 |
| 6. Inventario | 3 a 4 |
| 7. Interacción + Diálogo | 4 a 5 |
| 8. Guardado | 2 a 3 |
| 9. Integración y checklist de jam | 1 a 2 |

---

## 0. Las 10 reglas de oro

1. **Un módulo = una carpeta + un `.asmdef`.** Si no está en la lista de referencias, no se puede usar.
2. **Las dependencias apuntan hacia abajo**, hacia Core. Nunca de lado entre módulos del mismo nivel.
3. **Interfaces compartidas viven en Core** (`IInteractable`, `IDamageable`, `ISaveable`...). Son el único punto que todos pueden ver.
4. **Datos en ScriptableObjects**, estado en componentes. El SO guarda lo que *es* el objeto; el componente guarda lo que *le está pasando*.
5. **Eventos por EventBus**. La UI escucha eventos y no referencia al jugador.
6. **Componentes pequeños**: `Health`, `Mover3D`, `Jumper`... Nada de un `PlayerController` de 800 líneas.
7. **Suscribirse en `OnEnable`, desuscribirse en `OnDisable`.** Siempre en pareja.
8. **Un archivo = un tipo**, y el nombre del archivo igual al de la clase.
9. **Lo específico de tu juego va en `_Game/`**, lo reutilizable en `_Framework/`.
10. **Cada módulo tiene su escena demo** en `_Samples/`.

---

## 1. Preparación del proyecto

### 1.1 Proyecto y paquetes

Crea el proyecto con la plantilla **Universal 3D** (sirve también para 2D). Abre *Window → Package Manager* y verifica en **Packages: In Project** o **Unity Registry** que tienes:

| Paquete | Para qué |
| --- | --- |
| **Input System** | Input nuevo, con acciones y rebinding |
| **Cinemachine** (3.x) | Cámaras |
| **Unity UI** (uGUI) | Canvas, Slider, Button. En Unity 6 incluye **TextMeshPro** |

### 1.2 Activar el Input System nuevo

*Edit → Project Settings → Player → Other Settings → Active Input Handling* → **Input System Package (New)**. Unity pedirá reiniciar el editor. Acepta.

### 1.3 Enter Play Mode Options (opcional pero recomendado)

*Edit → Project Settings → Editor → Enter Play Mode Options*. Si desactivas **Reload Domain**, entrar en Play es casi instantáneo. El riesgo es que las variables `static` conservan su valor entre ejecuciones. Por eso `EventBus` y `SaveRegistry` tienen un método `Reset()` con `[RuntimeInitializeOnLoadMethod]`: limpian todo al empezar a jugar.

### 1.4 Estructura de carpetas final

```
Assets/
  _Framework/
    Core/
      Events/
      Flags/
    Input/
    StateMachine/
    Movement/
      Common/
      3D/
      2D/
    CameraRig/
    Interaction/
    UI/
    Inventory/
    Dialogue/
    Save/
  _Samples/
    Core_Demo/
    Input_Demo/
    StateMachine_Demo/
    Movement3D_Demo/
    Movement2D_Demo/
    UI_Demo/
    Inventory_Demo/
    Dialogue_Demo/
    Save_Demo/
  _Game/
```

### 1.5 Los assemblies y sus referencias (la tabla más importante)

| Assembly (nombre del `.asmdef`) | Carpeta | Namespace | Referencias |
| --- | --- | --- | --- |
| `Framework.Core` | `Core/` | `Framework.Core` | *(ninguna)* |
| `Framework.Input` | `Input/` | `Framework.Inputs` | Core, `Unity.InputSystem` |
| `Framework.StateMachine` | `StateMachine/` | `Framework.States` | Core |
| `Framework.Movement` | `Movement/` | `Framework.Movement` | Core, Input |
| `Framework.CameraRig` | `CameraRig/` | `Framework.CameraRig` | Core, Input, `Unity.Cinemachine` |
| `Framework.Interaction` | `Interaction/` | `Framework.Interaction` | Core, Input |
| `Framework.UI` | `UI/` | `Framework.UI` | Core, `UnityEngine.UI`, `Unity.TextMeshPro` |
| `Framework.Inventory` | `Inventory/` | `Framework.Inventory` | Core, UI, `UnityEngine.UI`, `Unity.TextMeshPro` |
| `Framework.Dialogue` | `Dialogue/` | `Framework.Dialogue` | Core, UI, `UnityEngine.UI`, `Unity.TextMeshPro` |
| `Framework.Save` | `Save/` | `Framework.Save` | Core |
| `Game` | `_Game/` | `Game` | todos los que uses |
| `Samples.*` | cada demo | libre | los módulos que demuestre |

**Por qué algunos namespaces no coinciden con el nombre de la carpeta:**

- `Framework.Inputs` (con "s"): dentro de un namespace llamado `...Input`, la palabra `Input` apuntaría al namespace y no a la clase `UnityEngine.Input`.
- `Framework.States`: una clase `StateMachine` dentro de un namespace `StateMachine` genera ambigüedades.
- `Framework.CameraRig`: evita choques con la clase `Camera` de Unity.

**Cómo crear un assembly (receta que repites 10 veces):**

1. Clic derecho en la carpeta → *Create → Scripting → Assembly Definition*.
2. Nómbralo exactamente como en la tabla (ej. `Framework.Input`).
3. Inspector → **Root Namespace** con el namespace de la tabla.
4. **Assembly Definition References** → **+** → elige cada referencia de la tabla. En el selector aparecen todos los ensamblados disponibles, incluidos los de paquetes (`Unity.InputSystem`, `Unity.Cinemachine`, `UnityEngine.UI`, `Unity.TextMeshPro`).
5. **Apply**.

**Si ves** `The type or namespace name 'X' could not be found` y el paquete está instalado, falta una referencia en el `.asmdef` de esa carpeta. Es el error número uno.

> **Los `.asmdef` de las demos (`Samples.*`)** referencian los módulos que demuestran más `UnityEngine.UI` / `Unity.TextMeshPro` si usan UI.

---

## 2. Fundamentos (lo que ya practicaste)

Esta sección deja por escrito los ladrillos básicos. Si ya los tienes funcionando, verifica que tus archivos coinciden con estos.

### 2.1 Archivos base de Core

**`Core/Events/HealthChanged.cs`**

```csharp
namespace Framework.Core
{
    public readonly struct HealthChanged
    {
        public readonly int Current;
        public readonly int Max;

        public HealthChanged(int current, int max)
        {
            Current = current;
            Max = max;
        }
    }
}
```

**`Core/EventBus.cs`**

```csharp
using System;
using System.Collections.Generic;

namespace Framework.Core
{
    public static class EventBus
    {
        static readonly Dictionary<Type, Delegate> handlers = new();

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            handlers.TryGetValue(typeof(T), out var existing);
            handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (!handlers.TryGetValue(typeof(T), out var existing)) return;
            var result = Delegate.Remove(existing, handler);
            if (result == null) handlers.Remove(typeof(T));
            else handlers[typeof(T)] = result;
        }

        public static void Publish<T>(T evt) where T : struct
        {
            if (handlers.TryGetValue(typeof(T), out var d))
                (d as Action<T>)?.Invoke(evt);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(
            UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => handlers.Clear();
    }
}
```

**Conceptos clave de este archivo:**

| Concepto | Qué es |
| --- | --- |
| `static class` | Clase que no se instancia. Se usa como `EventBus.Publish(...)` desde cualquier sitio |
| `<T>` y `where T : struct` | Genéricos: el mismo código sirve para cualquier tipo de evento, pero solo structs |
| `struct` / `readonly` | Tipo por valor sin basura de memoria; `readonly` impide modificarlo después de crearlo |
| `Action<T>` | Variable que guarda una función que recibe un `T` y no devuelve nada |
| `Delegate.Combine / Remove` | Añaden o quitan una función de la lista de oyentes |
| `TryGetValue(key, out x)` | Busca en el diccionario sin lanzar error si no existe |
| `?.Invoke()` | Llama a la función solo si no es `null` |
| `[RuntimeInitializeOnLoadMethod]` | Unity ejecuta ese método automáticamente al iniciar el Play |

**`Core/IDamageable.cs`**

```csharp
namespace Framework.Core
{
    public interface IDamageable
    {
        void TakeDamage(int amount);
    }
}
```

**`Core/IHealable.cs`**

```csharp
namespace Framework.Core
{
    public interface IHealable
    {
        void Heal(int amount);
    }
}
```

**`Core/IInteractable.cs`**

```csharp
using UnityEngine;

namespace Framework.Core
{
    public interface IInteractable
    {
        string Prompt { get; }              // texto: "Abrir puerta"
        void Interact(GameObject who);      // quién interactúa
    }
}
```

> `ISaveable` lo creamos en el módulo de Guardado. No lo adelantes.

### 2.2 Datos: ScriptableObject

Un **ScriptableObject** (SO) es una clase que guarda datos como **asset** del proyecto (como un material), no como componente de un GameObject.

**`_Game/Health/HealthConfig.cs`** (o en la demo mientras practicas)

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "HealthConfig", menuName = "Framework/Health Config")]
public class HealthConfig : ScriptableObject
{
    public int maxHealth = 100;
}
```

- `: ScriptableObject`: se hereda de esto en vez de `MonoBehaviour`.
- `[CreateAssetMenu]`: añade la opción al menú de clic derecho (*Create → Framework → Health Config*).

**Regla que nunca debes romper:** un SO es **una sola copia compartida**. No lo modifiques en ejecución. Lo que cambia (vida actual, velocidad temporal de un power-up) vive en el componente.

### 2.3 Composición: el componente `Health`

**`_Game/Health/Health.cs`** (versión final, implementa también `IHealable`)

```csharp
using Framework.Core;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable, IHealable
{
    [SerializeField] HealthConfig config;
    int current;

    void Awake() => current = config.maxHealth;

    void Start() => Publish();

    public void TakeDamage(int amount)
    {
        current = Mathf.Max(current - amount, 0);
        Publish();
    }

    public void Heal(int amount)
    {
        current = Mathf.Min(current + amount, config.maxHealth);
        Publish();
    }

    void Publish() => EventBus.Publish(new HealthChanged(current, config.maxHealth));

    [ContextMenu("Test: recibir 10 de daño")]
    void TestDamage() => TakeDamage(10);

    [ContextMenu("Test: curar 10")]
    void TestHeal() => Heal(10);
}
```

| Función | Qué hace |
| --- | --- |
| `Awake()` | Unity la llama una vez al crearse el objeto. Para inicializar datos propios |
| `Start()` | Una vez, antes del primer frame. Para anunciar el estado inicial |
| `[SerializeField]` | Muestra una variable privada en el Inspector |
| `Mathf.Max(a, b)` / `Mathf.Min(a, b)` | Devuelve el mayor / menor. Sirven para no pasar de 0 ni del máximo |
| `[ContextMenu("...")]` | Añade una opción al menú del componente para probar sin escribir input |

### 2.4 Dónde va cada evento (regla definitiva)

| Situación | Dónde se define el evento |
| --- | --- |
| Lo escuchan módulos distintos que **no se ven entre sí** (`HealthChanged`, `GameStateChanged`, `ScoreChanged`) | `Core/Events/` |
| Es propio de un módulo (`InventoryChanged`, `DialogueEnded`) | En ese módulo. Quien lo escuche **referencia ese módulo** (hacia abajo) |

El EventBus vive en Core y es genérico: no necesita conocer los tipos de evento de los demás módulos.

### 2.5 Checkpoint de fundamentos

- [x] `Framework.Core` compila sin referencias.
- [x] La barra de vida baja con *Test: recibir 10 de daño* y sube con *Test: curar 10*.
- [x] Puedes explicar por qué `HealthBar` no referencia a `Health`.

---

## Módulo 1: Core + Input

**Objetivo:** completar Core con los eventos compartidos y construir un **wrapper de Input** que todos los módulos (2D, 3D, UI) usen, sin que ninguno conozca el Input System directamente.

### 1.1 Completar Core: eventos y tipos compartidos

Estos archivos los usarán módulos posteriores. Créalos ahora para no volver a Core después.

**`Core/Events/GameState.cs`**

```csharp
namespace Framework.Core
{
    public enum GameState
    {
        Menu,
        Playing,
        Paused,
        GameOver
    }

    public readonly struct GameStateChanged
    {
        public readonly GameState Previous;
        public readonly GameState Current;

        public GameStateChanged(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
```

> Un archivo con dos tipos rompe la regla "un archivo = un tipo", pero está bien cuando son tipos inseparables (enum + su evento). En archivos con `MonoBehaviour` nunca lo hagas.

**`Core/Events/GameplayInputChanged.cs`**

```csharp
namespace Framework.Core
{
    // Se publica cuando el input de gameplay se activa o desactiva
    public readonly struct GameplayInputChanged
    {
        public readonly bool Enabled;
        public GameplayInputChanged(bool enabled) => Enabled = enabled;
    }
}
```

**`Core/Events/ScoreChanged.cs`**

```csharp
namespace Framework.Core
{
    public readonly struct ScoreChanged
    {
        public readonly int Score;
        public ScoreChanged(int score) => Score = score;
    }
}
```

**`Core/Events/InteractPromptChanged.cs`**

```csharp
namespace Framework.Core
{
    // Prompt = null o vacío significa "no hay nada interactuable cerca"
    public readonly struct InteractPromptChanged
    {
        public readonly string Prompt;
        public InteractPromptChanged(string prompt) => Prompt = prompt;
    }
}
```

**`Core/Events/SaveEvents.cs`**

```csharp
namespace Framework.Core
{
    public readonly struct GameSaved
    {
        public readonly int Slot;
        public GameSaved(int slot) => Slot = slot;
    }

    public readonly struct GameLoaded
    {
        public readonly int Slot;
        public GameLoaded(int slot) => Slot = slot;
    }
}
```

**Nueva sintaxis:** `public GameLoaded(int slot) => Slot = slot;` es un constructor escrito en forma corta (expression-bodied). Hace lo mismo que las llaves `{ Slot = slot; }`.

### 1.2 Estructura del módulo Input

```
_Framework/Input/
  Framework.Input.asmdef     (refs: Framework.Core, Unity.InputSystem; Root Namespace: Framework.Inputs)
  GameInput.inputactions     (el asset de acciones)
  GameInput.cs               (lo genera Unity, no lo edites)
  InputReader.cs             (nuestro wrapper)
```

### 1.3 Instalar y configurar

Verifica que el **Input System** está instalado y que *Active Input Handling* está en **Input System Package (New)** (ver sección 1.2 de esta guía).

### 1.4 Crear el asset de acciones

1. En `_Framework/Input/`: clic derecho → *Create → Input Actions* → nómbralo `GameInput`.
2. Haz doble clic para abrir el editor.
3. En la columna **Action Maps** pulsa **+** y crea dos mapas: **Gameplay** y **Common**.
4. Selecciona **Gameplay** y en la columna **Actions** crea estas acciones con **+**:

| Acción | Action Type | Control Type | Bindings |
| --- | --- | --- | --- |
| `Move` | Value | Vector2 | *Add Up/Down/Left/Right Composite* con W, S, A, D (modo Digital Normalized). Además **Left Stick \[Gamepad\]** |
| `Look` | Value | Vector2 | **Delta \[Mouse\]**. Además **Right Stick \[Gamepad\]** |
| `Jump` | Button | — | **Space \[Keyboard\]**, **Button South \[Gamepad\]** |
| `Dash` | Button | — | **Left Shift \[Keyboard\]**, **Button East \[Gamepad\]** |
| `Interact` | Button | — | **E \[Keyboard\]**, **Button West \[Gamepad\]** |

5. Selecciona **Common** y crea la acción `Pause` (Button) con **Escape \[Keyboard\]** y **Start \[Gamepad\]**.
6. **Por qué `Pause` va en otro mapa:** cuando el juego está en pausa o en un diálogo vamos a **desactivar el mapa Gameplay**. `Pause` debe seguir funcionando para poder reanudar, así que vive en `Common`, que nunca se desactiva.

**Cómo añadir un binding:** pulsa **+** junto a la acción → *Add Binding*. Selecciona el binding, y en **Path** pulsa **Listen** y presiona la tecla (o elige la ruta a mano en el desplegable).

7. Guarda con **Save Asset** (o activa *Auto-Save*).

### 1.5 Generar la clase C#

1. Selecciona el archivo `GameInput.inputactions` en la ventana Project.
2. En el Inspector marca **Generate C# Class**.
3. **C# Class Name:** `GameInput`. **C# Class Namespace:** `Framework.Inputs`.
4. **Apply**.

Unity crea `GameInput.cs` junto al asset. Esa clase contiene:

- `GameInput.Gameplay` y `GameInput.Common`: los mapas.
- `GameInput.IGameplayActions` y `GameInput.ICommonActions`: interfaces con un método `OnXxx` por cada acción. Nuestro wrapper las implementa.

### 1.6 El wrapper: `InputReader`

**`Input/InputReader.cs`**

```csharp
using System;
using Framework.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Framework.Inputs
{
    [CreateAssetMenu(fileName = "InputReader", menuName = "Framework/Input Reader")]
    public class InputReader : ScriptableObject,
        GameInput.IGameplayActions, GameInput.ICommonActions
    {
        GameInput controls;

        // Valores que se pueden consultar en cualquier momento (polling)
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool LookFromGamepad { get; private set; }
        public bool JumpHeld { get; private set; }

        // Eventos de "acaba de pasar" (pulsar / soltar)
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action DashPressed;
        public event Action InteractPressed;
        public event Action PausePressed;

        public bool GameplayEnabled => controls != null && controls.Gameplay.enabled;

        void OnEnable()
        {
            if (controls == null)
            {
                controls = new GameInput();
                controls.Gameplay.SetCallbacks(this);
                controls.Common.SetCallbacks(this);
            }
            controls.Common.Enable();
            controls.Gameplay.Enable();
        }

        void OnDisable()
        {
            controls?.Gameplay.Disable();
            controls?.Common.Disable();
        }

        // ----- Control del modo de input -----
        public void EnableGameplay()
        {
            controls.Gameplay.Enable();
            EventBus.Publish(new GameplayInputChanged(true));
        }

        public void DisableGameplay()
        {
            controls.Gameplay.Disable();
            Move = Vector2.zero;
            Look = Vector2.zero;
            JumpHeld = false;
            EventBus.Publish(new GameplayInputChanged(false));
        }

        // ----- Callbacks de GameInput.IGameplayActions -----
        public void OnMove(InputAction.CallbackContext ctx)
            => Move = ctx.ReadValue<Vector2>();

        public void OnLook(InputAction.CallbackContext ctx)
        {
            Look = ctx.ReadValue<Vector2>();
            if (ctx.control != null)
                LookFromGamepad = ctx.control.device is Gamepad;
        }

        public void OnJump(InputAction.CallbackContext ctx)
        {
            if (ctx.started)
            {
                JumpHeld = true;
                JumpPressed?.Invoke();
            }
            else if (ctx.canceled)
            {
                JumpHeld = false;
                JumpReleased?.Invoke();
            }
        }

        public void OnDash(InputAction.CallbackContext ctx)
        {
            if (ctx.started) DashPressed?.Invoke();
        }

        public void OnInteract(InputAction.CallbackContext ctx)
        {
            if (ctx.started) InteractPressed?.Invoke();
        }

        // ----- Callback de GameInput.ICommonActions -----
        public void OnPause(InputAction.CallbackContext ctx)
        {
            if (ctx.started) PausePressed?.Invoke();
        }
    }
}
```

### 1.7 Funciones y conceptos nuevos

| Concepto | Explicación |
| --- | --- |
| `ScriptableObject` con `OnEnable` | Unity llama `OnEnable` cuando el asset se carga. Aquí creamos y activamos los controles |
| `GameInput.IGameplayActions` | Interfaz generada. Obliga a implementar `OnMove`, `OnLook`, `OnJump`, `OnDash`, `OnInteract`. Si falta uno, no compila |
| `SetCallbacks(this)` | Le dice al mapa "cuando pase algo, llama a los métodos de esta clase" |
| `InputAction.CallbackContext` (`ctx`) | Paquete con la información del evento de input |
| `ctx.ReadValue<Vector2>()` | Lee el valor actual de la acción como `Vector2` (para `Move` y `Look`) |
| `ctx.started / performed / canceled` | Las fases de una acción. En un botón: `started` al pulsar, `canceled` al soltar. Usamos `started` para "acaba de pulsar" |
| `ctx.control.device is Gamepad` | Comprueba si el último control fue un mando. Importa porque el ratón da un *delta por frame* y el stick da un *valor continuo* |
| `public event Action X;` | Un evento de C#. Desde fuera solo se puede `+=` y `-=`, nunca invocar. Más seguro que un `Action` público |
| `Move { get; private set; }` | Propiedad que se lee desde fuera pero solo se escribe desde dentro |
| `controls?.Gameplay.Disable()` | El `?.` evita error si `controls` aún es `null` |

**Cómo llega el `InputReader` a cada componente:** creas **un solo asset** (*Create → Framework → Input Reader*, llámalo `InputReader`) y lo arrastras a un campo `[SerializeField] InputReader input;` de cada componente que lo necesite. Todos comparten la misma instancia.

**Por qué esto da modularidad:** ningún módulo importa `UnityEngine.InputSystem`. Si mañana cambias el teclado por otro esquema, tocas solo `Input/`.

### 1.8 Prueba: `Input_Demo`

1. `_Samples/Input_Demo/`: crea `Samples.InputDemo.asmdef` con referencias a `Framework.Core` y `Framework.Input`.
2. Crea el asset `InputReader` (clic derecho → *Create → Framework → Input Reader*).
3. Script **`InputDebug.cs`**:

```csharp
using Framework.Input;
using UnityEngine;

public class InputDebug : MonoBehaviour
{
    [SerializeField] InputReader input;

    void OnEnable()
    {
        input.JumpPressed += OnJump;
        input.InteractPressed += OnInteract;
        input.PausePressed += OnPause;
    }

    void OnDisable()
    {
        input.JumpPressed -= OnJump;
        input.InteractPressed -= OnInteract;
        input.PausePressed -= OnPause;
    }

    void OnJump()     => Debug.Log("Salto");
    void OnInteract() => Debug.Log("Interactuar");
    void OnPause()    => Debug.Log("Pausa");

    void Update()
    {
        if (input.Move != Vector2.zero)
            Debug.Log($"Move: {input.Move}");
    }
}
```

4. Escena nueva con un objeto vacío y `InputDebug`. Arrastra el asset `InputReader` al campo.
5. Play: pulsa **WASD**, **Espacio**, **E**, **Escape** y mueve el stick de un mando si tienes. Deben salir los logs.

### 1.9 Errores comunes

| Síntoma | Causa probable |
| --- | --- |
| `GameInput` no existe | No marcaste **Generate C# Class** o no pulsaste **Apply**. O el namespace no coincide con `Framework.Inputs` |
| `InputSystem` / `Gamepad` no se encuentra | Falta `Unity.InputSystem` en las referencias de `Framework.Input` |
| Error de "does not implement interface member `OnXxx`" | Tienes una acción en el asset sin su método en `InputReader` |
| Nada responde | *Active Input Handling* en "Input Manager (Old)" o falta arrastrar el `InputReader` al campo |
| Warning del EventSystem sobre input | Selecciona el EventSystem y pulsa **Replace with InputSystemUIInputModule** |

### 1.10 Checkpoint

- [x] Los logs aparecen con teclado y (si tienes) mando.
- [x] Ningún script fuera de `Input/` usa `using UnityEngine.InputSystem;`.
- [x] Sabes explicar por qué `Pause` está en el mapa `Common`.

---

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
using Framework.Core;
using Framework.Inputs;
using Framework.States;
using UnityEngine;

public class GameFlow : MonoBehaviour
{
    [SerializeField] InputReader input;

    readonly StateMachine fsm = new();
    IState menuState;
    GameState current = GameState.Menu;

    bool startRequested, pauseRequested, gameOverRequested, menuRequested;

    // Métodos públicos: los botones de la UI los llaman
    public void RequestStart()       => startRequested = true;
    public void RequestPauseToggle() => pauseRequested = true;
    public void RequestGameOver()    => gameOverRequested = true;
    public void RequestMenu()        => menuRequested = true;

    void Awake()
    {
        menuState    = new DelegateState(enter: () => Enter(GameState.Menu,     1f, false));
        var playing  = new DelegateState(enter: () => Enter(GameState.Playing,  1f, true));
        var paused   = new DelegateState(enter: () => Enter(GameState.Paused,   0f, false));
        var gameOver = new DelegateState(enter: () => Enter(GameState.GameOver, 0f, false));

        fsm.AddTransition(menuState, playing,  () => startRequested);
        fsm.AddTransition(playing,   paused,   () => pauseRequested);
        fsm.AddTransition(paused,    playing,  () => pauseRequested);
        fsm.AddTransition(playing,   gameOver, () => gameOverRequested);
        fsm.AddTransition(paused,    menuState,() => menuRequested);
        fsm.AddTransition(gameOver,  menuState,() => menuRequested);
        fsm.AddTransition(gameOver,  playing,  () => startRequested);
    }

    // Start (y no Awake) para que la UI ya esté suscrita cuando publiquemos
    void Start() => fsm.SetState(menuState);

    void OnEnable()  => input.PausePressed += OnPausePressed;
    void OnDisable() => input.PausePressed -= OnPausePressed;
    void OnDestroy() => Time.timeScale = 1f;

    void OnPausePressed()
    {
        if (current == GameState.Playing || current == GameState.Paused)
            pauseRequested = true;
    }

    // unscaledDeltaTime: sigue contando aunque el juego esté en pausa
    void Update() => fsm.Tick(Time.unscaledDeltaTime);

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

    [ContextMenu("Test: Start")]     void TestStart()    => RequestStart();
    [ContextMenu("Test: Game Over")] void TestGameOver() => RequestGameOver();
    [ContextMenu("Test: Menu")]      void TestMenu()     => RequestMenu();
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

## Módulo 3: Movimiento 3D + Cámaras (1ª y 3ª persona)

**Objetivo:** un personaje 3D construido con **componentes pequeños** (suelo, movimiento, salto, dash), configurable desde un ScriptableObject, más tres rigs de cámara con Cinemachine.

**Filosofía:** nada de un `PlayerController` gigante. Cada componente hace una sola cosa y todos comparten un "motor" que aplica el movimiento una sola vez por frame.

```
Input ──► Mover3D ──┐ (velocidad horizontal)
Input ──► Jumper ───┼──► Motor3D ──► CharacterController.Move()
Input ──► Dasher ───┘ (velocidad vertical / bloqueo)
          GroundCheck ◄── Motor3D (consulta el suelo cada frame)
```

### 3.1 Estructura

```
_Framework/Movement/
  Framework.Movement.asmdef     (refs: Framework.Core, Framework.Input; namespace: Framework.Movement)
  Common/
    MovementConfig.cs
  3D/
    GroundCheck.cs
    Motor3D.cs
    Mover3D.cs
    Jumper.cs
    Dasher.cs
    RigidbodyMover3D.cs         (versión alternativa con Rigidbody)
  2D/                           (módulo 4)

_Framework/CameraRig/
  Framework.CameraRig.asmdef    (refs: Core, Input, Unity.Cinemachine; namespace: Framework.CameraRig)
  LookRotator.cs
  CameraRigSwitcher.cs
  CursorStateSwitcher.cs
```

> Referencia: `Framework.Movement` solo usa `InputReader` (clase propia), así que **no** necesita `Unity.InputSystem`.
> **Error común:** `Vector3.sqrtMagnitude` no existe. Usa `Vector3.sqrMagnitude` (longitud al cuadrado). El método `sqrt()` es de `Mathf` si necesitas la raíz.

### 3.2 El ScriptableObject de configuración

**`Movement/Common/MovementConfig.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "Framework/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        [Header("Desplazamiento")]
        public float moveSpeed = 6f;
        public float acceleration = 40f;     // unidades/s² al acelerar
        public float deceleration = 50f;      // unidades/s² al frenar
        public float rotationSpeed = 720f;    // grados/s (para girar el modelo)

        [Header("Salto")]
        public float jumpHeight = 1.5f;
        public float gravity = -25f;          // negativa
        public float coyoteTime = 0.12f;      // margen para saltar tras dejar el borde
        public float jumpBufferTime = 0.12f;  // margen si pulsas salto un poco antes de tocar suelo
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f; // salto variable al soltar

        [Header("Dash")]
        public float dashSpeed = 18f;
        public float dashDuration = 0.18f;
        public float dashCooldown = 0.8f;

        [Header("Suelo y pendientes")]
        public LayerMask groundMask = ~0;
        public float groundCheckRadius = 0.3f;
        public float groundCheckOffset = 0.1f; // cuánto por debajo de los pies se busca suelo
        public float maxSlopeAngle = 45f;
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[Header("...")]` | Pone un título en el Inspector para agrupar variables |
| `[Range(a, b)]` | Muestra un slider con límites en el Inspector |
| `LayerMask` | Selector de capas en el Inspector. `~0` significa "todas" |
| **Coyote time** | Perdonas al jugador: puede saltar unos milisegundos después de salir de un borde |
| **Jump buffer** | Si pulsa salto justo antes de aterrizar, el salto se ejecuta al tocar suelo |
| **Salto variable** | Si suelta el botón mientras sube, el salto se corta: más control de altura |

Crea el asset: *Create → Framework → Movement Config*, nómbralo `PlayerMovement`.

### 3.3 `GroundCheck`

**`Movement/3D/GroundCheck.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class GroundCheck : MonoBehaviour
    {
        [SerializeField] MovementConfig config;

        public bool IsGrounded { get; private set; }
        public Vector3 Normal { get; private set; } = Vector3.up;
        public float SlopeAngle { get; private set; }

        // Lo llama el Motor una vez por frame (orden determinista)
        public void Refresh()
        {
            float r = config.groundCheckRadius;
            Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
            float distance = 0.05f + config.groundCheckOffset;

            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit,
                    distance, config.groundMask, QueryTriggerInteraction.Ignore))
            {
                Normal = hit.normal;
                SlopeAngle = Vector3.Angle(Normal, Vector3.up);
                IsGrounded = SlopeAngle <= config.maxSlopeAngle;
            }
            else
            {
                Normal = Vector3.up;
                SlopeAngle = 0f;
                IsGrounded = false;
            }
        }
    }
}
```

| Función | Qué hace |
| --- | --- |
| `Physics.SphereCast(origen, radio, dirección, out hit, distancia, máscara, trigger)` | Lanza una esfera como si fuera un rayo grueso. Más fiable que un rayo fino en bordes |
| `RaycastHit hit` | Datos del golpe: `hit.normal` (hacia dónde "mira" la superficie), `hit.point`, `hit.collider` |
| `Vector3.Angle(a, b)` | Ángulo en grados entre dos direcciones. Entre la normal y "arriba" da la inclinación de la pendiente |
| `QueryTriggerInteraction.Ignore` | Ignora colliders marcados como *Is Trigger* |

> **Importante:** el origen del Player (`transform.position`) debe estar **en los pies**. Y el Player debe estar en una capa propia (`Player`) que **excluyas** de `groundMask`, o la esfera podría detectar al propio personaje.

### 3.4 `Motor3D`: el que aplica el movimiento

**`Movement/3D/Motor3D.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(CharacterController))]
    public class Motor3D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] GroundCheck ground;

        CharacterController controller;

        // Los demás componentes escriben aquí
        public Vector3 PlanarVelocity { get; set; }   // horizontal (X, Z)
        public float VerticalVelocity { get; set; }   // vertical (Y)
        public bool PlanarLocked { get; set; }        // true mientras hay dash

        public bool IsGrounded => ground.IsGrounded;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.slopeLimit = config.maxSlopeAngle;
        }

        void Update()
        {
            ground.Refresh();

            if (ground.IsGrounded && VerticalVelocity < 0f)
                VerticalVelocity = -2f;                      // pegado al suelo
            else
                VerticalVelocity += config.gravity * Time.deltaTime;

            Vector3 planar = PlanarVelocity;
            if (ground.IsGrounded)
                planar = Vector3.ProjectOnPlane(planar, ground.Normal); // sigue la pendiente

            Vector3 motion = planar + Vector3.up * VerticalVelocity;
            controller.Move(motion * Time.deltaTime);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[RequireComponent(typeof(X))]` | Unity añade `X` automáticamente y no deja quitarlo |
| `CharacterController` | Componente de Unity para mover personajes con colisiones sin usar física. Se mueve con `Move(desplazamiento)` |
| `controller.Move(v)` | Mueve el personaje esa distancia (por eso multiplicamos por `Time.deltaTime`: velocidad × tiempo = distancia) |
| `Vector3.ProjectOnPlane(v, normal)` | Aplana un vector sobre un plano. Si el plano es la pendiente, el movimiento sigue la pendiente y evita el efecto de "rebotar" al bajar |
| `-2f` en el suelo | Una pequeña velocidad hacia abajo mantiene el contacto con el suelo |

**Por qué un solo `Move()`:** si cada componente llamara a `controller.Move()`, harías varios movimientos por frame y los resultados chocarían.

### 3.5 `Mover3D`

**`Movement/3D/Mover3D.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Mover3D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Motor3D motor;
        [SerializeField] Transform cameraTransform;  // opcional; si es null usa Camera.main
        [SerializeField] Transform rotateTarget;     // modelo que gira al caminar (null = no gira)

        void Update()
        {
            if (motor.PlanarLocked) return;

            Vector3 dir = WorldDirection(input.Move);
            Vector3 target = dir * config.moveSpeed;
            float rate = dir.sqrMagnitude > 0.01f ? config.acceleration : config.deceleration;

            motor.PlanarVelocity = Vector3.MoveTowards(
                motor.PlanarVelocity, target, rate * Time.deltaTime);

            if (rotateTarget != null && dir.sqrMagnitude > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(dir);
                rotateTarget.rotation = Quaternion.RotateTowards(
                    rotateTarget.rotation, look, config.rotationSpeed * Time.deltaTime);
            }
        }

        // Convierte el input (adelante/atrás/lados) en una dirección del mundo
        // relativa a hacia dónde mira la cámara
        Vector3 WorldDirection(Vector2 move)
        {
            Transform cam = cameraTransform != null ? cameraTransform : Camera.main.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            return Vector3.ClampMagnitude(forward * move.y + right * move.x, 1f);
        }
    }
}
```

| Función | Qué hace |
| --- | --- |
| `Vector3.MoveTowards(a, b, paso)` | Acerca `a` a `b` como mucho `paso`. Con `paso = aceleración × dt` da aceleración y frenado suaves |
| `Quaternion.RotateTowards(a, b, gradosMax)` | Gira de `a` hacia `b` con un máximo de grados por llamada |
| `Vector3.ClampMagnitude(v, max)` | Limita la longitud del vector. Evita ir más rápido en diagonal |
| `cam.forward / cam.right` | Hacia dónde apunta la cámara (adelante y derecha) |
| `Camera.main` | Busca la cámara con tag `MainCamera`. Puede ser `null`; para una integración robusta, asigna `Camera Transform` o comprueba que la cámara tenga ese tag |

### 3.6 `Jumper` (coyote time + jump buffer + salto variable)

**`Movement/3D/Jumper.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Jumper : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Motor3D motor;

        float coyoteTimer;
        float bufferTimer;

        void OnEnable()
        {
            input.JumpPressed += OnJumpPressed;
            input.JumpReleased += OnJumpReleased;
        }

        void OnDisable()
        {
            input.JumpPressed -= OnJumpPressed;
            input.JumpReleased -= OnJumpReleased;
        }

        void OnJumpPressed() => bufferTimer = config.jumpBufferTime;

        void OnJumpReleased()
        {
            // Si suelta mientras sube, recortamos el salto
            if (motor.VerticalVelocity > 0f)
                motor.VerticalVelocity *= config.jumpCutMultiplier;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Solo recargamos coyote si está en suelo Y no está subiendo
            if (motor.IsGrounded && motor.VerticalVelocity <= 0.01f)
                coyoteTimer = config.coyoteTime;
            else
                coyoteTimer -= dt;

            bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f)
                Jump();
        }

        void Jump()
        {
            // v = raíz(2 · altura · gravedad)
            motor.VerticalVelocity = Mathf.Sqrt(2f * config.jumpHeight * -config.gravity);
            bufferTimer = 0f;
            coyoteTimer = 0f;
        }
    }
}
```

**La fórmula del salto:** para llegar a una altura `h` con gravedad `g`, la velocidad inicial es `v = √(2·h·|g|)`. Así defines el salto en **metros** (jumpHeight) y no en valores mágicos.

**Cómo funcionan los dos timers:** ambos son contadores que bajan con el tiempo. Se salta cuando **los dos** son positivos: "se pulsó salto hace poco" **y** "estuvo en suelo hace poco".

| Función | Qué hace |
| --- | --- |
| `Mathf.Sqrt(x)` | Raíz cuadrada |
| `-config.gravity` | La gravedad es negativa; el signo menos la vuelve positiva para la raíz |

### 3.7 `Dasher`

**`Movement/3D/Dasher.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Dasher : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Motor3D motor;

        float dashTimer;
        float cooldownTimer;

        Vector3 dashDirection;

        public bool IsDashing => dashTimer > 0f;

        void OnEnable()  => input.DashPressed += TryDash;
        void OnDisable() => input.DashPressed -= TryDash;

        void TryDash()
        {
            if (IsDashing || cooldownTimer > 0f) return;

            dashDirection = motor.PlanarVelocity.sqrMagnitude > 0.01f
                ? motor.PlanarVelocity.normalized
                : transform.forward;

            dashTimer = config.dashDuration;
            cooldownTimer = config.dashCooldown;
            motor.PlanarLocked = true;
        }

        void Update()
        {
            cooldownTimer -= Time.deltaTime;
            if (!IsDashing) return;

            dashTimer -= Time.deltaTime;
            motor.PlanarVelocity = dashDirection * config.dashSpeed;

            if (dashTimer <= 0f)
            {
                motor.PlanarLocked = false;
                motor.PlanarVelocity = dashDirection * config.moveSpeed;
            }
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `cond ? a : b` | Operador ternario: si `cond` es verdadera da `a`, si no `b` |
| `normalized` | El mismo vector con longitud 1: solo la dirección |
| `PlanarLocked` | Mientras es `true`, `Mover3D` deja de escribir velocidad y el dash manda |

### 3.8 Armar el Player (3D)

**Jerarquía:**

```
Player                    ← capa "Player", Tag "Player"
│                           CharacterController, GroundCheck, Motor3D,
│                           Mover3D, Jumper, Dasher, (Health)
├─ Visual                 ← Capsule SIN collider (lo que gira en 3ª persona)
├─ CameraTarget           ← vacío en (0, 1.6, 0). Para 3ª persona
└─ CameraPivot            ← vacío en (0, 1.6, 0). Para 1ª persona
```

**Pasos:**

1. *Edit → Project Settings → Tags and Layers*: crea la capa `Player` y asígnala al GameObject Player.
2. Player en posición Y = 0 con los pies en el suelo. Añade `CharacterController` con **Height 1.8**, **Radius 0.4**, **Center (0, 0.9, 0)**, **Step Offset 0.3**.
3. Añade `GroundCheck`, `Motor3D`, `Mover3D`, `Jumper`, `Dasher`.
4. En `PlayerMovement` (el asset `MovementConfig`): **Ground Mask** = todas las capas **menos** `Player`.
5. Crea un asset `InputReader` desde *Create → Framework → Input Reader*. Arrastra **el mismo asset** a los campos `Input` de `Mover3D`, `Jumper` y `Dasher`.
6. Arrastra `PlayerMovement` al campo `Config` de `GroundCheck`, `Motor3D`, `Mover3D`, `Jumper` y `Dasher`.
7. En `Motor3D`, asigna el `GroundCheck` del mismo `Player`. En `Mover3D`, `Jumper` y `Dasher`, asigna el `Motor3D` del mismo `Player`.
8. En `Mover3D`: **Rotate Target** = `Visual` (solo útil en 3ª persona). Asigna **Camera Transform** a una cámara válida o etiqueta la cámara como `MainCamera`; dejarlo vacío sin una `MainCamera` provoca una excepción al intentar moverse.
9. Elimina el `CapsuleCollider` del hijo `Visual`. Si dejas un collider adicional en el `Player`, puede interferir con el `CharacterController`.

**Comprobación mínima antes de pulsar Play:**

1. La consola no debe tener errores de compilación. Si hay uno, `Mover3D.Update()` y `Jumper.OnEnable()` no funcionarán.
2. El `Player` debe estar activo y todos los componentes deben estar habilitados.
3. El `Player` debe tener `CharacterController`, `GroundCheck`, `Motor3D`, `Mover3D` y `Jumper`.
4. El suelo debe tener un collider y su capa debe estar incluida en `PlayerMovement → Ground Mask`.
5. La capa `Player` debe estar excluida de `Ground Mask`, y el origen del `Player` debe estar en los pies.
6. El asset `InputReader` debe estar asignado. Su `OnEnable()` crea `GameInput`, registra los callbacks y activa el mapa `Gameplay`; por eso `Space` puede disparar `JumpPressed` sin que `Jumper` lea directamente el teclado.

**Prueba de diagnóstico en este orden:**

1. Con el juego detenido, selecciona `Player` y verifica que los campos `Input`, `Config`, `Motor` y `Ground` no estén vacíos.
2. En Play, observa `GroundCheck.IsGrounded`: debe ser `true` mientras el jugador está sobre el suelo.
3. Si no se mueve con WASD, asigna `Camera Transform` explícitamente. `Mover3D` usa `Camera.main` como alternativa, pero `Camera.main` es `null` si la cámara no tiene el tag `MainCamera`.
4. Si se mueve pero `Space` no salta, revisa primero `Ground Mask`, el collider del suelo y la consola. `Jumper` solo ejecuta el salto cuando `motor.IsGrounded` o el coyote timer es positivo.
5. Si el input no llega, abre `GameInput.inputactions` y confirma que **Generate C# Class** está activo, que la clase es `GameInput`, que el namespace es `Framework.Input` y que existe el binding `<Keyboard>/space` para `Gameplay/Jump`.

### 3.9 Versión alternativa con Rigidbody

Para cuando necesitas **física real** (empujar cajas, ser empujado). Es **una alternativa**: no uses `Motor3D` + `CharacterController` a la vez.

**`Movement/3D/RigidbodyMover3D.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody))]
    public class RigidbodyMover3D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] GroundCheck ground;
        [SerializeField] Transform cameraTransform;
        [SerializeField] Transform rotateTarget;

        Rigidbody rb;
        float coyoteTimer, bufferTimer;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.freezeRotation = true;
            rb.useGravity = false;   // usamos nuestra propia gravedad
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        void OnEnable()
        {
            input.JumpPressed += OnJumpPressed;
            input.JumpReleased += OnJumpReleased;
        }

        void OnDisable()
        {
            input.JumpPressed -= OnJumpPressed;
            input.JumpReleased -= OnJumpReleased;
        }

        void OnJumpPressed() => bufferTimer = config.jumpBufferTime;

        void OnJumpReleased()
        {
            Vector3 v = rb.linearVelocity;
            if (v.y > 0f)
                rb.linearVelocity = new Vector3(v.x, v.y * config.jumpCutMultiplier, v.z);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            ground.Refresh();

            Vector3 v = rb.linearVelocity;
            Vector3 planar = new Vector3(v.x, 0f, v.z);
            float y = v.y;

            // Horizontal
            Vector3 dir = WorldDirection(input.Move);
            float rate = dir.sqrMagnitude > 0.01f ? config.acceleration : config.deceleration;
            planar = Vector3.MoveTowards(planar, dir * config.moveSpeed, rate * dt);

            // Vertical
            if (ground.IsGrounded && y <= 0.01f) y = -2f;
            else y += config.gravity * dt;

            // Coyote + buffer
            if (ground.IsGrounded && y <= 0.01f) coyoteTimer = config.coyoteTime;
            else coyoteTimer -= dt;
            bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f)
            {
                y = Mathf.Sqrt(2f * config.jumpHeight * -config.gravity);
                bufferTimer = coyoteTimer = 0f;
            }

            if (ground.IsGrounded)
                planar = Vector3.ProjectOnPlane(planar, ground.Normal);

            rb.linearVelocity = planar + Vector3.up * y;

            if (rotateTarget != null && dir.sqrMagnitude > 0.01f)
                rotateTarget.rotation = Quaternion.RotateTowards(
                    rotateTarget.rotation, Quaternion.LookRotation(dir),
                    config.rotationSpeed * dt);
        }

        Vector3 WorldDirection(Vector2 move)
        {
            Transform cam = cameraTransform != null ? cameraTransform : Camera.main.transform;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 r = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            return Vector3.ClampMagnitude(f * move.y + r * move.x, 1f);
        }
    }
}
```

> **Fíjate en el nombre:** en Unity 6 `rb.velocity` se renombró a **`rb.linearVelocity`** (y `drag` a `linearDamping`). Si encuentras tutoriales viejos con `velocity`, tradúcelo.

**Configuración del Rigidbody:** *Freeze Rotation* X/Y/Z (lo hace el script), **Interpolate** activado, **Collision Detection: Continuous**. Dale al collider un **Physic Material** con fricción 0 para que no se pegue a las paredes.

**Cuándo usar cuál:**

|  | CharacterController | Rigidbody |
| --- | --- | --- |
| Control del personaje | Muy preciso | Más "físico" |
| Empujar objetos / ser empujado | No (a mano) | Sí |
| Pendientes y escaleras | Muy buenas por defecto | Requiere más ajuste |
| Dónde se mueve | `Update` | `FixedUpdate` |
| Para jam | **Recomendado por defecto** | Si el diseño pide física |

### 3.9 Solución de problemas de movimiento

**Personaje no se mueve con input (WASD / stick):**

| Síntoma | Causa | Solución |
| --- | --- | --- |
| Nada sucede al pulsar teclas | `InputReader` no asignado en Inspector | Arrastra el asset `InputReader` al campo `Input Reader` de `Mover3D`, `Jumper` y `Dasher` |
| Se mueve pero no salta | `GroundCheck` no detecta suelo | Añade capa `Player` y exclúyela de `groundMask` en `MovementConfig`. Asegúrate que el Y del jugador esté en los pies |
| Se mueve pero cae inmediatamente | `CharacterController` removido manualmente | Verifica que el componente existe (`[RequireComponent]` debería haberlo añadido) |
| Movimiento es errático / choco | `CapsuleCollider` hijo aún activo | Elimina el `CapsuleCollider` del objeto `Visual`, usa solo `CharacterController` |
| `Move` se queda en `Vector2.zero` | Input System no activo o bindings faltantes | Verifica *Active Input Handling* = "Input System Package (New)" y bindings en `GameInput.inputactions` |

**Dash no funciona:**

| Síntoma | Causa | Solución |
| --- | --- | --- |
| Dash no se activa | `IsDashing` queda `true` | Verifica que `motor.PlanarLocked` se ponga `false` al terminar el dash |
| El personaje se congela | `PlanarLocked` nunca se libera | Añade `motor.PlanarLocked = false` al terminar el temporizador en `Dasher.Update()` |

### 3.10 Cámaras con Cinemachine

**Cómo funciona Cinemachine:** en la cámara real (`Main Camera`) pones un componente **CinemachineBrain**. Después creas varias **CinemachineCamera** (cámaras virtuales, no renderizan nada). El Brain mueve la cámara real a la virtual con **mayor prioridad**, con una transición suave entre ellas.

**Paso previo:** en `Main Camera` → *Add Component → CinemachineBrain*.

#### Los componentes propios del módulo

**`CameraRig/LookRotator.cs`**: lee el `Look` del `InputReader` y gira objetos (yaw = horizontal, pitch = vertical). La cámara virtual simplemente **sigue** a esos objetos.

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.CameraRig
{
    public class LookRotator : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] Transform yawTarget;     // gira en horizontal
        [SerializeField] Transform pitchTarget;   // gira en vertical
        [SerializeField] float mouseSensitivity = 0.12f;  // grados por unidad de delta
        [SerializeField] float stickSensitivity = 150f;   // grados por segundo
        [SerializeField] float minPitch = -80f;
        [SerializeField] float maxPitch = 80f;

        float yaw;
        float pitch;

        void Start()
        {
            yaw = yawTarget.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, pitchTarget.eulerAngles.x);
        }

        void LateUpdate()
        {
            Vector2 look = input.Look;
            float scale = input.LookFromGamepad
                ? stickSensitivity * Time.deltaTime
                : mouseSensitivity;

            yaw += look.x * scale;
            pitch = Mathf.Clamp(pitch - look.y * scale, minPitch, maxPitch);

            if (yawTarget == pitchTarget)
            {
                // 3ª persona: un solo objeto orbita en los dos ejes
                yawTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            else
            {
                // 1ª persona: el cuerpo gira en horizontal, la cabeza en vertical
                yawTarget.rotation = Quaternion.Euler(0f, yaw, 0f);
                pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }
    }
}
```

| Función | Qué hace |
| --- | --- |
| `Quaternion.Euler(x, y, z)` | Crea una rotación a partir de ángulos en grados |
| `Mathf.Clamp(v, min, max)` | Limita un valor a un rango. Evita dar la vuelta de campana con la cámara |
| `Mathf.DeltaAngle(a, b)` | Diferencia entre dos ángulos en el rango -180..180. Convierte 350° en -10° |
| `eulerAngles` / `localRotation` | Rotación del objeto en grados / relativa a su padre |
| `LateUpdate` | Corre después de todos los `Update`. Ideal para cámaras, para mover después del personaje |

**`CameraRig/CursorStateSwitcher.cs`**: bloquea el cursor durante el juego y lo libera en menús, pausa y diálogos.

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.CameraRig
{
    public class CursorStateSwitcher : MonoBehaviour
    {
        void OnEnable()  => EventBus.Subscribe<GameplayInputChanged>(OnChanged);
        void OnDisable() => EventBus.Unsubscribe<GameplayInputChanged>(OnChanged);

        void OnChanged(GameplayInputChanged e)
        {
            Cursor.lockState = e.Enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !e.Enabled;
        }
    }
}
```

Observa la ventaja del evento `GameplayInputChanged`: el cursor se libera **automáticamente** cuando el `GameFlow` pausa, o cuando el diálogo desactiva el gameplay, sin que este script conozca ni a uno ni a otro.

**`CameraRig/CameraRigSwitcher.cs`**

```csharp
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    public enum CameraMode
    {
        FirstPerson,
        ThirdPerson,
        Follow2D
    }

    public class CameraRigSwitcher : MonoBehaviour
    {
        [Header("Cámaras virtuales")]
        [SerializeField] CinemachineCamera firstPerson;
        [SerializeField] CinemachineCamera thirdPerson;
        [SerializeField] CinemachineCamera follow2D;

        [Header("Opcional")]
        [SerializeField] LookRotator firstPersonLook;
        [SerializeField] LookRotator thirdPersonLook;
        [SerializeField] GameObject playerVisual;   // se oculta en 1ª persona

        [SerializeField] CameraMode startMode = CameraMode.ThirdPerson;

        const int ActivePriority = 20;
        const int InactivePriority = 0;

        public CameraMode Current { get; private set; }

        void Start() => Switch(startMode);

        public void Switch(CameraMode mode)
        {
            SetPriority(firstPerson, mode == CameraMode.FirstPerson);
            SetPriority(thirdPerson, mode == CameraMode.ThirdPerson);
            SetPriority(follow2D,    mode == CameraMode.Follow2D);

            if (firstPersonLook != null) firstPersonLook.enabled = mode == CameraMode.FirstPerson;
            if (thirdPersonLook != null) thirdPersonLook.enabled = mode == CameraMode.ThirdPerson;
            if (playerVisual != null)    playerVisual.SetActive(mode != CameraMode.FirstPerson);

            Current = mode;
        }

        static void SetPriority(CinemachineCamera cam, bool active)
        {
            if (cam == null) return;
            cam.Priority = new PrioritySettings
            {
                Enabled = true,
                Value = active ? ActivePriority : InactivePriority
            };
        }

        [ContextMenu("Test: 1ª persona")] void TestFirst() => Switch(CameraMode.FirstPerson);
        [ContextMenu("Test: 3ª persona")] void TestThird() => Switch(CameraMode.ThirdPerson);
        [ContextMenu("Test: 2D")]         void TestTwoD()  => Switch(CameraMode.Follow2D);
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `using Unity.Cinemachine;` | Namespace de Cinemachine 3 (en la versión 2 era `Cinemachine`) |
| `CinemachineCamera` | La cámara virtual (en Cinemachine 2 se llamaba `CinemachineVirtualCamera`) |
| `Priority` | El Brain activa la cámara virtual con mayor prioridad |
| `PrioritySettings` | Struct con `Enabled` (usar o no la prioridad) y `Value` (el número) |
| `const` | Constante: un valor fijo con nombre |
| `static void` | Método que no usa datos de la instancia |
| `enum` | Lista de opciones con nombre. Se ve como un desplegable en el Inspector |

#### Rig 1: Primera persona

1. Crea una CinemachineCamera (*GameObject → Cinemachine → Cinemachine Camera*, o un objeto vacío + *Add Component → CinemachineCamera*). Llámala `CM_FirstPerson`.
2. **Tracking Target:** `CameraPivot` (el hijo del Player a la altura de la cabeza).
3. **Position Control:** `Hard Lock To Target`. **Rotation Control:** `Rotate With Follow Target`.
4. Lens: Field of View 70 a 80.
5. En el Player añade `LookRotator`: **Input**: el `InputReader`. **Yaw Target**: el **Player**. **Pitch Target**: `CameraPivot`.
6. En `Mover3D` deja **Rotate Target** vacío o apuntando al `Visual` (que estará oculto).

#### Rig 2: Tercera persona con colisión

1. Otra CinemachineCamera: `CM_ThirdPerson`.
2. **Tracking Target:** `CameraTarget`.
3. **Position Control:** `Third Person Follow`. Ajusta **Camera Distance** (\~4), **Shoulder Offset** (\~0.5, -0.4, 0).
4. **Colisión:** en el mismo componente, **Camera Collision Filter** = todas las capas menos `Player`, **Camera Radius** ≈ 0.2. La cámara se acerca sola si hay una pared detrás.
5. **Rotation Control:** `Rotate With Follow Target`.
6. Añade otro `LookRotator` (puede ser en el mismo Player): **Yaw Target** = `CameraTarget` y **Pitch Target** = `CameraTarget` (**el mismo objeto**).
7. En `Mover3D`: **Rotate Target** = `Visual`.

#### Rig 3: 2D con look-ahead (se usa en el módulo 4)

1. `CM_Follow2D`, **Tracking Target:** el Player 2D.
2. **Position Control:** `Position Composer`. Activa **Lookahead** (Time \~0.3, Smoothing \~10) y sube un poco el **Damping**.
3. **Rotation Control:** `None`.
4. En la `Main Camera` pon **Projection: Orthographic**.
5. Para limitar el mapa: añade la extensión **Cinemachine Confiner 2D** y arrastra un `PolygonCollider2D` (con *Is Trigger*) como **Bounding Shape 2D**.

> Los nombres exactos del Inspector pueden variar levemente entre versiones 3.x de Cinemachine. Si no encuentras una opción, busca el componente por su nombre en el menú **Add Component** (`CinemachineThirdPersonFollow`, `CinemachinePositionComposer`).

#### Conectar todo

1. Crea un objeto `CameraRig` con `CameraRigSwitcher` y `CursorStateSwitcher`.
2. Arrastra las tres cámaras virtuales, los dos `LookRotator`, y el `Visual` del jugador.
3. **Start Mode:** `ThirdPerson`.

### 3.11 Prueba: `Movement3D_Demo`

Construye una escena con: un suelo (Plane), una **rampa** (cubo rotado 30°), unos **escalones** (cubos pequeños), una **pared** y un **hueco** entre dos plataformas.

| Prueba | Resultado esperado |
| --- | --- |
| WASD | Se mueve relativo a la cámara, con aceleración suave |
| Espacio | Salta \~1.5 m. Soltar pronto da un salto más corto |
| Pulsar salto justo antes de aterrizar | Salta al tocar suelo (buffer) |
| Caminar fuera de un borde y saltar tarde | Aún salta (coyote) |
| Shift | Dash corto en la dirección de movimiento |
| Subir/bajar la rampa | Sin rebotes al bajar. En una pendiente mayor a 45° no sube |
| Cámara 3ª persona junto a una pared | Se acerca para no atravesarla |
| Menú contextual del `CameraRigSwitcher` | Cambia entre 1ª y 3ª persona |

### 3.12 Errores comunes

| Síntoma | Causa probable |
| --- | --- |
| El personaje flota o nunca está "grounded" | El origen no está en los pies, `groundMask` incluye o excluye mal las capas, o el Player no está en la capa `Player` |
| Salta infinitamente | Falta la condición `VerticalVelocity <= 0.01f` en el coyote (ya está en el código) |
| El personaje tiembla en el suelo | Dos componentes llaman `controller.Move()`. Debe haber solo `Motor3D` |
| `Camera.main` es `null` | La cámara no tiene el tag `MainCamera` |
| La cámara no se mueve | Falta el `CinemachineBrain` en la cámara real, o todas las virtuales tienen prioridad 0 |
| `PrioritySettings` no se encuentra | Falta `Unity.Cinemachine` en las referencias de `Framework.CameraRig`, o tienes Cinemachine 2 |
| Mueve al personaje hacia donde no es | `Mover3D` usa la cámara real; verifica que la cámara real está siguiendo a la virtual correcta |
| En 3ª persona el modelo da vueltas con la cámara | `CameraTarget` es hijo de algo que gira. Debe colgar del Player raíz (que no rota) |

### 3.13 Checkpoint

- [ ] Todas las pruebas de la tabla funcionan.
- [ ] Puedes cambiar `jumpHeight` y `moveSpeed` en el asset sin tocar código.
- [ ] Sabes explicar por qué hay un solo `controller.Move()`.
- [ ] Cambias entre 1ª y 3ª persona con el menú contextual.

---