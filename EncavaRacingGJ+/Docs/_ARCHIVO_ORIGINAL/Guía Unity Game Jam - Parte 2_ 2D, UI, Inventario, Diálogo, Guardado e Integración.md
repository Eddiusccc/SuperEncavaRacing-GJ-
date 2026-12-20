## Módulo 4: Movimiento 2D (platformer + top-down)

**Objetivo:** reutilizar la misma filosofía y el **mismo `MovementConfig`** del módulo 3, con `Rigidbody2D`.

**Qué reutilizas:** `InputReader`, `MovementConfig`, la idea de componentes pequeños. **Qué cambia:** en 2D se usa `Rigidbody2D` (no hay `CharacterController`), el movimiento va en `FixedUpdate`, y la gravedad la pone el motor de física (la ajustamos con `gravityScale`).

### 4.1 Estructura

Todo dentro del mismo assembly `Framework.Movement`, en la carpeta `Movement/2D/`:

```
Movement/2D/
  GroundCheck2D.cs
  Mover2D.cs
  Jumper2D.cs
  Dasher2D.cs
  TopDownMover2D.cs
```

Crea un asset aparte (`Platformer2D`, *Create → Framework → Movement Config*) con valores propios: `moveSpeed` 7, `jumpHeight` 2.5, `gravity` -35.

### 4.2 `GroundCheck2D`

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class GroundCheck2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] Vector2 boxSize = new(0.5f, 0.2f);

        public bool IsGrounded { get; private set; }

        public void Refresh()
        {
            IsGrounded = Physics2D.OverlapBox(Center(), boxSize, 0f, config.groundMask) != null;
        }

        Vector2 Center()
            => (Vector2)transform.position + Vector2.down * config.groundCheckOffset;

        void OnDrawGizmosSelected()
        {
            if (config == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Center(), boxSize);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Physics2D.OverlapBox(centro, tamaño, ángulo, máscara)` | Devuelve un `Collider2D` si algo toca esa caja, o `null` si no |
| `new(0.5f, 0.2f)` | `new` sin repetir el tipo (C# deduce `Vector2`) |
| `OnDrawGizmosSelected` | Dibuja ayudas visuales en la Scene cuando seleccionas el objeto. Así **ves** la caja amarilla |
| `(Vector2)transform.position` | Convierte `Vector3` a `Vector2` (descarta Z) |

### 4.3 `Mover2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Mover2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] SpriteRenderer sprite;   // opcional, para voltear

        Rigidbody2D rb;

        public bool Locked { get; set; }   // true durante el dash

        void Awake() => rb = GetComponent<Rigidbody2D>();

        void FixedUpdate()
        {
            if (Locked) return;

            float x = input.Move.x;
            float target = x * config.moveSpeed;
            float rate = Mathf.Abs(x) > 0.01f ? config.acceleration : config.deceleration;

            float newX = Mathf.MoveTowards(rb.linearVelocity.x, target, rate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);

            if (sprite != null && Mathf.Abs(x) > 0.01f)
                sprite.flipX = x < 0f;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `FixedUpdate` | Se ejecuta a intervalos fijos, sincronizado con la física. Todo lo que toque un `Rigidbody` va aquí |
| `Time.fixedDeltaTime` | El paso fijo de la física (0.02 s por defecto) |
| `rb.linearVelocity` | Velocidad del Rigidbody2D (en Unity 6; antes `velocity`) |
| `sprite.flipX` | Voltea el sprite horizontalmente |
| `Mathf.Abs(x)` | Valor absoluto |

### 4.4 `Jumper2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Jumper2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] GroundCheck2D ground;

        Rigidbody2D rb;
        float coyoteTimer, bufferTimer;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            // Convertimos nuestra gravedad (m/s²) al multiplicador de Unity
            rb.gravityScale = config.gravity / Physics2D.gravity.y;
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
            Vector2 v = rb.linearVelocity;
            if (v.y > 0f)
                rb.linearVelocity = new Vector2(v.x, v.y * config.jumpCutMultiplier);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            ground.Refresh();

            if (ground.IsGrounded && rb.linearVelocity.y <= 0.01f)
                coyoteTimer = config.coyoteTime;
            else
                coyoteTimer -= dt;

            bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f)
            {
                float v = Mathf.Sqrt(2f * config.jumpHeight * -config.gravity);
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, v);
                bufferTimer = coyoteTimer = 0f;
            }
        }
    }
}
```

`Physics2D.gravity` es la gravedad global del proyecto (por defecto `(0, -9.81)`). `gravityScale` es un multiplicador por objeto, así que `gravityScale = -35 / -9.81 ≈ 3.57` da una gravedad efectiva de -35.

### 4.5 `Dasher2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Dasher2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Mover2D mover;

        Rigidbody2D rb;
        float normalGravity;
        float dashTimer, cooldownTimer;
        float facing = 1f;
        float dashDirection = 1f;

        public bool IsDashing => dashTimer > 0f;

        void Awake() => rb = GetComponent<Rigidbody2D>();

        // Start corre después de los Awake de todos: ya está la gravedad puesta
        void Start() => normalGravity = rb.gravityScale;

        void OnEnable()  => input.DashPressed += TryDash;
        void OnDisable() => input.DashPressed -= TryDash;

        void TryDash()
        {
            if (IsDashing || cooldownTimer > 0f) return;

            dashDirection = facing;
            dashTimer = config.dashDuration;
            cooldownTimer = config.dashCooldown;
            mover.Locked = true;
            rb.gravityScale = 0f;   // sin caída durante el dash
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            cooldownTimer -= dt;

            if (Mathf.Abs(input.Move.x) > 0.1f)
                facing = Mathf.Sign(input.Move.x);

            if (!IsDashing) return;

            dashTimer -= dt;
            rb.linearVelocity = new Vector2(dashDirection * config.dashSpeed, 0f);

            if (dashTimer <= 0f)
            {
                mover.Locked = false;
                rb.gravityScale = normalGravity;
                rb.linearVelocity = new Vector2(dashDirection * config.moveSpeed, 0f);
            }
        }
    }
}
```

### 4.6 `TopDownMover2D` (vista cenital)

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class TopDownMover2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;

        Rigidbody2D rb;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
        }

        void FixedUpdate()
        {
            Vector2 target = input.Move * config.moveSpeed;
            float rate = target.sqrMagnitude > 0.01f ? config.acceleration : config.deceleration;

            rb.linearVelocity = Vector2.MoveTowards(
                rb.linearVelocity, target, rate * Time.fixedDeltaTime);
        }
    }
}
```

`input.Move` ya viene con longitud máxima 1 (el composite WASD está en *Digital Normalized*), así que la diagonal no es más rápida.

### 4.7 Armar el Player 2D (platformer)

```
Player2D                  ← capa "Player"
  SpriteRenderer, Rigidbody2D, CapsuleCollider2D (o Box)
  GroundCheck2D, Mover2D, Jumper2D, Dasher2D
```

1. **Rigidbody2D:** Body Type **Dynamic**, **Freeze Rotation Z** activado, **Interpolate: Interpolate**, **Collision Detection: Continuous**.
2. **Collider:** crea un **Physics Material 2D** con **Friction 0** y asígnalo, para que no se pegue a las paredes.
3. Origen del objeto **en los pies** (si el pivote del sprite está en el centro, mueve el sprite como hijo).
4. Suelo y plataformas en una capa `Ground`. En el `MovementConfig` pon **Ground Mask** = solo `Ground`.
5. Arrastra a cada componente el config, el `InputReader`, y las referencias del mismo objeto.
6. Cámara: usa el rig `CM_Follow2D` del módulo 3.

### 4.8 Reutilizar la máquina de estados (opcional)

Si más adelante quieres animaciones, no metas `if` en los movers: crea una `StateMachine` con estados `Idle`, `Run`, `Jump`, `Fall` y transiciones por condiciones (`rb.linearVelocity.y > 0.1f`, `ground.IsGrounded`...). Cada estado solo cambia de animación. Los movers siguen sin cambiar.

### 4.9 Prueba: `Movement2D_Demo`

Una escena con suelo, 3 plataformas a distintas alturas, un hueco y una pared.

| Prueba | Resultado |
| --- | --- |
| A/D | Acelera y frena suave, el sprite se voltea |
| Espacio mantenido vs. pulsación corta | Salto alto vs. salto corto |
| Salto justo al salir del borde | Funciona (coyote) |
| Shift | Dash horizontal sin caer |
| Gizmo amarillo | Visible bajo los pies al seleccionar el Player |
| Pegarse a una pared saltando | No se queda pegado (fricción 0) |

### 4.10 Errores comunes

| Síntoma | Causa |
| --- | --- |
| Nunca "grounded" | `groundMask` incluye la capa `Player` o no incluye `Ground`; o la caja no llega al suelo (mira el gizmo) |
| Se mueve a tirones | Falta **Interpolate** en el Rigidbody2D |
| El salto es distinto a lo esperado | Revisa que `gravityScale` se calcula en `Awake` y que no la cambias a mano en el Inspector |
| Tiembla al estar de pie | `Mover2D` escribe en `FixedUpdate`; no mezcles con código en `Update` |
| El sprite no se voltea | Falta arrastrar el `SpriteRenderer` en `Mover2D` |

### 4.11 Checkpoint

- [ ] Platformer funcional con coyote, buffer, salto variable y dash.
- [ ] Top-down funcional con un solo componente.
- [ ] Ambos usan el mismo `InputReader` y `MovementConfig` que el 3D.

