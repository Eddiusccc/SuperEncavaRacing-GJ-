# Ampliación del Módulo 7: objetos interactuables y escena de pruebas

Este documento amplía el Módulo 7 con **cuatro objetos interactuables nuevos** (puerta con llave, cofre, interruptor y estación de curación), **mejoras al `Interactor`** y su entorno, y el **montaje completo** para probarlo todo en la escena de integración (Módulo 9). Parte de que ya tienes montados la UI (Módulo 5) y el diálogo básico (Módulo 7). La puerta con llave, el cofre y los pickups necesitan además el Inventario (Módulo 6): montálo antes.

## 1. Qué añade

| Pieza | Qué prueba | Archivo |
| --- | --- | --- |
| `Interactor` mejorado | Detección fiable y prompt que se actualiza | `_Framework/Interaction/Interactor.cs` |
| `Door` | Llave en el inventario, abrir y cerrar | `_Game/Interactables/Door.cs` |
| `Chest` | Añadir objetos al inventario y manejar sobrantes | `_Game/Interactables/Chest.cs` |
| `InteractableEvent` | Palanca o botón que activa cosas desde el Inspector, sin código | `_Game/Interactables/InteractableEvent.cs` |
| `HealStation` | `IHealable` y prompt dinámico (usos restantes) | `_Game/Interactables/HealStation.cs` |
| `ItemPickup` y `NpcDialogue` | Ya existen (Módulos 6 y 7) | — |

## 2. Mejoras al `Interactor` y al flujo

### 2.1 Problemas detectados

| Problema | Efecto | Solución |
| --- | --- | --- |
| El buffer `hits` tiene 8 huecos y la máscara por defecto es `~0` (todas las capas) | El suelo, las rampas, las paredes y el propio Player ocupan los 8 huecos y el interactuable no se detecta, a veces sí y a veces no | Crear la capa `Interactable` y usarla como `mask` del `Interactor` (2.4) |
| `Update` solo republica el prompt cuando cambia el objeto, no cuando cambia su texto | "Abrir puerta" nunca pasa a "Cerrar puerta"; "Curarse (3 usos)" no baja | Comparar también el texto (2.2) |
| El `Interactor` sigue buscando con el gameplay desactivado | El prompt `[E] Hablar` se queda en pantalla durante el diálogo, la pausa y los menús | Si el gameplay está desactivado, limpiar el prompt y salir (2.2) |
| Escape durante un diálogo pausa el juego y, al reanudar, `GameFlow` reactiva el gameplay con el diálogo abierto | Te mueves con el diálogo en pantalla | `GameFlow` ignora la pausa mientras corra un diálogo (2.3) |
| `DialogueUI` se suscribe a los eventos en `OnEnable` | Si el panel está desactivado en el editor, nunca se suscribe y el diálogo no aparece | Dejar `DialoguePanel` activo; se oculta solo con `CanvasGroup` |
| El namespace de Input se escribe distinto entre módulos | Errores de compilación | Usa el mismo (`Framework.Input` o `Framework.Inputs`) en `Interactor`, `DialogueRunner` y `GameFlow` |

### 2.2 `Interactor` actualizado

Añade el campo `currentPrompt` y reemplaza el `Update` del módulo por este:

```csharp
IInteractable current;
string currentPrompt;

void Update()
{
    // Sin gameplay (diálogo, pausa, menú) no hay prompt
    if (!input.GameplayEnabled)
    {
        if (current != null)
        {
            current = null;
            currentPrompt = null;
            EventBus.Publish(new InteractPromptChanged(null));
        }
        return;
    }

    IInteractable best = FindBest();
    string prompt = best != null ? best.Prompt : null;

    // Republica si cambió el objeto O su texto
    if (best == current && prompt == currentPrompt) return;

    current = best;
    currentPrompt = prompt;
    EventBus.Publish(new InteractPromptChanged(prompt));
}
```

| Elemento | Qué hace |
| --- | --- |
| `input.GameplayEnabled` | Propiedad del `InputReader`: `true` si el mapa Gameplay está activo |
| `Prompt` como propiedad calculada | Cada interactuable puede devolver un texto distinto según su estado; al leerlo cada frame, el cambio se detecta solo |
| Prompt `null` o vacío | El `InteractPromptWidget` oculta el texto |

