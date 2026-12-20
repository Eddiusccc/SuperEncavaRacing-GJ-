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