---

## Módulo 5: UI / HUD

**Objetivo:** pantallas con navegación tipo "pila" (push/pop) y widgets del HUD que **escuchan eventos**.

**Decisión tomada:** **uGUI + TextMeshPro** para todo el framework. No mezcles con UI Toolkit.

### 5.1 Estructura

```
_Framework/UI/
  Framework.UI.asmdef     (refs: Core, UnityEngine.UI, Unity.TextMeshPro; namespace: Framework.UI)
  EventWidget.cs
  UIScreen.cs
  ScreenManager.cs
  Widgets/
    HealthWidget.cs
    ScoreWidget.cs
    InteractPromptWidget.cs

_Game/UI/
  MainMenuScreen.cs
  PauseScreen.cs
  GameOverScreen.cs
  UIFlowController.cs
```

### 5.2 `EventWidget<T>`: la base de todos los widgets

Como todos los widgets hacen lo mismo (suscribirse al activarse y desuscribirse al desactivarse), lo escribimos **una sola vez**.

**`UI/EventWidget.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.UI
{
    public abstract class EventWidget<T> : MonoBehaviour where T : struct
    {
        protected virtual void OnEnable()  => EventBus.Subscribe<T>(OnEvent);
        protected virtual void OnDisable() => EventBus.Unsubscribe<T>(OnEvent);

        protected abstract void OnEvent(T evt);
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `abstract class` | Clase base que no se puede usar sola; obliga a las hijas a completar partes |
| `abstract void OnEvent(T evt)` | Método sin cuerpo: cada widget hijo **debe** implementarlo |
| `virtual` | Permite que las hijas lo reemplacen con `override` si lo necesitan |
| `EventWidget<T> where T : struct` | Clase genérica: `EventWidget<HealthChanged>` es "un widget que escucha `HealthChanged`" |

### 5.3 Widgets del HUD

**`UI/Widgets/HealthWidget.cs`** (reemplaza el `HealthBar` de la demo)

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.UI
{
    public class HealthWidget : EventWidget<HealthChanged>
    {
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text label;   // opcional

        protected override void OnEvent(HealthChanged e)
        {
            if (slider != null) slider.value = (float)e.Current / e.Max;
            if (label != null) label.text = $"{e.Current} / {e.Max}";
        }
    }
}
```

**`UI/Widgets/ScoreWidget.cs`**

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;

namespace Framework.UI
{
    public class ScoreWidget : EventWidget<ScoreChanged>
    {
        [SerializeField] TMP_Text label;

        protected override void OnEvent(ScoreChanged e)
            => label.text = $"Puntos: {e.Score}";
    }
}
```

**`UI/Widgets/InteractPromptWidget.cs`**

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;

namespace Framework.UI
{
    public class InteractPromptWidget : EventWidget<InteractPromptChanged>
    {
        [SerializeField] TMP_Text label;

        protected override void OnEvent(InteractPromptChanged e)
        {
            bool hasPrompt = !string.IsNullOrEmpty(e.Prompt);
            label.enabled = hasPrompt;
            if (hasPrompt) label.text = $"[E] {e.Prompt}";
        }
    }
}
```

> **Trampa clásica:** el widget **nunca debe desactivar el GameObject donde vive su propio script**, porque al desactivarse se desuscribe (`OnDisable`) y no se entera de que debe volver a aparecer. Oculta un **hijo** o desactiva solo el componente de texto (`label.enabled`), como arriba.

### 5.4 `UIScreen` y `ScreenManager`

**`UI/UIScreen.cs`**

```csharp
using UnityEngine;
using UnityEngine.EventSystems;

namespace Framework.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIScreen : MonoBehaviour
    {
        [SerializeField] GameObject firstSelected;   // botón que se selecciona al mostrar (mando/teclado)

        CanvasGroup group;

        public bool IsVisible { get; private set; }

        protected virtual void Awake()
        {
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        public void Show()
        {
            SetVisible(true);
            if (firstSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(firstSelected);
            OnShown();
        }

        public void Hide()
        {
            SetVisible(false);
            OnHidden();
        }

        void SetVisible(bool visible)
        {
            IsVisible = visible;
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        protected virtual void OnShown() { }
        protected virtual void OnHidden() { }
    }
}
```

**Por qué ocultamos con `CanvasGroup` y no con `SetActive(false)`:** un objeto desactivado no recibe eventos del `EventBus`. Con `CanvasGroup` la pantalla sigue "viva" (activa), solo invisible y sin interacción. Esto es lo que permitirá, por ejemplo, que el panel del inventario siga escuchando cambios aunque esté cerrado.

| Concepto | Explicación |
| --- | --- |
| `CanvasGroup` | Componente que controla un grupo de UI: `alpha` (transparencia), `interactable` (clicable), `blocksRaycasts` (bloquea clics) |
| `EventSystem.current.SetSelectedGameObject(obj)` | Selecciona un elemento de UI para navegar con teclado o mando |