### 2.3 `GameFlow`: ignorar la pausa durante un diálogo

Añade `using Framework.Dialogue;` al inicio de `GameFlow.cs`, un campo y esta comprobación:

```csharp
[SerializeField] DialogueRunner dialogue;   // arrastra el DialogueRunner

void OnPausePressed()
{
    if (dialogue != null && dialogue.IsRunning) return;

    if (current == GameState.Playing || current == GameState.Paused)
        pauseRequested = true;
}
```

`GameFlow` vive en `_Game/` sin asmdef, así que ve `Framework.Dialogue` sin referencias extra. Si lo tienes dentro de un asmdef (por ejemplo el de una demo), añade `Framework.Dialogue` a sus referencias.

### 2.4 Capa y máscara

1. En *Edit → Project Settings → Tags and Layers* crea la capa `Interactable`.
2. En el `Interactor` pon **Mask = solo `Interactable`** y **Radius** entre 2 y 2.5.
3. Regla: el script `IInteractable` y el **collider trigger** van en el **mismo GameObject**, porque el `Interactor` pide el componente al GameObject del collider que encuentra. El collider sólido que bloquea el paso (la hoja de una puerta) va en otro objeto.

## 3. Objetos interactuables nuevos

Van en `_Game/Interactables/`, **sin asmdef**. No pueden ir en `Framework.Interaction` porque `Door` y `Chest` usan el Inventario y ese módulo solo referencia Core e Input: es el mismo motivo por el que `_Game` es "la capa que junta las piezas".

### 3.1 `Door`: puerta con llave opcional

La hoja se mueve en **posición local** respecto al marco. Si `requiredKey` está vacío, la puerta no necesita llave.

```csharp
using Framework.Core;
using Framework.Inventory;
using UnityEngine;

public class Door : MonoBehaviour, IInteractable
{
    [Header("Movimiento")]
    [SerializeField] Transform leaf;                          // hoja que se mueve (hijo con collider sólido)
    [SerializeField] Vector3 openOffset = new(0f, 3f, 0f);    // desplazamiento local al abrir
    [SerializeField] float speed = 4f;

    [Header("Llave (opcional)")]
    [SerializeField] ItemData requiredKey;                    // vacío = sin llave
    [SerializeField] bool consumeKey = false;

    Vector3 closedPosition;
    bool isOpen;
    bool unlocked;

    bool IsLocked => requiredKey != null && !unlocked;

    public string Prompt
    {
        get
        {
            if (isOpen) return "Cerrar puerta";
            if (IsLocked) return $"Abrir puerta (necesita {requiredKey.DisplayName})";
            return "Abrir puerta";
        }
    }

    void Awake() => closedPosition = leaf.localPosition;

    void Update()
    {
        Vector3 target = isOpen ? closedPosition + openOffset : closedPosition;
        leaf.localPosition = Vector3.MoveTowards(
            leaf.localPosition, target, speed * Time.deltaTime);
    }

    public void Interact(GameObject who)
    {
        if (IsLocked)
        {
            if (!who.TryGetComponent(out InventoryHolder holder) || !holder.Inventory.Has(requiredKey))
            {
                Debug.Log($"Door: está cerrada con llave, necesitas {requiredKey.DisplayName}");
                return;
            }
            if (consumeKey) holder.Inventory.Remove(requiredKey, 1);
            unlocked = true;
        }
        Toggle();
    }

    // Público para poder llamarlo desde un interruptor (InteractableEvent)
    public void Toggle() => isOpen = !isOpen;
}
```

### 3.2 `Chest`: cofre que da objetos

```csharp
using Framework.Core;
using Framework.Inventory;
using UnityEngine;

public class Chest : MonoBehaviour, IInteractable
{
    [SerializeField] ItemData item;
    [SerializeField, Min(1)] int amount = 1;
    [SerializeField] string prompt = "Abrir cofre";
    [SerializeField] GameObject closedVisual;
    [SerializeField] GameObject openVisual;

    bool opened;

    // Prompt null = el widget lo oculta
    public string Prompt => opened ? null : prompt;

    void Start() => SetVisuals();

    public void Interact(GameObject who)
    {
        if (opened) return;
        if (!who.TryGetComponent(out InventoryHolder holder)) return;

        int leftover = holder.Inventory.Add(item, amount);
        if (leftover == 0)
        {
            opened = true;
            SetVisuals();
        }
        else amount = leftover;   // lo que no cupo se queda en el cofre
    }

    void SetVisuals()
    {
        if (closedVisual != null) closedVisual.SetActive(!opened);
        if (openVisual != null) openVisual.SetActive(opened);
    }
}
```

