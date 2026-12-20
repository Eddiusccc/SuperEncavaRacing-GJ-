# 🏗️ FRAMEWORK — Arquitectura modular reutilizable

> Carpeta de referencia del **framework** de Super Bus Racing. Todo su código vive en `Assets/_Frameworks/` y está diseñado para poder copiarse a otros proyectos Unity sin arrastrar dependencias del juego (cuando el código actual lo permite; véase `08-COMO-USAR-EN-OTROS-PROYECTOS.md` para las salvedades reales).

## 📦 Módulos y rutas

| Módulo | Carpeta en `_Frameworks/` | Asmdef | Namespace principal |
|--------|---------------------------|--------|---------------------|
| Core / EventBus | `_Frameworks/Core/` (+ `Events/`) | `Framework.Core` | `Framework.Core` |
| State Machine | `_Frameworks/StateMachine/` | `Framework.StateMachine` | `Framework.States` |
| UI — pantallas | `_Frameworks/UI/` | `Framework.UI` | `Framework.UI` |
| UI — widgets | `_Frameworks/UI/Widget/` | `Framework.UI` | `Framework.UI` (salvo `ScoreWidget`, ver `11-UI-WIDGETS-E-INTERFACES.md`) |
| Input | `_Frameworks/Input/` | `Framework.Input` | `Framework.Input` |
| Save | `_Frameworks/Save/` | `Framework.Save` | `Framework.Save` |
| Interacción | `_Frameworks/Interaction/` | `Framework.Interaction` | `Framework.Interaction` |
| Diálogo | `_Frameworks/Dialoge/` | `Framework.Dialogue` | `Framework.Dialogue` |
| Cámara | `_Frameworks/CameraRig/` | `Framework.CameraRig` | `Framework.CameraRig` (salvo `CursorStateSwitcher` → `Framework.Camerarig`) |
| Inventario | — | `Framework.Inventory` | *(vacío, sin scripts)* |
| Integración: Cinemachine | externo | `Unity.Cinemachine` | cámaras virtuales, prioridades, FOV |
| Integración: Input System | externo | `Unity.InputSystem` | `InputReader`, bindings, grupos |
| Integración: TextMeshPro | externo | `TMPro` | textos de UI y diálogos |
| Integración: DOTween | externo | `DG.Tweening` | `Scale_animation`, crossfade de música |
| Integración: Unity Splines | externo | `UnityEngine.Splines` | vías, contenedores, selector de spawn |
| Integración: URP | externo | Unity Render Pipeline | `Global Volume`, luz direccional, skybox |

- Los scripts de `Assets/_GameEncava/` **no** tienen namespace explícito y compilan en `Assembly-CSharp`.
- Algunos detalles reales de montaje (namespaces con mayúsculas/minúsculas, carpeta con typo `Dialoge`, clase `InteractPromtWidget`) se documentan como tales en cada módulo.

## 🧭 Orden de lectura recomendado

```
FRAMEWORK/README.md      (este archivo: módulos, asmdefs, namespaces)
FRAMEWORK/01-CORE-EventBus.md
FRAMEWORK/02-CORE-Estados.md
FRAMEWORK/03-UI-ScreenManager.md
FRAMEWORK/04-UI-UIScreen.md
FRAMEWORK/05-INPUT-InputReader.md
FRAMEWORK/06-SAVE-SaveSystem.md
FRAMEWORK/07-INTERACION-Interactor.md
FRAMEWORK/08-COMO-USAR-EN-OTROS-PROYECTOS.md
FRAMEWORK/09-DIALOGO.md
FRAMEWORK/10-CAMERARIG.md
FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md
FRAMEWORK/12-DIALOGO-EJEMPLO.md
FRAMEWORK/13-CAMERARIG-CINEMACHINE.md
FRAMEWORK/14-CINEMACHINE.md
FRAMEWORK/15-INPUT-SYSTEM.md
FRAMEWORK/16-TMP.md
FRAMEWORK/17-DOTWEEN.md
FRAMEWORK/18-UNITY-SPLINES.md
FRAMEWORK/19-URP.md
```

## 🔗 Relación con el juego

Los documentos de `JUEGO/` explican cómo Super Bus Racing consume estos módulos (estados de juego, pantallas, guardado, interacción, diálogos, cámara…). Cada documento del framework cita los archivos reales de `_Frameworks/` y, cuando es útil, señala dónde el juego las sobrescribe o las complementa.

---

*Parte de `Docs/LIBRERIA/`. Sincronizado con `Assets/_Frameworks/`. No contiene información de diseño planeada: solo describe código real.*