**`UI/ScreenManager.cs`**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.UI
{
    public class ScreenManager : MonoBehaviour
    {
        [SerializeField] List<UIScreen> screens = new();

        readonly Dictionary<Type, UIScreen> byType = new();
        readonly Stack<UIScreen> stack = new();

        public UIScreen Current => stack.Count > 0 ? stack.Peek() : null;

        void Awake()
        {
            foreach (var screen in screens)
                byType[screen.GetType()] = screen;
        }

        public T Push<T>() where T : UIScreen
        {
            if (!byType.TryGetValue(typeof(T), out var screen))
            {
                Debug.LogError($"ScreenManager: no hay una pantalla de tipo {typeof(T).Name}");
                return null;
            }

            if (stack.Count > 0) stack.Peek().Hide();   // la anterior se oculta
            stack.Push(screen);
            screen.Show();
            return (T)screen;
        }

        public void Pop()
        {
            if (stack.Count == 0) return;
            stack.Pop().Hide();
            if (stack.Count > 0) stack.Peek().Show();
        }

        public void Clear()
        {
            while (stack.Count > 0) stack.Pop().Hide();
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Stack<T>` | Pila: lo último que entra es lo primero que sale. `Push` añade, `Pop` quita, `Peek` mira la cima sin quitar |
| `Push<T>() where T : UIScreen` | Método genérico: `Push<PauseScreen>()` busca la pantalla de ese tipo |
| `typeof(T)` / `GetType()` | El tipo (clase) como objeto. Son la clave del diccionario |
| `(T)screen` | Conversión (cast) de `UIScreen` al tipo concreto |

### 5.5 Pantallas concretas (en `_Game/UI/`)

Tres clases vacías: sirven de "identificador" de tipo para `Push<T>()`.

```csharp
using Framework.UI;

public class MainMenuScreen : UIScreen { }
```

```csharp
using Framework.UI;

public class PauseScreen : UIScreen { }
```

```csharp
using Framework.UI;

public class GameOverScreen : UIScreen { }
```

### 5.6 Conectar UI y flujo del juego

**`_Game/UI/UIFlowController.cs`**

```csharp
using Framework.Core;
using Framework.UI;
using UnityEngine;

public class UIFlowController : MonoBehaviour
{
    [SerializeField] ScreenManager screens;
    [SerializeField] CanvasGroup hud;

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);

    void OnStateChanged(GameStateChanged e)
    {
        switch (e.Current)
        {
            case GameState.Menu:
                screens.Clear();
                screens.Push<MainMenuScreen>();
                break;
            case GameState.Playing:
                screens.Clear();
                break;
            case GameState.Paused:
                screens.Push<PauseScreen>();
                break;
            case GameState.GameOver:
                screens.Clear();
                screens.Push<GameOverScreen>();
                break;
        }

        if (hud != null)
            hud.alpha = (e.Current == GameState.Playing || e.Current == GameState.Paused) ? 1f : 0f;
    }
}
```

`switch` es un `if / else if` en cadena sobre un mismo valor: cada `case` es una opción y `break` cierra cada una.

### 5.7 Armar la escena de UI

```
Canvas                       (Screen Space - Overlay, Canvas Scaler: Scale With Screen Size 1920x1080, Match 0.5)
 ├─ HUD                      (+ CanvasGroup)
 │   ├─ HealthSlider         (Slider + HealthWidget)  + HealthLabel (TMP)
 │   ├─ ScoreLabel           (TMP + ScoreWidget)
 │   └─ InteractPrompt       (TMP + InteractPromptWidget)
 └─ Screens
     ├─ MainMenuScreen       (Panel + CanvasGroup + MainMenuScreen)  → botón "Jugar"
     ├─ PauseScreen          (Panel + CanvasGroup + PauseScreen)     → "Reanudar", "Menú"
     └─ GameOverScreen       (Panel + CanvasGroup + GameOverScreen)  → "Reintentar", "Menú"
EventSystem                  (con InputSystemUIInputModule)
UIRoot                       (ScreenManager + UIFlowController)
Flow                         (GameFlow)
```

**Pasos clave:**

1. En `ScreenManager`, arrastra a la lista **Screens** los tres paneles.
2. En `UIFlowController`, arrastra el `ScreenManager` y el `CanvasGroup` del HUD.
3. En cada `UIScreen`, arrastra a **First Selected** su botón principal.
4. **Botones**: en *On Click ()* pulsa **+**, arrastra el objeto `Flow` y elige la función de `GameFlow`:

| Botón | Función |
| --- | --- |
| Jugar / Reintentar | `GameFlow.RequestStart` |
| Reanudar | `GameFlow.RequestPauseToggle` |
| Menú | `GameFlow.RequestMenu` |

### 5.8 Prueba

1. Play: aparece el menú principal, el HUD está oculto, el cursor es visible.
2. **Jugar**: desaparece el menú, aparece el HUD.
3. **Escape**: aparece la pantalla de pausa y el juego se congela.
4. **Reanudar** (o Escape otra vez): vuelve.
5. Con el `Health` en escena, prueba **Test: recibir 10 de daño** y mira la barra.
6. Desde el menú contextual de `GameFlow`: **Test: Game Over**.
7. Navega con las flechas/stick: el botón seleccionado debe moverse (por `firstSelected`).

### 5.9 Errores comunes

| Síntoma | Causa |
| --- | --- |
| Los botones no responden | Falta `EventSystem`, falta `Graphic Raycaster` en el Canvas, o el `CanvasGroup` tiene `blocksRaycasts` falso |
| La pantalla de pausa no aparece | El `ScreenManager` no tiene el panel en su lista, o el tipo de la clase no coincide |
| La barra no se actualiza | El widget está en un objeto desactivado, o falta arrastrar el Slider |
| Animaciones de UI congeladas en pausa | En el `Animator` pon **Update Mode: Unscaled Time** |
| `Push<...>` da error "no hay una pantalla" | Ese panel no tiene el script (`PauseScreen`...) o no está en la lista |

### 5.10 Checkpoint

- [ ] Menú → Juego → Pausa → Game Over funciona con botones y teclado.
- [ ] Los widgets del HUD **no referencian** al jugador.
- [ ] Sabes explicar por qué ocultamos pantallas con `CanvasGroup`.

---

## Módulo 6: Inventario

**Objetivo:** un inventario con **lógica pura primero** (sin UI), datos en ScriptableObjects, stackeo, uso de objetos y eventos. La UI viene después como una capa aparte.

### 6.1 Estructura

```
_Framework/Inventory/
  Framework.Inventory.asmdef   (refs: Core, Framework.UI, UnityEngine.UI, Unity.TextMeshPro; namespace: Framework.Inventory)
  ItemData.cs
  ConsumableItem.cs
  IUsable.cs
  ItemStack.cs
  Inventory.cs                 (clase C# pura, sin MonoBehaviour)
  InventoryEvents.cs
  InventoryHolder.cs           (el componente que vive en el jugador)
  ItemPickup.cs                (objeto del mundo que se recoge)
  UI/
    InventoryUI.cs
    InventorySlotView.cs
```

> **Compromiso práctico:** la UI del inventario vive en el mismo assembly para ir rápido. Si luego quieres separarla, crea un `.asmdef` aparte (`Framework.Inventory.UI`) que referencie `Framework.Inventory`.

### 6.2 Los datos: `ItemData`

**`Inventory/ItemData.cs`**

```csharp
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "NewItem", menuName = "Framework/Inventory/Item")]
    public class ItemData : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [SerializeField, TextArea] string description;
        [SerializeField] Sprite icon;
        [SerializeField, Min(1)] int maxStack = 1;

        public string Id => id;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public int MaxStack => maxStack;

        // Si no pones id, usa el nombre del asset. El id debe ser único y NO cambiar
        // una vez que tengas partidas guardadas.
        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = name;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[SerializeField, TextArea]` | Dos atributos juntos: campo privado visible, con caja de texto grande |
| `[Min(1)]` | El Inspector no deja poner menos de 1 |
| `public string Id => id;` | Propiedad de solo lectura que expone el campo privado. Los datos se ven pero no se modifican |
| `OnValidate()` | Unity la llama en el Editor cuando cambias algo en el Inspector. Útil para rellenar o validar valores |

**Por qué un `id` de texto:** cuando guardemos la partida no puedes guardar una referencia al asset; guardas su `id` y luego lo buscas.

### 6.3 Objetos usables

**`Inventory/IUsable.cs`**

```csharp
using UnityEngine;

namespace Framework.Inventory
{
    public interface IUsable
    {
        // Devuelve true si el objeto se gastó
        bool Use(GameObject user);
    }
}
```

**`Inventory/ConsumableItem.cs`**: una poción que cura.

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "NewConsumable", menuName = "Framework/Inventory/Consumable")]
    public class ConsumableItem : ItemData, IUsable
    {
        [SerializeField] int healAmount = 25;

        public bool Use(GameObject user)
        {
            if (user.TryGetComponent(out IHealable healable))
            {
                healable.Heal(healAmount);
                return true;
            }
            return false;
        }
    }
}
```

Fíjate: `ConsumableItem` cura usando la interfaz **`IHealable`** de Core. No conoce a `Health` ni al jugador. Funciona con cualquier cosa que se pueda curar.

### 6.4 El stack

**`Inventory/ItemStack.cs`**

```csharp
using System;

namespace Framework.Inventory
{
    [Serializable]
    public struct ItemStack
    {
        public ItemData Item;
        public int Amount;

        public bool IsEmpty => Item == null || Amount <= 0;
    }
}
```

### 6.5 La lógica pura: `Inventory`

**`Inventory/Inventory.cs`**

```csharp
using System;
using UnityEngine;

namespace Framework.Inventory
{
    // Clase C# normal: no es un MonoBehaviour, no depende de la escena ni de la UI
    public class Inventory
    {
        readonly ItemStack[] slots;

        public event Action Changed;

        public int Capacity => slots.Length;

        public Inventory(int capacity) => slots = new ItemStack[capacity];

        public ItemStack Get(int index) => slots[index];

        // Devuelve la cantidad que NO cupo (0 = todo entró)
        public int Add(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return amount;

            // 1) Rellenar stacks existentes del mismo objeto
            for (int i = 0; i < slots.Length && amount > 0; i++)
            {
                if (slots[i].IsEmpty || slots[i].Item != item) continue;

                int space = item.MaxStack - slots[i].Amount;
                int moved = Mathf.Min(space, amount);
                slots[i].Amount += moved;
                amount -= moved;
            }

            // 2) Usar huecos vacíos
            for (int i = 0; i < slots.Length && amount > 0; i++)
            {
                if (!slots[i].IsEmpty) continue;

                int moved = Mathf.Min(item.MaxStack, amount);
                slots[i] = new ItemStack { Item = item, Amount = moved };
                amount -= moved;
            }

            Changed?.Invoke();
            return amount;
        }

        public int Count(ItemData item)
        {
            int total = 0;
            foreach (var s in slots)
                if (!s.IsEmpty && s.Item == item) total += s.Amount;
            return total;
        }

        public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

        // Quita la cantidad indicada; devuelve false (sin quitar nada) si no hay suficiente
        public bool Remove(ItemData item, int amount)
        {
            if (amount <= 0 || !Has(item, amount)) return false;

            for (int i = slots.Length - 1; i >= 0 && amount > 0; i--)
            {
                if (slots[i].IsEmpty || slots[i].Item != item) continue;

                int taken = Mathf.Min(slots[i].Amount, amount);
                slots[i].Amount -= taken;
                amount -= taken;
                if (slots[i].Amount <= 0) slots[i] = default;
            }

            Changed?.Invoke();
            return true;
        }

        // Usa el objeto del slot. Si es consumible y se gastó, resta 1
        public bool Use(int index, GameObject user)
        {
            var stack = slots[index];
            if (stack.IsEmpty) return false;

            if (stack.Item is IUsable usable && usable.Use(user))
            {
                slots[index].Amount--;
                if (slots[index].Amount <= 0) slots[index] = default;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        // Para restaurar partidas guardadas
        public void Set(int index, ItemData item, int amount)
        {
            slots[index] = (item == null || amount <= 0)
                ? default
                : new ItemStack { Item = item, Amount = amount };
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `ItemStack[] slots` | Un array de tamaño fijo: cada posición es un hueco de la mochila |
| `slots[i].Amount += moved` | Modifica el struct **dentro del array** directamente (con arrays esto sí funciona) |
| `default` | El valor "vacío" de cualquier tipo. Para un struct: todos sus campos en `null`/`0` |
| `for (int i = 0; i < n && amount > 0; i++)` | Bucle con una segunda condición para cortar antes si ya no queda nada que meter |
| `stack.Item is IUsable usable` | "¿Este objeto implementa `IUsable`? Si sí, guárdalo en `usable`". Es la forma limpia de comprobar una interfaz |
| `Mathf.Min(a, b)` | El menor de los dos |

**Por qué lógica pura:** puedes probar el inventario sin UI ni escena, y mañana lo usas con un cofre, un enemigo o una tienda.

### 6.6 Eventos del inventario

**`Inventory/InventoryEvents.cs`**

```csharp
using Framework.Core;

namespace Framework.Inventory
{
    // Publicado cada vez que el inventario cambia. Lleva una referencia al inventario
    // para que la UI se dibuje completa a partir de él.
    public readonly struct InventoryChanged
    {
        public readonly Inventory Source;
        public InventoryChanged(Inventory source) => Source = source;
    }

    // La UI pide usar el objeto de un slot (por ejemplo, al hacer clic)
    public readonly struct UseItemRequested
    {
        public readonly int Slot;
        public UseItemRequested(int slot) => Slot = slot;
    }
}
```

(El `using Framework.Core;` no es necesario aquí; puedes quitarlo si el editor lo marca como no usado.)

### 6.7 El componente: `InventoryHolder`

**`Inventory/InventoryHolder.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryHolder : MonoBehaviour
    {
        [SerializeField, Min(1)] int capacity = 12;
        [SerializeField] bool listenToUIRequests = true;   // true solo en el inventario del jugador

        [Header("Pruebas")]
        [SerializeField] ItemData testItem;

        public Inventory Inventory { get; private set; }

        void Awake()
        {
            Inventory = new Inventory(capacity);
            Inventory.Changed += OnInventoryChanged;
        }

        void OnDestroy() => Inventory.Changed -= OnInventoryChanged;

        void OnEnable()
        {
            if (listenToUIRequests) EventBus.Subscribe<UseItemRequested>(OnUseRequested);
        }

        void OnDisable()
        {
            if (listenToUIRequests) EventBus.Unsubscribe<UseItemRequested>(OnUseRequested);
        }

        // Para que la UI reciba el estado inicial (la UI se suscribe en OnEnable)
        void Start() => Inventory.NotifyChanged();

        void OnInventoryChanged() => EventBus.Publish(new InventoryChanged(Inventory));

        void OnUseRequested(UseItemRequested e)
        {
            if (e.Slot >= 0 && e.Slot < Inventory.Capacity)
                Inventory.Use(e.Slot, gameObject);
        }

        [ContextMenu("Test: añadir 3 del objeto de prueba")]
        void TestAdd()
        {
            if (testItem == null) return;
            int leftover = Inventory.Add(testItem, 3);
            Debug.Log(leftover == 0 ? "Entró todo" : $"No cupieron {leftover}");
        }
    }
}
```

### 6.8 Recoger objetos del mundo (usa `IInteractable`)

**`Inventory/ItemPickup.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class ItemPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] ItemData item;
        [SerializeField, Min(1)] int amount = 1;

        public string Prompt => $"Recoger {item.DisplayName}";

        public void Interact(GameObject who)
        {
            if (!who.TryGetComponent(out InventoryHolder holder)) return;

            int leftover = holder.Inventory.Add(item, amount);
            if (leftover == 0) Destroy(gameObject);
            else amount = leftover;   // lo que no cupo se queda en el suelo
        }
    }
}
```

El objeto necesita un **Collider** (puede ser *Is Trigger*) para que el `Interactor` del módulo 7 lo detecte.

### 6.9 La UI del inventario

**`Inventory/UI/InventorySlotView.cs`**

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.Inventory
{
    public class InventorySlotView : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TMP_Text count;
        [SerializeField] Button button;

        int index;

        public void Init(int slotIndex)
        {
            index = slotIndex;
            button.onClick.AddListener(OnClicked);
        }

        public void Set(ItemStack stack)
        {
            bool has = !stack.IsEmpty;
            icon.enabled = has;
            icon.sprite = has ? stack.Item.Icon : null;
            count.text = has && stack.Amount > 1 ? stack.Amount.ToString() : "";
        }

        void OnClicked() => EventBus.Publish(new UseItemRequested(index));
    }
}
```