### 3.3 `InteractableEvent`: palancas y botones sin código

Cada vez que el jugador interactúa, ejecuta lo que conectes en el Inspector (como el *On Click* de un botón).

```csharp
using Framework.Core;
using UnityEngine;
using UnityEngine.Events;

public class InteractableEvent : MonoBehaviour, IInteractable
{
    [SerializeField] string prompt = "Usar";
    [SerializeField] bool singleUse = false;
    [SerializeField] UnityEvent onInteract;

    bool used;

    public string Prompt => used ? null : prompt;

    public void Interact(GameObject who)
    {
        if (used) return;
        onInteract.Invoke();
        if (singleUse) used = true;
    }
}
```

Ejemplos de uso: *On Interact ()* → **+** → arrastra la puerta → `Door → Toggle()` (palanca que abre sin llave); o arrastra un `Light` y elige `GameObject → SetActive` para encender una luz.

### 3.4 `HealStation`: curación con usos limitados

```csharp
using Framework.Core;
using UnityEngine;

public class HealStation : MonoBehaviour, IInteractable
{
    [SerializeField] int amount = 25;
    [SerializeField] int uses = 3;

    public string Prompt => uses > 0 ? $"Curarse ({uses} usos)" : null;

    public void Interact(GameObject who)
    {
        if (uses <= 0) return;
        if (who.TryGetComponent(out IHealable target))
        {
            target.Heal(amount);
            uses--;
        }
    }
}
```

Cura a través de `IHealable` (Core): no conoce a `Health` ni al jugador, igual que `ConsumableItem`.

### 3.5 Conceptos nuevos

| Concepto | Explicación |
| --- | --- |
| `UnityEvent` | Lista de funciones que se conectan en el Inspector. `Invoke()` las ejecuta todas |
| `public string Prompt => ...` | Propiedad calculada: se evalúa cada vez que se lee, por eso el texto cambia solo con el estado |
| `localPosition` | Posición relativa al padre. La hoja se mueve respecto al marco aunque la puerta esté girada o desplazada en la escena |
| `Vector3.MoveTowards(a, b, paso)` | Acerca `a` a `b` como mucho `paso` por llamada: movimiento a velocidad constante |
| `Is Trigger` | El collider no bloquea el paso; solo sirve para que `OverlapSphere` lo detecte |
| `[Header("...")]` | Título en el Inspector para agrupar campos |

## 4. Montaje en la escena de integración

### 4.1 Assets

1. `ItemData`: **Llave** (Max Stack 1), **Moneda** (Max Stack 99) y un `ConsumableItem` **Poción** (Max Stack 5, Heal Amount 25). Dale un sprite a cada uno (sirven los sprites por defecto de Unity). No olvides el **Display Name**: sale en el prompt de la puerta.
2. `DialogueData` **DialogueGuardia**, con 3 nodos:

| Nodo | Speaker | Texto | Next | Opciones |
| --- | --- | --- | --- | --- |
| 0 | Guardia | ¡Alto! ¿Qué buscas? | — | "Busco la salida" → 1; "Nada, ya me voy" → 2 |
| 1 | Guardia | Sigue el pasillo. La puerta del fondo necesita una llave. | -1 | — |
| 2 | Guardia | Más te vale. | -1 | — |

### 4.2 Player

Añade al Player existente:

- `Interactor`: Input = `InputReader`, **Radius** 2.5, **Mask = Interactable**, **Origin** vacío.
- `InventoryHolder`: Capacity 12, **Listen To UI Requests** marcado (solo el del jugador), Test Item = `Moneda`.

### 4.3 Objetos del mundo

Crea un grupo `InteractionZone` con estos objetos. **Todos** en la capa `Interactable`, con su collider trigger **en el mismo GameObject que el script**.

