# 💬 12 — Diálogo: ejemplo completo de DialogueData montado en escena

> Ampliación de `FRAMEWORK/09-DIALOGO.md`. Muestra paso a paso cómo crear un `DialogueData`, montarlo en escena con `DialogueRunner`, `DialogueUI` y `NpcDialogue`, y conectarlo a un `Interactor`.

**Carpeta:** `_Frameworks/Dialoge/` (carpeta con typo, namespace `Framework.Dialogue`)  
**Prefabs:** `_Frameworks/Dialoge/Continue Button.prefab`

## 1. Crear el asset de diálogo

En el menú de Unity: **Create → Framework → Dialogue**. Se genera un `DialogueData` con:

- `nodes`: lista de `DialogueNode`. El nodo 0 es el inicio.
- Cada `DialogueNode` tiene:
  - `speaker`: nombre que se muestra.
  - `text`: cuerpo del diálogo (área de texto).
  - `next`: índice del siguiente nodo. `-1` = fin (se ignora si hay opciones).
  - `choices`: lista de `DialogueChoice` (texto de opción + índice de nodo destino).

### Ejemplo de contenido

| Nodo | Speaker | Texto | Siguiente | Opciones |
|------|---------|-------|-----------|----------|
| 0 | Guardia | "¡Alto! ¿Qué buscas?" | — | "Busco la salida" → 1; "Nada, ya me voy" → 2 |
| 1 | Guardia | "Sigue el pasillo." | -1 (fin) | — |
| 2 | Guardia | "Más te vale." | -1 (fin) | — |

## 2. Montar en escena

1. **DialogueRunner:** añadir a un GameObject en escena. Asignar su `InputReader`.
   - Se suscribe a `DialogueRequested`, `DialogueAdvanceRequested`, `DialogueChoiceSelected`.
2. **DialogueUI:** añadir a un GameObject con `CanvasGroup`. Asignar:
   - `speakerLabel` (TMP_Text)
   - `bodyLabel` (TMP_Text)
   - `continueButton` (Button)
   - `choicesContainer` (Transform)
   - `choiceButtonPrefab` (Button, normalmente el `Continue Button.prefab`)
   - `secondsPerCharacter` (velocidad de escritura)
3. **NpcDialogue:** añadir al NPC. Asignar:
   - `dialogue`: el asset `DialogueData` creado.
   - `prompt`: texto de interacción, ej. "Hablar".
   - Implementa `IInteractable`: su `Interact(who)` publica `DialogueRequested(dialogue)`.
4. **Interactor:** en el jugador, con `InputReader` asignado. Cuando el jugador pulsa Interact cerca del NPC, se activa el diálogo.

## 3. Flujo en ejecución

1. Jugador interactúa con NPC → `NpcDialogue` publica `DialogueRequested`.
2. `DialogueRunner` inicia el nodo 0 y publica `DialogueStarted`.
3. `DialogueUI` muestra speaker y cuerpo con máquina de escribir.
4. Si el nodo tiene opciones, `DialogueUI` genera botones de elección; al elegir, se publica `DialogueChoiceSelected(index)`.
5. Al pulsar continuar, se publica `DialogueAdvanceRequested` y se avanza al nodo `next`.
6. Al llegar a `next = -1` sin opciones, se publica `DialogueEnded`.

## 4. Integración con el juego

- `DialogueRunner` y `DialogueUI` son del framework (`Framework.Dialogue`); no dependen de `_GameEncava`.
- Para pausar el juego durante el diálogo, el proyecto debe conectar `DialogueStarted`/`DialogueEnded` con `GameFlow` (no está cableado automáticamente).

---

*Véase `FRAMEWORK/09-DIALOGO.md` para la referencia de todas las clases y eventos del módulo.*