**`Inventory/UI/InventoryUI.cs`**

```csharp
using System.Collections.Generic;
using Framework.UI;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryUI : EventWidget<InventoryChanged>
    {
        [SerializeField] InventorySlotView slotPrefab;
        [SerializeField] Transform container;   // padre con un Grid Layout Group

        readonly List<InventorySlotView> views = new();

        protected override void OnEvent(InventoryChanged e)
        {
            Inventory inv = e.Source;

            // Crear los slots que falten
            while (views.Count < inv.Capacity)
            {
                var view = Instantiate(slotPrefab, container);
                view.Init(views.Count);
                views.Add(view);
            }

            for (int i = 0; i < views.Count; i++)
                views[i].Set(inv.Get(i));
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Instantiate(prefab, padre)` | Crea una copia del prefab como hijo de `padre` |
| `button.onClick.AddListener(fn)` | Registra por código una función para el clic del botón |
| `stack.Amount.ToString()` | Convierte el número a texto |
| `while (cond) { ... }` | Repite mientras la condición sea verdadera |
| `Grid Layout Group` | Componente de UI que ordena a sus hijos en cuadrícula automáticamente |

**Montar la UI:**

1. Un panel `InventoryPanel` (con `CanvasGroup` y script `UIScreen` si quieres abrirlo con el `ScreenManager`; o déjalo siempre visible mientras practicas).
2. Dentro, un objeto `Slots` con **Grid Layout Group** (Cell Size 80x80, Spacing 8).
3. Prefab `SlotView`: un `Button` con un hijo `Icon` (Image) y un hijo `Count` (TMP). Añade `InventorySlotView` y arrastra Icon, Count y Button.
4. Añade `InventoryUI` al panel: arrastra el prefab y el contenedor `Slots`.

> **Regla de oro de la UI:** el panel debe estar **activo** para recibir eventos. Si necesitas abrir y cerrar, usa `CanvasGroup` (como `UIScreen`), no `SetActive(false)`.

### 6.10 Prueba: `Inventory_Demo`

1. Crea 3 `ItemData` (*Create → Framework → Inventory → Item*): `Llave` (maxStack 1), `Moneda` (maxStack 99), y un `ConsumableItem` `Pocion` (maxStack 5, healAmount 25). Dales un sprite.
2. En el Player: `InventoryHolder` con **Test Item = Moneda**, y `Health`.
3. Monta la UI como arriba.
4. Play → clic derecho en `InventoryHolder` → **Test: añadir 3**: aparecen 3 monedas en un slot.
5. Repítelo varias veces: el stack se llena hasta 99 y luego abre otro slot.
6. Cambia el Test Item a `Pocion`, añádela, resta vida con `Health → Test: recibir 10 de daño` y **haz clic en la poción**: la vida sube y la cantidad baja.

### 6.11 Errores comunes

| Síntoma | Causa |
| --- | --- |
| La UI no muestra nada al empezar | El panel estaba desactivado cuando se publicó el evento inicial, o falta `InventoryHolder` en la escena |
| Un clic en la poción no hace nada | `listenToUIRequests` desactivado, o el Player no tiene `Health` (no es `IHealable`) |
| Todos los inventarios reaccionan al clic | Solo uno (el del jugador) debe tener `listenToUIRequests` activo |
| `NullReferenceException` en `Add` | `Inventory` se crea en `Awake`; no lo uses antes (por ejemplo desde otro `Awake`) |
| El ítem no aparece con icono | El `ItemData` no tiene sprite asignado |

### 6.12 Checkpoint

- [ ] El inventario funciona por completo sin UI (pruébalo con logs).
- [ ] Stackeo, rellenado de huecos y objetos sobrantes funcionan.
- [ ] La poción cura al Player a través de `IHealable`, sin que el inventario conozca a `Health`.

---

## Módulo 7: Interacción + Diálogo

**Objetivo:** dos piezas. Primero un **`Interactor`** que detecta objetos interactuables cerca del jugador (lo usarán pickups, puertas y NPCs). Después un sistema de **diálogo** con datos en ScriptableObjects, un runner que emite eventos y una UI que los escucha.

### 7.1 Estructura

```
_Framework/Interaction/
  Framework.Interaction.asmdef   (refs: Core, Framework.Input; namespace: Framework.Interaction)
  Interactor.cs

_Framework/Dialogue/
  Framework.Dialogue.asmdef      (refs: Core, Framework.Input, Framework.UI, UnityEngine.UI, Unity.TextMeshPro; namespace: Framework.Dialogue)
  DialogueData.cs
  DialogueEvents.cs
  DialogueRunner.cs
  DialogueUI.cs
  NpcDialogue.cs
```

### 7.2 `Interactor`

**`Interaction/Interactor.cs`**

```csharp
using Framework.Core;
using Framework.Inputs;
using UnityEngine;

namespace Framework.Interaction
{
    public class Interactor : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] float radius = 2f;
        [SerializeField] LayerMask mask = ~0;
        [SerializeField] Transform origin;   // si es null usa este mismo transform

        readonly Collider[] hits = new Collider[8];
        IInteractable current;

        void OnEnable()  => input.InteractPressed += OnInteract;
        void OnDisable() => input.InteractPressed -= OnInteract;

        void Update()
        {
            IInteractable best = FindBest();
            if (best == current) return;

            current = best;
            string prompt = current != null ? current.Prompt : null;
            EventBus.Publish(new InteractPromptChanged(prompt));
        }

        void OnInteract()
        {
            // Volvemos a buscar: el objeto en caché pudo destruirse
            IInteractable target = FindBest();
            target?.Interact(gameObject);
        }

        IInteractable FindBest()
        {
            Vector3 center = (origin != null ? origin : transform).position;
            int count = Physics.OverlapSphereNonAlloc(
                center, radius, hits, mask, QueryTriggerInteraction.Collide);

            IInteractable best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                if (!hits[i].TryGetComponent(out IInteractable candidate)) continue;

                float d = (hits[i].transform.position - center).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = candidate;
                }
            }
            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere((origin != null ? origin : transform).position, radius);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Physics.OverlapSphereNonAlloc(centro, radio, buffer, máscara, trigger)` | Busca colliders dentro de una esfera. "NonAlloc" rellena un array que ya tienes (sin generar basura) y devuelve cuántos encontró |
| `Collider[] hits = new Collider[8]` | El buffer reutilizable. Máximo 8 resultados |
| `TryGetComponent(out IInteractable x)` | Pide el componente que implemente esa interfaz |
| `float.MaxValue` | El mayor `float` posible. Valor inicial para buscar el mínimo |
| `target?.Interact(...)` | Llama solo si `target` no es `null` |

