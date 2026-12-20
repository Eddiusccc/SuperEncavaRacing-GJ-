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
