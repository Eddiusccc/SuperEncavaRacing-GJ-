# 🔄 FRAMEWORK / 08 — Cómo usar el framework en otros proyectos

El framework de `Assets/_Frameworks/` está pensado para ser **modular y reutilizable**. Esta guía explica qué copiar, qué adaptar y qué salvedades reales tiene el código actual.

## 1. Qué copiar

Copia toda la carpeta `Assets/_Frameworks/` al nuevo proyecto, incluyendo:

- `Core/` (EventBus, interfaces, eventos)
- `StateMachine/`
- `UI/` (ScreenManager, UIScreen, widgets)
- `Input/` (InputReader, GameInput, InputDebug)
- `Save/` (SaveManager, SaveRegistry, ISaveable)
- `Interaction/` (Interactor)
- `Dialoge/` (carpeta con typo, namespace `Framework.Dialogue`)
- `CameraRig/` (CameraRigSwitcher, LookRotator, CursorStateSwitcher)
- Los `.asmdef` correspondientes: `Framework.Core`, `Framework.UI`, `Framework.Save`, `Framework.StateMachine`, `Framework.Input`, `Framework.Interaction`, `Framework.CameraRig`, `Framework.Dialogue`.

## 2. Dependencias externas reales

Verificar en el nuevo proyecto que existan (o instalarse) los paquetes usados por el framework:

- **Cinemachine** (`CameraRigSwitcher`, `LookRotator` usan `Unity.Cinemachine`).
- **Unity Input System** (`InputReader` implementa `GameInput.IGameplayActions`).
- **TextMeshPro** (widgets de UI, `DialogueUI`).
- **DOTween** (`Scale_animation` y crossfade de música están en el juego, no en el framework puro, pero el framework puede usarlos si se añaden).

`Framework.Inventory` existe como asmdef pero está **vacío (sin scripts)**; no aporta funcionalidad.

## 3. Qué adaptar (no copiar tal cual)

| Elemento | Qué cambia en otro proyecto |
|----------|------------------------------|
| `GameState` enum | Incluye estados específicos de SBR (`Shop`, `PerkSelection`, `GameOver`). Redefinir según el nuevo juego. |
| `InputReader` bindings | Los bindings de `GameInput.inputactions` son de SBR. Regenerar los bindings del nuevo juego. |
| Eventos del juego | `CityCallsUpdated`, `BusArrivedAtStop`, `FareDelivered`, etc. son de `_GameEncava`, no del framework. No copiarlos ni adaptarlos sin crear los propios. |
| `Dialogue` carpeta | Se llama `Dialoge` (typo) pero el namespace es `Framework.Dialogue`. Se puede renombrar la carpeta sin afectar al código. |
| `CursorStateSwitcher` | Namespace `Framework.Camerarig` (con minúscula). Tener en cuenta al importar. |

## 4. Qué NO copiar (es código del juego)

Todo lo bajo `Assets/_GameEncava/` pertenece a Super Bus Racing y no forma parte del framework reutilizable: bus, rutas, tarifas, tienda, perks, UI de juego, scoring, guardado de SBR, etc.

## 5. Checklist de reutilización

1. [ ] Copiar `_Frameworks/` y sus `.asmdef`.
2. [ ] Instalar Cinemachine, Input System, TextMeshPro (y DOTween si se usan widgets con animación).
3. [ ] Crear un `InputReader.asset` propio y configurar los bindings del nuevo juego.
4. [ ] Definir el enum de estados propio (no reutilizar `GameState` de SBR si no encaja).
5. [ ] Crear las propias pantallas heredando de `UIScreen` y gestionarlas con `ScreenManager`.
6. [ ] Implementar `ISaveable` en los sistemas que deban persistir.
7. [ ] Corregir/adaptar los detalles conocidos: typo `Dialoge`, `Framework.Camerarig`, `InteractPromtWidget`, `CityCallsUpdated` sin namespace.

## 6. Errores comunes

- Asumir que `GameState` incluye `Playing`/`Paused` solo: SBR añade `Shop` y `PerkSelection`.
- Usar `CityCallsUpdated` esperando el patrón `readonly struct` del resto: es mutable y sin namespace.
- Esperar que `Framework.Inventory` tenga scripts: está vacío.

---

*Véase `JUEGO/11-GUIA-MONTAJE.md` para el montaje concreto de la escena de Super Bus Racing como ejemplo de consumo del framework.*
