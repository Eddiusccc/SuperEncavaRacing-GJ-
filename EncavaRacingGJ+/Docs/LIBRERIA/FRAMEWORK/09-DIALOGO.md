# 💬 FRAMEWORK / 09 — Diálogo

**Carpeta:** `_Frameworks/Dialoge/` (nombre de carpeta con typo, pero **namespace `Framework.Dialogue`**)  
**Prefabs:** `_Frameworks/Dialoge/Continue Button.prefab`

## Piezas

| Clase | Tipo | Rol |
|-------|------|-----|
| `DialogueData` | `ScriptableObject` | Contiene `List<DialogueNode> nodes` (nodo 0 = inicio). `[CreateAssetMenu(menuName = "Framework/Dialogue")]` |
| `DialogueNode` | `Serializable` (anidado) | `speaker`, `text` (TextArea), `next` (-1 = fin), `choices` |
| `DialogueChoice` | `Serializable` (anidado) | Texto de la opción e índice del nodo destino |
| `DialogueRunner` | `MonoBehaviour` | Gestiona la conversación: se suscribe a `DialogueRequested`, `DialogueAdvanceRequested`, `DialogueChoiceSelected` |
| `DialogueUI` | `MonoBehaviour` (`[RequireComponent(typeof(CanvasGroup))]`) | Muestra speaker, cuerpo con máquina de escribir, botón continuar y botones de elección |
| `DialogueEvents.cs` | — | Structs: `DialogueRequested`, `DialogueStarted`, `DialogueLineShown`, `DialogueEnded`, `DialogueAdvanceRequested`, `DialogueChoiceSelected` |
| `NpcDialogue` | `MonoBehaviour`, `IInteractable` | NPC que al interactuar publica `DialogueRequested` |

## Flujo de una conversación

1. Un `NpcDialogue` (o cualquier sistema) publica `DialogueRequested(data)`.
2. `DialogueRunner` lo recibe, inicia el diálogo con el nodo 0 y avisa `DialogueStarted`.
3. `DialogueUI` muestra la línea con efecto de escritura (`secondsPerCharacter` configurable).
4. Si hay opciones, `DialogueUI` genera botones de elección; al elegir uno se publica `DialogueChoiceSelected(index)`.
5. Al pulsar continuar se publica `DialogueAdvanceRequested`; el runner avanza al nodo `next` o a la elección.
6. Al llegar a un nodo con `next = -1` y sin opciones, se publica `DialogueEnded`.

## Montaje

1. Crear un asset `DialogueData` (Create → Framework → Dialogue) y rellenar nodos y opciones.
2. Colocar un `DialogueRunner` en escena con su `InputReader`.
3. Colocar un `DialogueUI` (con su `CanvasGroup`, textos, botón continuar y prefab de botón de elección).
4. Asignar un `NpcDialogue` al NPC con el `DialogueData` y el texto del `Prompt` (implementa `IInteractable`, así que un `Interactor` puede activarlo).
5. Asegurar que el `Continue Button.prefab` esté disponible para las opciones.

## Problemas conocidos

- La carpeta se llama `Dialoge` (sin la segunda 'u') pero el namespace es `Framework.Dialogue`; no confundir rutas con namespaces.
- No hay integración automática con `GameFlow` para pausar el juego durante un diálogo; depende de cómo lo monte cada proyecto.

---

*Véase `JUEGO/02-ARQUITECTURA-ESCENA.md` si el juego usa `DialogueRunner`/`DialogueUI` en la escena activa.*
