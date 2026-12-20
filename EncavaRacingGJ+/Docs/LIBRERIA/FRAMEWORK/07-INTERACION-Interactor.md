# 🤝 FRAMEWORK / 07 — Interacción: Interactor

**Archivo:** `_Frameworks/Interaction/Interactor.cs`  
**Namespace:** `Framework.Interaction`  
**Interfaz:** `IInteractable` en `_Frameworks/Core/IInteractable.cs` (namespace `Framework.Core`)

## ¿Qué es?

`Interactor` detecta objetos interactuables cercanos (pickups, NPCs, puertas) y permite interactuar con ellos. Publica el aviso de interacción (`InteractPromptChanged`) para que el widget de UI lo muestre.

## API de `Interactor`

| Campo | Valor por defecto | Descripción |
|-------|-------------------|-------------|
| `input` | — | `InputReader` asignado en el inspector. |
| `radius` | `2f` | Radio de detección. |
| `mask` | `~0` | LayerMask para el solapamiento. |
| `origin` | opcional (si null, usa su propio transform) | Punto de origen del chequeo. |

## Cómo funciona

- En `Update`, si hay gameplay activo, hace `Physics.OverlapSphereNonAlloc` con un buffer de 8 colliders.
- Busca el `IInteractable` más cercano / actual entre los hits.
- Actualiza `currentPrompt` y publica `InteractPromptChanged` con el texto (`[E] {prompt}` en el widget).
- Al pulsar `InteractPressed` del `InputReader`, llama `Interact(who)` sobre el interactuable actual.

## Interfaz `IInteractable`

```csharp
public interface IInteractable
{
    string Prompt { get; }        // Texto mostrado, ej: "Abrir puerta"
    void Interact(GameObject who); // Quién interactúa
}
```

## Ejemplo real

`NpcDialogue` (`_Frameworks/Dialoge/NpcDialogue.cs`) implementa `IInteractable`: su `Interact` publica un `DialogueRequested` en el `EventBus`.

## Uso en la escena

El `Interactor` del bus (`'Encava '`) existe pero está **desactivado** en el inspector (radio 2, máscara 256 = capa `Interact`). El widget correspondiente es `InteractPromtWidget` (ver `FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md`).

## Problemas conocidos

- El widget se llama `InteractPromtWidget` con typo (`Promt` en lugar de `Prompt`) en la clase, aunque el archivo se llama `InteractPromptWidget.cs` (bug B-24).
- El `Interactor` del bus no está activo, por lo que no funciona en la escena actual.

---

*Véase `FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md` para `InteractPromtWidget` y `JUEGO/02-ARQUITECTURA-ESCENA.md` para el montaje del bus.*
