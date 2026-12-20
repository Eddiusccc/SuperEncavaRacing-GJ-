## Módulo 1: Core + Input

**Objetivo:** completar Core con los eventos compartidos y construir un **wrapper de Input** que todos los módulos (2D, 3D, UI) usen, sin que ninguno conozca el Input System directamente.

### 1.1 Completar Core: eventos y tipos compartidos

Estos archivos los usarán módulos posteriores. Créalos ahora para no volver a Core después.

**`Core/Events/GameStateChanged.cs`**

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
    /// <summary>
    /// Se publica cuando el input de gameplay se activa o desactiva
    /// </summary>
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
  Framework.Input.asmdef     (refs: Framework.Core, Unity.InputSystem; Root Namespace: Framework.Input)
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
3. **C# Class Name:** `GameInput`. **C# Class Namespace:** `Framework.Input`.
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

namespace Framework.Input
{
    /// <summary>
    /// Wrapper que encapsula el sistema de entrada personalizado (sin usar Unity Input System).
    /// </summary>
    [CreateAssetMenu(fileName = "InputReader", menuName = "Framework/Input Reader")]
    public class InputReader : ScriptableObject, GameInput.IGameplayActions, GameInput.ICommonActions
    {
        // Clase generada que implementa IGameplayActions y ICommonActions.
        [SerializeField] GameInput controls;

        // Valores que se pueden consultar en cualquier momento (polling)
        public Vector2 Move {get; private set; }
        public Vector2 Look {get; private set; }
        public bool LookFromGamepad {get; private set; }
        public bool JumpHeld {get; private set; }

        // Eventos de "acabo de pasar" (pusar/saltar)
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action DashPressed;
        public event Action InteractPressed;
        public event Action PausePressed;

        // Eventos NO Implementados
        public event Action AttackPressed;
        public event Action CrouchPresed;
        public event Action PreviousPressed;
        public event Action NextPressed;
        public bool GameplayEnable => controls != null && controls.Gameplay.enabled;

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

        // ----- Control del modo de input ------
        /// <summary>
        /// Habilita el sistema de entrada.
        /// </summary>
        public void EnableGameplay()
        {
            controls.Gameplay.Enable();
            EventBus.Publish(new GameplayInputChanged(true));
        }
        /// <summary>
        /// Deshabilita el sistema
        /// </summary>
        public void DisableGameplay()
        {
            controls.Gameplay.Disable();
            Move = Vector2.zero;
            Look = Vector2.zero;
            EventBus.Publish(new GameplayInputChanged(false));
        }

        // ----- Callbacks de GameInput.IGameplayActions -----
        /// <summary>
        /// Procesa movimiento
        /// </summary>
        /// <param name="ctx"></param>
        public void OnMove(InputAction.CallbackContext ctx) => Move = ctx.ReadValue<Vector2>();

        /// <summary>
        /// Procesa mirada
        /// </summary>
        /// <param name="ctx"></param>
        public void OnLook(InputAction.CallbackContext ctx)
        {
            Look = ctx.ReadValue<Vector2>();
            if (ctx.control != null) LookFromGamepad = ctx.control.device is Gamepad;
        }

        /// <summary>
        /// Procesa salto
        /// </summary>
        /// <param name="ctx"></param>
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

        /// <summary>
        /// Procesa Dash
        /// </summary>
        /// <param name="ctx"></param>
        public void OnDash(InputAction.CallbackContext ctx)
        {
            if (ctx.started) DashPressed?.Invoke();
        }

        /// <summary>
        /// Procesa interaccion
        /// </summary>
        /// <param name="ctx"></param>
        public void OnInteract(InputAction.CallbackContext ctx)
        {
            if (ctx.started) InteractPressed?.Invoke();
        }

        /// <summary>
        /// Procesa Ataque
        /// </summary>
        /// <param name="ctx"></param>
        public void OnAttack(InputAction.CallbackContext ctx)
        {
            // Funcion de Ataque
            if (ctx.started) AttackPressed?.Invoke();
        }
        public void OnCrouch(InputAction.CallbackContext ctx){
            // Funcion de Agachado
            if (ctx.started) CrouchPresed?.Invoke();
        }
        public void OnPrevious(InputAction.CallbackContext ctx){
            // Funcion de Previo (ni idea que)
            if (ctx.started) PreviousPressed?.Invoke();
        }
        public void OnNext(InputAction.CallbackContext ctx){
            // Funcion de Siguiente (ni idea que)
            if (ctx.started) NextPressed?.Invoke();
        }

        // ----- Callback de GameInput.ICommonActions -----
        /// <summary>
        /// Procesa pausa en mapa de acciones diferente
        /// </summary>
        /// <param name="ctx"></param>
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
    void OnJump()       => Debug.Log("Salto");
    void OnInteract()   => Debug.Log("Interactuar");
    void OnPause()      => Debug.Log("Pausa");
    void Update()
    {
        // Debug de Move
        if (input.Move != Vector2.zero) Debug.Log($"Move: {input.Move}");
    }
}
```

4. Escena nueva con un objeto vacío y `InputDebug`. Arrastra el asset `InputReader` al campo.
5. Play: pulsa **WASD**, **Espacio**, **E**, **Escape** y mueve el stick de un mando si tienes. Deben salir los logs.

### 1.9 Errores comunes

| Síntoma | Causa probable |
| --- | --- |
| `GameInput` no existe | No marcaste **Generate C# Class** o no pulsaste **Apply**. O el namespace no coincide con `Framework.Input` |
| `InputSystem` / `Gamepad` no se encuentra | Falta `Unity.InputSystem` en las referencias de `Framework.Input` |
| Error de "does not implement interface member `OnXxx`" | Tienes una acción en el asset sin su método en `InputReader` |
| Nada responde | *Active Input Handling* en "Input Manager (Old)" o falta arrastrar el `InputReader` al campo |
| Warning del EventSystem sobre input | Selecciona el EventSystem y pulsa **Replace with InputSystemUIInputModule** |

### 1.10 Checkpoint

- [x] Los logs aparecen con teclado y (si tienes) mando.
- [x] Ningún script fuera de `Input/` usa `using UnityEngine.InputSystem;`.
- [x] Sabes explicar por qué `Pause` está en el mapa `Common`.

---