**Por qué no usamos el `current` en caché al interactuar:** en Unity, un objeto destruido sigue pareciendo "no nulo" para una variable de interfaz durante un frame. Volver a buscar evita llamar a algo que ya no existe.

**Montaje:** añade `Interactor` al Player, arrastra el `InputReader`. Los objetos interactuables (pickups, NPCs, puertas) necesitan un **Collider**. Y el `InteractPromptWidget` del módulo 5 mostrará el texto.

### 7.3 Datos del diálogo

**`Dialogue/DialogueData.cs`**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Dialogue
{
    [CreateAssetMenu(fileName = "NewDialogue", menuName = "Framework/Dialogue/Dialogue")]
    public class DialogueData : ScriptableObject
    {
        public List<DialogueNode> nodes = new();   // el nodo 0 es el inicio
    }

    [Serializable]
    public class DialogueNode
    {
        public string speaker;
        [TextArea(2, 5)] public string text;
        public int next = -1;   // índice del siguiente nodo. -1 = fin. Se ignora si hay opciones
        public List<DialogueChoice> choices = new();
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text;
        public int next = -1;   // nodo al que lleva esta opción. -1 = fin
    }
}
```

**Cómo se lee un diálogo:**

```
Nodo 0: "Guardia": "¡Alto! ¿Qué buscas?"
   Opciones:
     "Busco la salida"   → nodo 1
     "Nada, ya me voy"   → nodo 2
Nodo 1: "Guardia": "Sigue el pasillo."          next = -1  (fin)
Nodo 2: "Guardia": "Más te vale."                next = -1  (fin)
```

| Concepto | Explicación |
| --- | --- |
| `[Serializable]` en una clase | Hace que Unity la muestre y guarde en el Inspector dentro del SO |
| `List<DialogueNode>` | Lista editable en el Inspector con el botón **+** |
| `[TextArea(2, 5)]` | Caja de texto multilínea (mín. 2, máx. 5 líneas visibles) |

> Los índices a mano son fáciles de equivocar. Para una jam sirve. Si necesitas un sistema con ramificaciones grandes, mira **Yarn Spinner** o **Ink**.

### 7.4 Eventos del diálogo

**`Dialogue/DialogueEvents.cs`**

```csharp
namespace Framework.Dialogue
{
    // Alguien (un NPC) pide iniciar un diálogo
    public readonly struct DialogueRequested
    {
        public readonly DialogueData Data;
        public DialogueRequested(DialogueData data) => Data = data;
    }

    public readonly struct DialogueStarted { }

    public readonly struct DialogueLineShown
    {
        public readonly string Speaker;
        public readonly string Text;
        public readonly string[] Choices;   // vacío si no hay opciones

        public DialogueLineShown(string speaker, string text, string[] choices)
        {
            Speaker = speaker;
            Text = text;
            Choices = choices;
        }
    }

    public readonly struct DialogueEnded { }

    // La UI avisa al runner
    public readonly struct DialogueAdvanceRequested { }

    public readonly struct DialogueChoiceSelected
    {
        public readonly int Index;
        public DialogueChoiceSelected(int index) => Index = index;
    }
}
```

**El flujo completo, sin referencias directas:**

```
NPC.Interact ──► DialogueRequested ──► DialogueRunner
DialogueRunner ──► DialogueStarted / DialogueLineShown / DialogueEnded ──► DialogueUI
DialogueUI (botones) ──► DialogueAdvanceRequested / DialogueChoiceSelected ──► DialogueRunner
```

### 7.5 `DialogueRunner`

**`Dialogue/DialogueRunner.cs`**

```csharp
using System.Linq;
using Framework.Core;
using Framework.Inputs;
using UnityEngine;

namespace Framework.Dialogue
{
    public class DialogueRunner : MonoBehaviour
    {
        [SerializeField] InputReader input;

        DialogueData data;
        int index;

        public bool IsRunning { get; private set; }

        void OnEnable()
        {
            EventBus.Subscribe<DialogueRequested>(OnRequested);
            EventBus.Subscribe<DialogueAdvanceRequested>(OnAdvance);
            EventBus.Subscribe<DialogueChoiceSelected>(OnChoice);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<DialogueRequested>(OnRequested);
            EventBus.Unsubscribe<DialogueAdvanceRequested>(OnAdvance);
            EventBus.Unsubscribe<DialogueChoiceSelected>(OnChoice);
        }

        void OnRequested(DialogueRequested e) => StartDialogue(e.Data);

        void OnAdvance(DialogueAdvanceRequested _)
        {
            if (!IsRunning) return;
            var node = data.nodes[index];
            if (node.choices.Count > 0) return;   // con opciones, hay que elegir
            Go(node.next);
        }

        void OnChoice(DialogueChoiceSelected e)
        {
            if (!IsRunning) return;
            var node = data.nodes[index];
            if (e.Index < 0 || e.Index >= node.choices.Count) return;
            Go(node.choices[e.Index].next);
        }

        void StartDialogue(DialogueData d)
        {
            if (IsRunning || d == null || d.nodes.Count == 0) return;

            data = d;
            IsRunning = true;
            input.DisableGameplay();   // congela movimiento y libera el cursor
            EventBus.Publish(new DialogueStarted());
            Show(0);
        }

        void Go(int next)
        {
            if (next < 0 || next >= data.nodes.Count) End();
            else Show(next);
        }

        void Show(int i)
        {
            index = i;
            var node = data.nodes[i];
            string[] choices = node.choices.Select(c => c.text).ToArray();
            EventBus.Publish(new DialogueLineShown(node.speaker, node.text, choices));
        }

