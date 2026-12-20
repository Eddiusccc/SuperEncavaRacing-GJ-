# 🔤 16 — Integración externa: TextMeshPro

> Documentación de integración del framework externo **TextMeshPro (TMP)** en Super Bus Racing. No describe TMP en sí, solo cómo se usa en el proyecto.

**Uso en SBR:** `UI Canvas.prefab`, widgets de HUD, `DialogueUI`

## 1. Cómo se usa en el proyecto

- Todas las pantallas de UI y widgets del HUD usan `TMP_Text` para mostrar puntuación, tiempo, dinero, velocidad, pasajeros, nombres de paradas, etc.
- `DialogueUI` (`_Frameworks/Dialoge/DialogueUI.cs`) usa `TMP_Text` para `speakerLabel` y `bodyLabel`, con máquina de escribir configurable (`secondsPerCharacter`).
- `InteractPromtWidget` (`_Frameworks/UI/Widget/InteractPromptWidget.cs`) usa `TMP_Text` para el label del aviso de interacción (`[E] {prompt}`).
- Los botones de pantalla usan `Text (TMP)` como hijo para sus etiquetas.

## 2. Componentes TMP presentes

| Componente | Archivo / uso |
|------------|---------------|
| `TMP_Text` | etiquetas de puntuación, tiempo, dinero, velocidad, pasajeros, hora del día, nombres de parada |
| `Text (TMP)` | texto de botones en pantallas (`UI Canvas.prefab`) |
| `TMP_Text` | `speakerLabel`, `bodyLabel` en `DialogueUI` |
| `TMP_Text` | `label` en `InteractPromtWidget` |

## 3. Qué configurar al añadir UI nueva

- Usar `TMP_Text` en lugar de `Text` legado para todo texto dinámico.
- Asignar una fuente TMP (Font Asset) en el proyecto; si no hay una asignada, usar la default de TMP.
- Para texto que se actualiza por eventos (`ScoreChanged`, `TimeChanged`, etc.), referenciar el `TMP_Text` en el widget correspondiente y actualizar `text` en el manejador del evento.

## 4. Problemas conocidos

- Ninguno crítico reportado; los textos están en español y no hay sistema de localización (ver propuestas futuras).

---

*Véase `JUEGO/08-MODULO-UI.md` (widgets y pantallas), `FRAMEWORK/09-DIALOGO.md` (DialogueUI), `FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md` (InteractPromtWidget).*