```
InteractionZone
  Pickup_Llave      Sphere, Is Trigger. ItemPickup: Llave x1
  Pickup_Monedas    Sphere, Is Trigger. ItemPickup: Moneda x5
  Pickup_Pocion     Sphere, Is Trigger. ItemPickup: Pocion x1
  Guardia           Cube con collider. NpcDialogue: DialogueGuardia, prompt "Hablar"
  Chest             Cube. Chest: Pocion x2 (hijos ClosedVisual / OpenVisual)
  Door              BoxCollider Is Trigger 3x3x3 + script Door
    Leaf            Cube escalado (2, 3, 0.3) con collider Sólido, capa Default
  Lever             Cube pequeño, Is Trigger. InteractableEvent: On Interact -> Door.Toggle
  HealStation       Cylinder, Is Trigger. HealStation
```

**Puerta:** colócala en un hueco de unos 2 m de ancho entre dos paredes (cubos). En `Door` arrastra `Leaf` al campo *Leaf*, deja `Open Offset` en (0, 3, 0) y arrastra `Llave` a *Required Key*. El trigger de 3x3x3 es lo bastante grande para interactuar desde ambos lados.

**Distinguirlos:** da a cada cubo un color distinto (llave amarilla, poción roja, palanca verde) para reconocerlos rápido.

### 4.4 UI

**Inventario** (dentro del `HUD`, para que siga activo y reciba eventos):

1. `InventoryPanel` en la esquina inferior derecha, hijo de `HUD`, con el script `InventoryUI`.
2. Hijo `Slots` con **Grid Layout Group**: Cell Size 80x80, Spacing 8, Constraint = Fixed Column Count 4.
3. Prefab `SlotView`: un `Button` con hijos `Icon` (Image) y `Count` (TMP), con el script `InventorySlotView` y sus tres campos arrastrados.
4. En `InventoryUI`: arrastra el prefab y el contenedor `Slots`.

**Diálogo** (hijo directo de `Canvas`, **después de `Screens`** para dibujarse encima, **no** dentro de `Screens`):

```
DialoguePanel        CanvasGroup + DialogueUI (activo en la jerarquía)
  SpeakerLabel       TMP
  BodyLabel          TMP con espacio suficiente
  ContinueButton     Button con texto "Continuar"
  Choices            vacío con Vertical Layout Group
Prefab ChoiceButton  Button con un TMP hijo
```

**Por qué la pantalla de pausa debe ser una ventana centrada:** mientras juegas el cursor está bloqueado (lo hace `CursorStateSwitcher`), así que no puedes hacer clic en los slots. El cursor solo está libre en la pausa, el diálogo y los menús. Para usar una poción se pausa con Escape y se hace clic en el slot. Si `PauseScreen` es un panel a pantalla completa, sus clics tapan los slots; dale un tamaño fijo (por ejemplo 500x350, centrado).

### 4.5 Objetos de escena

- Objeto vacío `Dialogue` con `DialogueRunner` (Input = `InputReader`).
- En `GameFlow`, arrastra `Dialogue` al nuevo campo *Dialogue*.
- Siguen siendo necesarios los que ya tienes: `InteractPromptWidget` en el HUD, `CursorStateSwitcher`, `EventSystem`.

### 4.6 Referencias del Inspector

| Componente | Campo | Valor |
| --- | --- | --- |
| `Interactor` | Input / Mask | `InputReader` / capa `Interactable` |
| `InventoryHolder` (Player) | Listen To UI Requests | Marcado |
| `ItemPickup` | Item / Amount | El `ItemData` correspondiente / cantidad |
| `NpcDialogue` | Dialogue | `DialogueGuardia` |
| `Chest` | Item / Amount | `Pocion` / 2 |
| `Door` | Leaf / Required Key | `Leaf` / `Llave` |
| `InteractableEvent` (palanca) | On Interact | `Door` → `Toggle()` |
| `DialogueRunner` | Input | `InputReader` |
| `GameFlow` | Dialogue | El objeto `Dialogue` |
| `InventoryUI` | Slot Prefab / Container | `SlotView` / `Slots` |
| `DialogueUI` | los 6 campos | Labels, botones, contenedor y prefab |

## 5. Lista de pruebas