        void End()
        {
            IsRunning = false;
            input.EnableGameplay();
            EventBus.Publish(new DialogueEnded());
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `using System.Linq;` | Añade métodos para trabajar con colecciones (`Select`, `ToArray`, `Where`...) |
| `node.choices.Select(c => c.text).ToArray()` | "De cada opción toma su texto" y conviértelo a un array de strings |
| `DialogueAdvanceRequested _` | El `_` es un nombre de parámetro que indica "no lo uso" |
| `input.DisableGameplay()` | Congela el movimiento y, gracias a `GameplayInputChanged`, el `CursorStateSwitcher` libera el cursor automáticamente |

### 7.6 La UI: `DialogueUI`

**`Dialogue/DialogueUI.cs`**

```csharp
using System.Collections;
using System.Collections.Generic;
using Framework.Core;
using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Dialogue
{
    [RequireComponent(typeof(CanvasGroup))]
    public class DialogueUI : MonoBehaviour
    {
        [SerializeField] TMP_Text speakerLabel;
        [SerializeField] TMP_Text bodyLabel;
        [SerializeField] Button continueButton;
        [SerializeField] Transform choicesContainer;
        [SerializeField] Button choiceButtonPrefab;
        [SerializeField] float secondsPerCharacter = 0.02f;

        CanvasGroup group;
        Coroutine typing;
        readonly List<Button> choiceButtons = new();

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
            continueButton.onClick.AddListener(OnContinueClicked);
        }

        void OnEnable()
        {
            EventBus.Subscribe<DialogueStarted>(OnStarted);
            EventBus.Subscribe<DialogueLineShown>(OnLine);
            EventBus.Subscribe<DialogueEnded>(OnEnded);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<DialogueStarted>(OnStarted);
            EventBus.Unsubscribe<DialogueLineShown>(OnLine);
            EventBus.Unsubscribe<DialogueEnded>(OnEnded);
        }

        void OnStarted(DialogueStarted _) => SetVisible(true);
        void OnEnded(DialogueEnded _) => SetVisible(false);

        void OnLine(DialogueLineShown e)
        {
            speakerLabel.text = e.Speaker;
            ClearChoices();

            if (typing != null) StopCoroutine(typing);
            typing = StartCoroutine(Typewriter(e.Text, e.Choices));
        }

        IEnumerator Typewriter(string text, string[] choices)
        {
            continueButton.gameObject.SetActive(false);

            bodyLabel.text = text;
            bodyLabel.ForceMeshUpdate();
            int total = bodyLabel.textInfo.characterCount;

            for (int i = 0; i <= total; i++)
            {
                bodyLabel.maxVisibleCharacters = i;
                yield return new WaitForSecondsRealtime(secondsPerCharacter);
            }

            typing = null;
            ShowOptions(choices);
        }

        void ShowOptions(string[] choices)
        {
            if (choices.Length == 0)
            {
                continueButton.gameObject.SetActive(true);
                EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
                return;
            }

            for (int i = 0; i < choices.Length; i++)
            {
                int captured = i;   // copia local para el clic
                Button b = Instantiate(choiceButtonPrefab, choicesContainer);
                b.GetComponentInChildren<TMP_Text>().text = choices[i];
                b.onClick.AddListener(() => EventBus.Publish(new DialogueChoiceSelected(captured)));
                choiceButtons.Add(b);
            }
            EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
        }

        void OnContinueClicked()
        {
            EventBus.Publish(new DialogueAdvanceRequested());
        }

        void ClearChoices()
        {
            foreach (var b in choiceButtons) Destroy(b.gameObject);
            choiceButtons.Clear();
        }

        void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| **Corrutina** (`IEnumerator` + `yield return`) | Una función que se puede "pausar" y continuar más tarde. Se lanza con `StartCoroutine(...)` y se corta con `StopCoroutine` |
| `WaitForSecondsRealtime(s)` | Espera `s` segundos reales, ignorando `timeScale` |
| `maxVisibleCharacters` | Propiedad de TMP: cuántos caracteres se muestran. Subirla de 0 al total da el efecto máquina de escribir |
| `ForceMeshUpdate()` + `textInfo.characterCount` | Obliga a TMP a calcular el texto para conocer cuántos caracteres visibles tiene (no cuenta las etiquetas rich text) |
| `int captured = i;` | **Importante:** sin esta copia, todos los botones usarían el último valor de `i`. Cada lambda "captura" su propia copia |
| `() => EventBus.Publish(...)` | Lambda sin parámetros: la función que se ejecuta al hacer clic |
| `GetComponentInChildren<T>()` | Busca el componente en este objeto o en sus hijos |

Esta UI no usa el `ScreenManager` a propósito: el diálogo es una capa que aparece **encima** del juego sin cambiar el estado del flujo.

**Montar la UI:**

```
DialoguePanel              (CanvasGroup + DialogueUI)
 ├─ SpeakerLabel           (TMP)
 ├─ BodyLabel              (TMP, con espacio suficiente)
 ├─ ContinueButton         (Button con texto "Continuar")
 └─ Choices                (vacío con Vertical Layout Group)
Prefab ChoiceButton        (Button con un TMP hijo)
```

Arrastra todos los campos en `DialogueUI`.

### 7.7 El NPC

**`Dialogue/NpcDialogue.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Dialogue
{
    public class NpcDialogue : MonoBehaviour, IInteractable
    {
        [SerializeField] DialogueData dialogue;
        [SerializeField] string prompt = "Hablar";

        public string Prompt => prompt;

        public void Interact(GameObject who)
            => EventBus.Publish(new DialogueRequested(dialogue));
    }
}
```

### 7.8 Prueba: `Dialogue_Demo`

1. Crea un `DialogueData` con 3 nodos como el ejemplo del apartado 7.3 (nodo 0 con 2 opciones; nodos 1 y 2 con `next = -1`).
2. Un cubo `Guardia` con **Collider** y `NpcDialogue` (arrastra el diálogo).
3. En el Player: `Interactor` (arrastra el `InputReader`).
4. En la escena: un objeto con `DialogueRunner` (arrastra el `InputReader`), el panel `DialogueUI`, el `InteractPromptWidget`, y el `CursorStateSwitcher`.
5. Play: acércate al guardia → aparece "\[E\] Hablar". Pulsa **E**.
6. El juego deja de moverte, el cursor aparece, el texto se escribe letra a letra y aparecen las dos opciones.
7. Elige una → sigue al nodo 1 o 2 → **Continuar** → se cierra y recuperas el control.

### 7.9 Errores comunes

| Síntoma | Causa |
| --- | --- |
| No aparece el prompt "\[E\]" | Falta `Interactor` en el Player, el collider del NPC está fuera del radio, o no hay `InteractPromptWidget` |
| Pulso E y no pasa nada | Falta `DialogueRunner` en la escena, o `DialogueData` sin nodos |
| El diálogo no avanza con teclado | No hay botón seleccionado; verifica que existe un `EventSystem` y que el botón está activo |
| Todas las opciones llevan al mismo nodo | Falta `int captured = i;` en el bucle |
| Después del diálogo no puedo moverme | El `DialogueEnded` nunca se publicó (índice `next` fuera de rango) o `GameFlow` dejó el input desactivado |
| El cursor no aparece en el diálogo | Falta `CursorStateSwitcher` en la escena |
| Texto con etiquetas `<b>` se rompe | Es correcto: usa `characterCount` (como en el código), no `text.Length` |

### 7.10 Checkpoint

- [ ] Un pickup se recoge con **E** y aparece en el inventario.
- [ ] Un NPC abre un diálogo con opciones y el juego se bloquea y desbloquea correctamente.
- [ ] Ni el NPC, ni el runner, ni la UI se referencian entre sí directamente: solo hablan por eventos.

---

## Módulo 8: Guardado

**Objetivo:** guardar y cargar partidas en JSON, con slots, **sin que el `SaveManager` conozca a ningún módulo**. Cada sistema (inventario, posición, flags) se describe a sí mismo con la interfaz `ISaveable`.

**Por qué va al final:** necesitas saber qué cosas tiene tu juego para saber qué guardar.

### 8.1 Estructura

```
_Framework/Core/
  ISaveable.cs
  SaveRegistry.cs
  Flags/GameFlags.cs

_Framework/Save/
  Framework.Save.asmdef    (refs: Framework.Core; namespace: Framework.Save)
  SaveManager.cs
  TransformSaver.cs
  SceneSaveLoader.cs
  SaveSlotButtons.cs

_Framework/Inventory/
  ItemDatabase.cs          (nuevo)
  InventoryHolder.cs       (se modifica para implementar ISaveable)
```

### 8.2 El contrato (en Core)

**`Core/ISaveable.cs`**

```csharp
namespace Framework.Core
{
    public interface ISaveable
    {
        string SaveId { get; }          // identificador único: "player.inventory"
        string Capture();               // devuelve el estado como texto (JSON)
        void Restore(string json);      // recibe ese texto y se restaura
    }
}
```

**`Core/SaveRegistry.cs`**: la lista de todos los objetos guardables que existen ahora mismo. Cada `ISaveable` se registra solo; el `SaveManager` solo lee la lista.

```csharp
using System.Collections.Generic;

namespace Framework.Core
{
    public static class SaveRegistry
    {
        static readonly List<ISaveable> items = new();

        public static IReadOnlyList<ISaveable> Items => items;

        public static void Register(ISaveable saveable)
        {
            if (!items.Contains(saveable)) items.Add(saveable);
        }

        public static void Unregister(ISaveable saveable) => items.Remove(saveable);

        [UnityEngine.RuntimeInitializeOnLoadMethod(
            UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => items.Clear();
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `IReadOnlyList<T>` | Una lista que se puede leer pero no modificar desde fuera |
| `items.Contains(x)` | ¿Ya está `x` en la lista? Evita registrarlo dos veces |

### 8.3 Flags del juego (en Core)

Los **flags** son marcas del tipo "hablé con el guardia", "abrí la puerta roja". Los diálogos y puertas los usarán.

**`Core/Flags/GameFlags.cs`**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Core
{
    public class GameFlags : MonoBehaviour, ISaveable
    {
        [Serializable]
        class SaveData { public List<string> flags = new(); }

        public static GameFlags Instance { get; private set; }

        readonly HashSet<string> flags = new();

        public string SaveId => "game.flags";

        void Awake() => Instance = this;

        void OnEnable()  => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool Has(string flag) => flags.Contains(flag);
        public void Set(string flag) => flags.Add(flag);
        public void Unset(string flag) => flags.Remove(flag);

        public string Capture()
            => JsonUtility.ToJson(new SaveData { flags = new List<string>(flags) });

        public void Restore(string json)
        {
            flags.Clear();
            var data = JsonUtility.FromJson<SaveData>(json);
            foreach (var f in data.flags) flags.Add(f);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `HashSet<string>` | Un conjunto sin repetidos. `Contains` es muy rápido |
| `static ... Instance` | Acceso global a la única instancia (patrón *singleton*). Úsalo con moderación; aquí es práctico |
| `JsonUtility.ToJson(obj)` / `FromJson<T>(json)` | Convierten un objeto a texto JSON y viceversa. **Limitaciones:** no serializa diccionarios, ni listas en la raíz, y solo campos públicos o `[SerializeField]` |

Úsalo así desde cualquier lado: `GameFlags.Instance.Set("hablo_con_guardia");` y `GameFlags.Instance.Has("hablo_con_guardia")`.

### 8.4 El `SaveManager`

**`Save/SaveManager.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Framework.Core;
using UnityEngine;

namespace Framework.Save
{
    [Serializable]
    class SaveEntry
    {
        public string id;
        public string json;
    }

    [Serializable]
    class SaveFile
    {
        public int version = 1;
        public string savedAtUtc;
        public List<SaveEntry> entries = new();
    }

    public static class SaveManager
    {
        static string PathFor(int slot)
            => Path.Combine(Application.persistentDataPath, $"slot_{slot}.json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

        public static void Save(int slot)
        {
            try
            {
                var file = new SaveFile { savedAtUtc = DateTime.UtcNow.ToString("o") };

                foreach (var saveable in SaveRegistry.Items)
                    file.entries.Add(new SaveEntry { id = saveable.SaveId, json = saveable.Capture() });

                string path = PathFor(slot);
                string temp = path + ".tmp";

                // Escribimos a un temporal y luego lo movemos: si el juego se cierra
                // a mitad de la escritura, el guardado anterior no se corrompe
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);

                EventBus.Publish(new GameSaved(slot));
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveManager: error al guardar el slot {slot}: {e.Message}");
            }
        }

        public static bool Load(int slot)
        {
            if (!Exists(slot)) return false;

            try
            {
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(PathFor(slot)));
                var map = file.entries.ToDictionary(e => e.id, e => e.json);

                // ToArray: copiamos la lista porque restaurar podría modificar el registro
                foreach (var saveable in SaveRegistry.Items.ToArray())
                    if (map.TryGetValue(saveable.SaveId, out var json))
                        saveable.Restore(json);

                EventBus.Publish(new GameLoaded(slot));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveManager: error al cargar el slot {slot}: {e.Message}");
                return false;
            }
        }

        public static void Delete(int slot)
        {
            if (Exists(slot)) File.Delete(PathFor(slot));
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Application.persistentDataPath` | Carpeta donde Unity permite guardar datos del jugador, distinta en cada plataforma (en Windows: `AppData/LocalLow/<Empresa>/<Producto>`) |
| `Path.Combine(a, b)` | Une rutas con el separador correcto |
| `File.WriteAllText / ReadAllText / Exists / Delete / Move` | Operaciones básicas de archivos (`System.IO`) |
| `DateTime.UtcNow.ToString("o")` | Fecha y hora UTC en formato estándar ISO |
| `try { } catch (Exception e) { }` | Intenta ejecutar el bloque; si algo falla, en vez de romper el juego va al `catch` |
| `ToDictionary(e => e.id, e => e.json)` | Convierte la lista en un diccionario id → json (LINQ) |
| `version = 1` | Un número de versión del formato. Si cambias la estructura en el futuro, sabrás migrar |

**Cómo se conecta todo:** el `SaveManager` solo conoce `ISaveable`. No sabe que existe el inventario.

### 8.5 Guardar la posición del jugador

**`Save/TransformSaver.cs`**

```csharp
using System;
using Framework.Core;
using UnityEngine;

namespace Framework.Save
{
    public class TransformSaver : MonoBehaviour, ISaveable
    {
        [SerializeField] string saveId = "player.transform";

        [Serializable]
        struct SaveData
        {
            public Vector3 position;
            public float yaw;
        }

        public string SaveId => saveId;

        void OnEnable()  => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        public string Capture()
            => JsonUtility.ToJson(new SaveData
            {
                position = transform.position,
                yaw = transform.eulerAngles.y
            });

        public void Restore(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);

            // El CharacterController pisa los cambios de posición si está activo
            var controller = GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;

            transform.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.yaw, 0f));

            if (controller != null) controller.enabled = wasEnabled;

            if (TryGetComponent(out Rigidbody rb)) rb.linearVelocity = Vector3.zero;
            if (TryGetComponent(out Rigidbody2D rb2d)) rb2d.linearVelocity = Vector2.zero;
        }
    }
}
```

> **Trampa conocida:** con un `CharacterController` activo, asignar `transform.position` no funciona (el controlador lo revierte). Por eso lo desactivamos un instante.

Añade `TransformSaver` al Player.

### 8.6 Guardar el inventario

**`Inventory/ItemDatabase.cs`**: para pasar del `id` guardado al asset `ItemData`.

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Inventory
{
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Framework/Inventory/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] List<ItemData> items = new();

        Dictionary<string, ItemData> lookup;

        void OnEnable() => lookup = null;

        public ItemData Get(string id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, ItemData>();
                foreach (var item in items)
                    if (item != null) lookup[item.Id] = item;
            }
            return lookup.TryGetValue(id, out var found) ? found : null;
        }
    }
}
```

Crea el asset (*Create → Framework → Inventory → Item Database*) y **arrastra todos tus `ItemData`** a su lista.

**Modifica `InventoryHolder.cs`**: añade `ISaveable`, el campo de la base de datos y estos métodos. Las partes nuevas están marcadas.

```csharp
using System;                       // NUEVO
using Framework.Core;
using UnityEngine;

namespace Framework.Inventory
{
    public class InventoryHolder : MonoBehaviour, ISaveable    // NUEVO: ISaveable
    {
        [SerializeField, Min(1)] int capacity = 12;
        [SerializeField] bool listenToUIRequests = true;

        [Header("Guardado")]                                    // NUEVO
        [SerializeField] ItemDatabase database;
        [SerializeField] string saveId = "player.inventory";

        [Header("Pruebas")]
        [SerializeField] ItemData testItem;

        [Serializable]                                          // NUEVO
        class SaveData
        {
            public string[] ids;
            public int[] amounts;
        }

        public Inventory Inventory { get; private set; }
        public string SaveId => saveId;                         // NUEVO

        void Awake()
        {
            Inventory = new Inventory(capacity);
            Inventory.Changed += OnInventoryChanged;
        }

        void OnDestroy() => Inventory.Changed -= OnInventoryChanged;

        void OnEnable()
        {
            SaveRegistry.Register(this);                        // NUEVO
            if (listenToUIRequests) EventBus.Subscribe<UseItemRequested>(OnUseRequested);
        }

        void OnDisable()
        {
            SaveRegistry.Unregister(this);                      // NUEVO
            if (listenToUIRequests) EventBus.Unsubscribe<UseItemRequested>(OnUseRequested);
        }

        void Start() => Inventory.NotifyChanged();

        void OnInventoryChanged() => EventBus.Publish(new InventoryChanged(Inventory));

        void OnUseRequested(UseItemRequested e)
        {
            if (e.Slot >= 0 && e.Slot < Inventory.Capacity)
                Inventory.Use(e.Slot, gameObject);
        }

        // ----- NUEVO: ISaveable -----
        public string Capture()
        {
            var data = new SaveData
            {
                ids = new string[Inventory.Capacity],
                amounts = new int[Inventory.Capacity]
            };

            for (int i = 0; i < Inventory.Capacity; i++)
            {
                var stack = Inventory.Get(i);
                data.ids[i] = stack.IsEmpty ? "" : stack.Item.Id;
                data.amounts[i] = stack.IsEmpty ? 0 : stack.Amount;
            }
            return JsonUtility.ToJson(data);
        }

        public void Restore(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);

            for (int i = 0; i < Inventory.Capacity; i++)
            {
                ItemData item = null;
                if (i < data.ids.Length && !string.IsNullOrEmpty(data.ids[i]))
                    item = database.Get(data.ids[i]);

                Inventory.Set(i, item, item != null ? data.amounts[i] : 0);
            }
            Inventory.NotifyChanged();
        }

        [ContextMenu("Test: añadir 3 del objeto de prueba")]
        void TestAdd()
        {
            if (testItem == null) return;
            int leftover = Inventory.Add(testItem, 3);
            Debug.Log(leftover == 0 ? "Entró todo" : $"No cupieron {leftover}");
        }
    }
}
```

Arrastra el `ItemDatabase` al campo **Database** del `InventoryHolder`.

### 8.7 Cargar al cambiar de escena

Cuando "Continuar" carga una escena nueva, los `ISaveable` de esa escena aún no existen. Hay que cargar **después** de que la escena exista.

**`Save/SceneSaveLoader.cs`**

```csharp
using UnityEngine.SceneManagement;

namespace Framework.Save
{
    public static class SceneSaveLoader
    {
        public static void LoadSlotInScene(int slot, string sceneName)
        {
            void OnLoaded(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= OnLoaded;
                SaveManager.Load(slot);
            }

            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.LoadScene(sceneName);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `SceneManager.LoadScene(nombre)` | Carga una escena (debe estar en *File → Build Profiles → Scene List*) |
| `SceneManager.sceneLoaded` | Evento que Unity dispara cuando termina de cargar una escena. Corre después de `Awake`/`OnEnable` y antes de `Start` |
| Función local `void OnLoaded(...)` | Una función declarada dentro de otra. Se desuscribe a sí misma para ejecutarse solo una vez |

### 8.8 Botones para probar y usar

**`Save/SaveSlotButtons.cs`**: métodos públicos para enlazar a botones en el Inspector.

```csharp
using UnityEngine;

namespace Framework.Save
{
    public class SaveSlotButtons : MonoBehaviour
    {
        public void SaveSlot(int slot)   => SaveManager.Save(slot);
        public void LoadSlot(int slot)   => SaveManager.Load(slot);
        public void DeleteSlot(int slot) => SaveManager.Delete(slot);

        [ContextMenu("Test: guardar slot 0")] void TestSave() => SaveManager.Save(0);
        [ContextMenu("Test: cargar slot 0")]  void TestLoad() => Debug.Log(SaveManager.Load(0) ? "Cargado" : "No existe");
        [ContextMenu("Test: borrar slot 0")]  void TestDelete() => SaveManager.Delete(0);
    }
}
```

En un botón de UI, el *On Click* admite **un parámetro**: arrastra el objeto, elige `SaveSlotButtons → SaveSlot (int)` y escribe el número de slot.

### 8.9 Prueba: `Save_Demo`

1. Escena con: Player (con `TransformSaver`, `InventoryHolder` con su `ItemDatabase`), `GameFlags` en un objeto, y un objeto con `SaveSlotButtons`.
2. Play. Muévete a un sitio reconocible, añade objetos al inventario (*Test: añadir 3*), y haz `GameFlags.Instance.Set("prueba")` desde un script o consola.
3. Clic derecho en `SaveSlotButtons` → **Test: guardar slot 0**.
4. Muévete a otro sitio y vacía/añade objetos.
5. **Test: cargar slot 0**: vuelves a la posición guardada y el inventario recupera su estado.
6. **Dónde está el archivo:** imprime `Application.persistentDataPath` con un `Debug.Log(Application.persistentDataPath)` o búscalo a mano (Windows: `%USERPROFILE%\AppData\LocalLow\<Empresa>\<Producto>`). Ábrelo con un editor de texto: verás el JSON.

### 8.10 Errores comunes

| Síntoma | Causa |
| --- | --- |
| Al cargar, el jugador no se mueve | Falta desactivar el `CharacterController` (ya lo hace el código), o se carga antes de que exista el Player |
| El inventario carga vacío o con ítems nulos | El `ItemDatabase` no tiene todos los `ItemData`, o cambiaste un `id` después de guardar |
| `Restore` no se llama | El `SaveId` cambió entre guardado y carga, o el objeto no estaba registrado (desactivado) |
| `JsonUtility` ignora un campo | El campo es privado sin `[SerializeField]`, es un `Dictionary`, o el tipo no tiene `[Serializable]` |
| Dos objetos con el mismo `SaveId` | Se pisan: usa ids únicos (`"enemy.guard1"`, `"door.red"`) |
| En **WebGL** (itch.io) no persiste | Los archivos del navegador son asíncronos; para jams en web usa `PlayerPrefs.SetString(key, json)` + `PlayerPrefs.Save()` dentro de `SaveManager` en vez de archivos |

### 8.11 Checkpoint

- [ ] Guardas y cargas posición, inventario y flags.
- [ ] El `SaveManager` no tiene ni un `using` de Inventory ni de Movement.
- [ ] Abres el JSON y entiendes qué contiene.

---

## Módulo 9: Integración y checklist de jam

### 9.1 Escena de juego completa

```
Bootstrap                     (vacío, agrupa los gestores)
 ├─ GameFlow                  (InputReader)
 ├─ GameFlags
 ├─ DialogueRunner            (InputReader)
 ├─ CursorStateSwitcher
 └─ CameraRig                 (CameraRigSwitcher)
Main Camera                   (CinemachineBrain)
CM_FirstPerson / CM_ThirdPerson / CM_Follow2D
Player                        (movimiento + Health + InventoryHolder + Interactor + TransformSaver)
Canvas                        (HUD, Screens, DialoguePanel, InventoryPanel)
EventSystem
UIRoot                        (ScreenManager + UIFlowController)
```

### 9.2 Orden de arranque y trampas del ciclo de vida

| Etapa | Qué corre | Úsala para |
| --- | --- | --- |
| `Awake` | Al crearse cada objeto | Crear tus propios datos, `GetComponent` |
| `OnEnable` | Al activarse | **Suscribirte** a eventos |
| `Start` | Antes del primer frame (tras todos los Awake) | Publicar el **estado inicial** |
| `Update` | Cada frame | Lógica de frame, lectura de input |
| `FixedUpdate` | Paso fijo de física | Todo lo que toque `Rigidbody` |
| `LateUpdate` | Tras todos los `Update` | Cámaras |
| `OnDisable` | Al desactivarse | **Desuscribirte** |
| `OnDestroy` | Al destruirse | Limpiar |

**Regla:** nunca publiques eventos en `Awake` ni `OnEnable`: quizá nadie se haya suscrito aún. Hazlo en `Start`.

### 9.3 Plan para la jam (copia y pega)

1. **Antes de la jam:** crea un proyecto "plantilla" con `_Framework` y una escena por módulo funcionando. Exporta esa plantilla.
2. **Hora 0:** copia la plantilla. Decide 2D o 3D. Define el `MovementConfig` y ajusta `jumpHeight`, `moveSpeed`.
3. **Horas 1 a 4:** jugador y cámara en el modo que toque. Todo el contenido propio en `_Game/`.
4. **Resto:** diseña con ScriptableObjects (ítems, diálogos, configs) para ajustar sin recompilar.
5. **Últimas 4 horas:** UI, menú, pausa, game over. Guardado solo si el diseño lo pide.
6. **No hagas durante la jam:** cambiar la arquitectura, añadir módulos nuevos desde cero ni refactorizar el framework. Si algo falta, parchéalo en `_Game/` y arréglalo en el framework **después**.

### 9.4 Llevar el framework a otro proyecto

**Opción rápida:** copia la carpeta `Assets/_Framework` al otro proyecto (con sus `.meta`). Instala los mismos paquetes (Input System, Cinemachine, UI).

**Opción limpia (paquete UPM local):**

1. Crea `MiProyecto/Packages/com.tunombre.framework/`.
2. Mueve ahí tus carpetas de módulos.
3. Añade un `package.json`:

```json
{
  "name": "com.tunombre.framework",
  "version": "1.0.0",
  "displayName": "Mi Framework",
  "unity": "6000.3",
  "dependencies": {
    "com.unity.inputsystem": "1.14.0",
    "com.unity.cinemachine": "3.1.0",
    "com.unity.ugui": "2.0.0"
  }
}
```

4. En el otro proyecto: *Package Manager → + → Add package from disk* y elige ese `package.json`.

> Ajusta las versiones de `dependencies` a las que tengas instaladas (míralas en el Package Manager).

---

## Anexo A: Errores globales más frecuentes

| Error / síntoma | Qué mirar |
| --- | --- |
| `The type or namespace name 'X' could not be found` | Falta `using`, o falta la referencia en el `.asmdef` (paquete o módulo) |
| `Assembly has reference to non-existent assembly` | Borraste un `.asmdef` al que otro hacía referencia. Quita esa referencia |
| `Cyclic dependencies detected` | `A` referencia a `B` y `B` a `A`. Saca la interfaz común a Core |
| `NullReferenceException` | Casi siempre un campo del Inspector sin arrastrar. Mira qué línea marca y qué variable es `null` |
| `MissingReferenceException` | Un objeto se destruyó pero algo sigue usándolo. Falta una desuscripción en `OnDisable` |
| `The script class can't be found` / no se puede añadir | Nombre de archivo distinto al de la clase, o el script tiene errores de compilación |
| Un evento no llega | ¿Suscrito en `OnEnable`? ¿El objeto está activo? ¿Publicaste antes de que se suscribieran? ¿Mismo tipo de evento? |
| Cosas "fantasma" al repetir Play | Domain Reload desactivado y un `static` sin `Reset()` |
| Todo funciona en el Editor pero no en el build | Escenas sin añadir a Build Profiles, rutas de archivos, o código dentro de `#if UNITY_EDITOR` |

## Anexo B: Glosario rápido de funciones y conceptos de Unity usados

| Elemento | Qué es |
| --- | --- |
| `MonoBehaviour` | Clase base de los scripts que se arrastran a GameObjects |
| `ScriptableObject` | Clase base de assets de datos |
| `GameObject` / `Transform` | El objeto de la escena / su posición, rotación y escala |
| `GetComponent<T>()` / `TryGetComponent(out T)` | Busca un componente en el mismo objeto (el segundo sin error si no existe) |
| `Instantiate(prefab)` / `Destroy(obj)` | Crear / destruir objetos en ejecución |
| `[SerializeField]` / `[Header]` / `[Range]` / `[Min]` / `[TextArea]` / `[ContextMenu]` | Atributos que cambian cómo se ve y se usa un campo o método en el Inspector |
| `[RequireComponent(typeof(X))]` | Exige y añade automáticamente un componente |
| `Time.deltaTime` / `unscaledDeltaTime` / `fixedDeltaTime` | Tiempo del frame / sin escala / paso de física |
| `Time.timeScale` | Velocidad del tiempo del juego (0 = pausa) |
| `Mathf.Clamp / Min / Max / Abs / Sqrt / MoveTowards / DeltaAngle` | Utilidades matemáticas |
| `Vector3.MoveTowards / ClampMagnitude / ProjectOnPlane / Angle / Distance` | Utilidades de vectores |
| `Quaternion.Euler / LookRotation / RotateTowards` | Crear y girar rotaciones |
| `Physics.SphereCast / OverlapSphereNonAlloc / Raycast` | Consultas de física 3D |
| `Physics2D.OverlapBox` | Consulta de física 2D |
| `Rigidbody.linearVelocity` / `Rigidbody2D.linearVelocity` | Velocidad (Unity 6; antes `velocity`) |
| `CharacterController.Move` | Mover un personaje con colisiones sin física |
| `Coroutine` / `yield return` / `WaitForSecondsRealtime` | Código que se ejecuta repartido en el tiempo |
| `Canvas` / `CanvasGroup` / `EventSystem` | Raíz de la UI / control de visibilidad e interacción / procesador de eventos de UI |
| `TMP_Text` | Texto de TextMeshPro (UI o 3D) |
| `JsonUtility` | Serialización a JSON de Unity |
| `Application.persistentDataPath` | Carpeta de datos de usuario |
| `SceneManager.LoadScene / sceneLoaded` | Cargar escenas / evento de escena cargada |
| `Cinemachine: CinemachineBrain / CinemachineCamera / Priority` | Sistema de cámaras: el cerebro elige la cámara virtual con mayor prioridad |
| `delegate / Action / Func / event / lambda` | Variables que guardan funciones, y la sintaxis para escribirlas |
| `interface` | Contrato de métodos y propiedades que una clase promete implementar |
| `generic <T>` y `where T : ...` | Código reutilizable para varios tipos, con restricciones |

## Anexo C: Orden de estudio sugerido

| Sesión | Qué hacer |
| --- | --- |
| 1 | Secciones 0, 1 y 2 (preparación y fundamentos) |
| 2 | Módulo 1 (Core + Input) |
| 3 | Módulo 2 (Máquina de estados) |
| 4 y 5 | Módulo 3 (movimiento 3D, luego cámaras) |
| 6 | Módulo 4 (2D) |
| 7 | Módulo 5 (UI/HUD) |
| 8 | Módulo 6 (Inventario) |
| 9 | Módulo 7 (Interacción + Diálogo) |
| 10 | Módulo 8 (Guardado) |
| 11 | Módulo 9 (integración): una escena con todo funcionando junto |

**Regla de oro final:** cuando algo falle, no lo adivines. Lee el error de la consola, ubica el archivo y la línea, y comprueba qué referencia o suscripción falta. El 90 % de los problemas de este framework son: una referencia sin arrastrar en el Inspector, una referencia faltante en un `.asmdef`, o una suscripción sin su desuscripción.