| # | Acción | Resultado esperado |
| --- | --- | --- |
| 1 | Entrar en Playing y acercarte a `Pickup_Llave` | Aparece `[E] Recoger Llave` |
| 2 | Pulsar **E** | El objeto desaparece y la llave aparece en un slot; el prompt se oculta |
| 3 | Recoger `Pickup_Monedas` dos veces (duplica el objeto) | Mismo slot con 10 monedas (stack) |
| 4 | Poner el pickup en Amount 120 y Capacity 1 temporalmente | Entran 99 y el pickup se queda en el suelo con 21 |
| 5 | `Health` → *Test: recibir 10 de daño*, Escape, clic en la poción | La vida sube y la cantidad baja; **Reanudar** |
| 6 | Acercarte al Guardia y pulsar **E** | Cursor libre, texto letra a letra, dos opciones, el prompt desaparece |
| 7 | Pulsar Escape durante el diálogo | No pasa nada (no pausa) |
| 8 | Elegir una opción y **Continuar** | Se cierra, recuperas el control, el cursor se bloquea y el prompt reaparece |
| 9 | `Door` sin llave en el inventario | Prompt `Abrir puerta (necesita Llave)`; E no abre y la consola avisa |
| 10 | Con la llave: **E** en la puerta | Se abre; el prompt pasa a `Cerrar puerta`; E la cierra |
| 11 | **E** en la palanca | La puerta cambia de estado sin necesitar llave |
| 12 | **E** en el cofre | La poción entra al inventario; el cofre se ve abierto y su prompt desaparece |
| 13 | Dañarte y usar `HealStation` | Vida +25; el prompt baja `3 usos`, `2 usos`... y desaparece a 0 |
| 14 | Estar entre dos interactuables | Se muestra el prompt del más cercano |
| 15 | Pausar con un prompt visible | El prompt se oculta; al reanudar vuelve |

## 6. Errores comunes nuevos

| Síntoma | Causa |
| --- | --- |
| No aparece el prompt aunque estés cerca | El objeto no está en la capa `Interactable`, la `mask` es otra, o el script y el collider están en GameObjects distintos |
| Se detecta a veces sí y a veces no | `mask = ~0` con buffer de 8: el suelo y las paredes ocupan los huecos |
| El prompt no cambia ("Abrir" → "Cerrar") | Falta comparar `prompt` con `currentPrompt` en el `Update` del `Interactor` |
| `NullReferenceException` al acercarte a un pickup | `ItemPickup` sin `Item` asignado (`Prompt` usa `item.DisplayName`) |
| La puerta no se mueve | No está asignado `Leaf`, o `timeScale = 0` |
| La puerta se abre pero no bloquea | La hoja no tiene collider sólido, o está en el mismo objeto que el trigger |
| El prompt de la puerta sale sin nombre de llave | El `ItemData` no tiene **Display Name** |
| Clic en la poción sin efecto mientras juegas | El cursor está bloqueado: pausa antes de hacer clic |
| Los slots no responden en pausa | `PauseScreen` a pantalla completa tapa los clics |
| El diálogo no aparece | `DialoguePanel` desactivado en el editor, o falta `DialogueRunner` en la escena |
| Te mueves con el diálogo abierto | Falta la comprobación de `dialogue.IsRunning` en `GameFlow` |

## 7. Checkpoint

- [ ] Recoges objetos con **E** y aparecen en el inventario.
- [ ] La puerta con llave abre solo con la llave en el inventario.
- [ ] La palanca, el cofre y la estación de curación funcionan y actualizan su prompt.
- [ ] El diálogo bloquea y desbloquea el juego sin interferir con la pausa.
- [ ] Ningún interactuable conoce al jugador: solo usan `IInteractable`, `IHealable` y el inventario.

## 8. Siguientes ampliaciones

- **Abrir el inventario con una tecla:** acción nueva en el mapa `Common` (el de `Pause`, que nunca se desactiva), porque al abrirlo hay que desactivar el gameplay y liberar el cursor.
- **Puertas y NPCs que recuerdan:** cuando llegues al Módulo 8, usa `GameFlags.Instance.Set(...)` y `Has(...)` para que una puerta abierta o un diálogo ya visto se guarden en la partida.
- **Interacción mantenida:** un interactuable que exija mantener **E** (palancas pesadas, abrir cerraduras).
