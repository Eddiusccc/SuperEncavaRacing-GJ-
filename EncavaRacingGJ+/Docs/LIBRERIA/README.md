# 📚 Librería de Documentación — Super Bus Racing

Esta carpeta es la **librería central de aprendizaje y referencia** del proyecto. Está diseñada para que cualquier persona —con o sin experiencia previa en el código— pueda entender, modificar y reutilizar tanto el juego como el framework subyacente.

> ✅ **Estado:** documentación sincronizada con el código actual de `Assets/_Frameworks/` y `Assets/_GameEncava/`, la escena activa `Assets/Scenes/Mapa_Valencia.unity` y los assets/prefabs del proyecto (Unity `6000.3.13f1`). Si algo en otro documento contradice a esta librería, prevalece lo documentado aquí.

---

## 🗂️ Estructura de la librería

| Carpeta / archivo | Contenido | ¿Para quién? |
|-------------------|-----------|--------------|
| `00-INICIO-RAPIDO.md` | Primeros pasos: abrir, jugar, controles, recorrido y mapa de lectura | Nuevos desarrolladores |
| `FRAMEWORK/` | Arquitectura modular reutilizable: Core/EventBus, estados, UI, Input, Save, Interacción, Diálogo, Cámara, Widgets e interfaces | Cualquier proyecto Unity |
| `JUEGO/` | Documentación específica de Super Bus Racing: visión, arquitectura real, módulos, montaje, bugs y sistemas visuales | Equipo de SBR |

### 📦 FRAMEWORK — documentos

| Documento | Tema |
|-----------|------|
| `FRAMEWORK/README.md` | Índice, módulos, asmdefs, namespaces y dependencias del framework |
| `FRAMEWORK/01-CORE-EventBus.md` | `EventBus`, catálogo de eventos y comunicación desacoplada |
| `FRAMEWORK/02-CORE-Estados.md` | `StateMachine`, `IState`, `DelegateState` y estados de juego |
| `FRAMEWORK/03-UI-ScreenManager.md` | Pila de pantallas y navegación entre pantallas |
| `FRAMEWORK/04-UI-UIScreen.md` | Pantalla base con `CanvasGroup`, foco y visibilidad |
| `FRAMEWORK/05-INPUT-InputReader.md` | `InputReader` (ScriptableObject), bindings y `InputDebug` |
| `FRAMEWORK/06-SAVE-SaveSystem.md` | `SaveManager`, `SaveRegistry`, `ISaveable` y su uso desde el juego |
| `FRAMEWORK/07-INTERACION-Interactor.md` | `Interactor`, `IInteractable` y aviso de interacción |
| `FRAMEWORK/08-COMO-USAR-EN-OTROS-PROYECTOS.md` | Guía para reutilizar el framework en otro proyecto |
| `FRAMEWORK/09-DIALOGO.md` | Diálogos: `DialogueData`, `DialogueRunner`, `DialogueUI`, `NpcDialogue` |
| `FRAMEWORK/10-CAMERARIG.md` | `CameraRigSwitcher`, `LookRotator` y estado del cursor |
| `FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md` | `EventWidget<T>`, widgets de HUD, interfaces de gameplay e inventario vacío |
| `FRAMEWORK/12-DIALOGO-EJEMPLO.md` | Ejemplo completo de `DialogueData` montado en escena |
| `FRAMEWORK/13-CAMERARIG-CINEMACHINE.md` | Cómo añadir una nueva cámara virtual Cinemachine |
| `FRAMEWORK/14-CINEMACHINE.md` | Integración externa: Cinemachine (cámaras, prioridades, FOV) |
| `FRAMEWORK/15-INPUT-SYSTEM.md` | Integración externa: Unity Input System (bindings, grupos, acciones) |
| `FRAMEWORK/16-TMP.md` | Integración externa: TextMeshPro (componentes TMP usados) |
| `FRAMEWORK/17-DOTWEEN.md` | Integración externa: DOTween (`Scale_animation`, crossfade de música) |
| `FRAMEWORK/18-UNITY-SPLINES.md` | Integración externa: Unity Splines (vías, contenedores, spawn) |
| `FRAMEWORK/19-URP.md` | Integración externa: URP (Global Volume, luz direccional, skybox) |

### 🚌 JUEGO — documentos

| Documento | Tema |
|-----------|------|
| `JUEGO/README.md` | Índice del juego y cómo leerlo |
| `JUEGO/01-VISION-BUCLES.md` | Visión general, bucles de juego y estado real de cada sistema |
| `JUEGO/02-ARQUITECTURA-ESCENA.md` | Raíces de la escena, objetos, asmdefs y flujo de eventos real |
| `JUEGO/03-MODULO-FLUJO.md` | `GameFlow`, `RunTimer`, `RunResetter` y arranque de run |
| `JUEGO/04-MODULO-BUS-CONDUCCION.md` | `BusConfig`, `BusMotor`, `BusStats`, `BusGroundCheck`, `BusBodyTilt`, `BusCameraFX` |
| `JUEGO/05-MODULO-RUTAS-PASAJEROS.md` | `CityRouteManager`, `BusStop`, `FareBoard`, tarifas y reputación |
| `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md` | `Wallet`, mejoras (`UpgradeData`, `UpgradeService`), perks y tienda |
| `JUEGO/07-MODULO-AUDIO.md` | `AudioManager`, música, SFX, motor, `AudioSettingsManager` y opciones |
| `JUEGO/08-MODULO-UI.md` | `UIFlowController`, pantallas y widgets del HUD |
| `JUEGO/09-MODULO-GUARDADO.md` | `SaveController` y persistencia real de la partida |
| `JUEGO/10-MODULO-SCORING-LEADERBOARD.md` | `RunScore`, objetivos y `LeaderboardService` |
| `JUEGO/11-GUIA-MONTAJE.md` | Montaje paso a paso con objetos, prefabs y valores reales de la escena |
| `JUEGO/12-PENDIENTES-BUGS.md` | Bugs corregidos, bugs abiertos verificados, mejoras y deuda técnica |
| `JUEGO/13-SPLINES-CARRETERA.md` | `SplineRoadBuilder`, `SplineJunction`, `RoadStreamer`, `SplineSpawnSelector` |
| `JUEGO/14-DIA-NOCHE.md` | `DayNightCycle`, `DayNightProfile` y reloj del HUD |
| `JUEGO/15-PASAJEROS-VISUALES.md` | `PassengerHandler`, `PoolFactory`, `Passenger` y `Billboard` |
| `JUEGO/16-MODULO-BUS-VISUAL.md` | `BusSpriteSteering`, `BusWheelController`, `BusWheelVisual` |
| `JUEGO/17-SCORING-DEBUG.md` | `ScoringValidationDebug`: pruebas de scoring y leaderboard |
| `JUEGO/18-AUDIO-DATOS.md` | `AudioCue` y `Sound`: estructuras de datos de audio |

---

## 🎯 Objetivo de esta librería

1. **Documentar el estado real del código**, no solo lo que se planeó.
2. **Separar el framework del juego** para que el framework pueda copiarse a otros proyectos sin arrastrar dependencias de SBR (y señalar dónde el código actual sí tiene acoplamientos).
3. **Servir como material de onboarding**: una persona nueva debería poder leer `00-INICIO-RAPIDO.md`, luego el `FRAMEWORK/`, y finalmente el `JUEGO/` para entender todo el proyecto.
4. **Mantenerse sincronizada con el código**: cada documento cita rutas de archivo relativas a `EncavaRacingGJ+/Assets/`.

---

## 🧭 Camino de lectura recomendado

```
00-INICIO-RAPIDO.md
    ↓
FRAMEWORK/README.md      (entender la arquitectura modular)
    ↓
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
    ↓
JUEGO/README.md          (entender el juego específico)
JUEGO/01-VISION-BUCLES.md
JUEGO/02-ARQUITECTURA-ESCENA.md
JUEGO/03-MODULO-FLUJO.md
JUEGO/04-MODULO-BUS-CONDUCCION.md
JUEGO/05-MODULO-RUTAS-PASAJEROS.md
JUEGO/06-MODULO-ECONOMIA-MEJORAS.md
JUEGO/07-MODULO-AUDIO.md
JUEGO/08-MODULO-UI.md
JUEGO/09-MODULO-GUARDADO.md
JUEGO/10-MODULO-SCORING-LEADERBOARD.md
JUEGO/11-GUIA-MONTAJE.md
JUEGO/12-PENDIENTES-BUGS.md
JUEGO/13-SPLINES-CARRETERA.md
JUEGO/14-DIA-NOCHE.md
JUEGO/15-PASAJEROS-VISUALES.md
JUEGO/16-MODULO-BUS-VISUAL.md
JUEGO/17-SCORING-DEBUG.md
JUEGO/18-AUDIO-DATOS.md
```

### 🧩 Lecturas por objetivo

- **Quiero jugar / probar el juego:** `00-INICIO-RAPIDO.md`.
- **Quiero tocar el bus y la conducción:** `JUEGO/04-MODULO-BUS-CONDUCCION.md`.
- **Quiero tocar rutas, paradas, tarifas o reputación:** `JUEGO/05-MODULO-RUTAS-PASAJEROS.md`.
- **Quiero tocar tienda, mejoras o perks:** `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md`.
- **Quiero tocar UI, HUD o pantallas:** `JUEGO/08-MODULO-UI.md` y `FRAMEWORK/03`–`04`.
- **Quiero tocar audio u opciones:** `JUEGO/07-MODULO-AUDIO.md`.
- **Quiero tocar scoring o leaderboard:** `JUEGO/10-MODULO-SCORING-LEADERBOARD.md`.
- **Quiero montar la escena desde cero:** `JUEGO/11-GUIA-MONTAJE.md`.
- **Quiero saber qué falta o qué está roto:** `JUEGO/12-PENDIENTES-BUGS.md`.
- **Quiero reutilizar el framework en otro proyecto:** `FRAMEWORK/08-COMO-USAR-EN-OTROS-PROYECTOS.md`.

---

## 🔗 Documentos históricos (mantenidos por referencia)

Los documentos originales en `EncavaRacingGJ+/Docs/` (fuera de `LIBRERIA/`) se mantienen como referencia histórica y material de la Game Jam:

- `Pitch SuperBusRacing.md` — Pitch unificado y guion de presentación
- `GD - SuperBusRacing.md` — Documento de diseño original (estado anterior)
- `Super Bus Racing diseño y guía técnica.md` — Guía técnica previa
- `Super Bus Racing - Pendientes, bugs y mejoras.md` — Backlog y bugs
- `Sistemas adicionales.md` — Propuestas de módulos futuros
- `Modulo 0 - Fundamentos.md` ... `Modulo 9 - Nivel Ciudad Valencia.md` — Guías de la Unity Game Jam

> ⚠️ Algunos documentos históricos contienen información desactualizada respecto al código actual (escenas, valores, bugs ya corregidos). En caso de conflicto, prevalece lo documentado en `LIBRERIA/JUEGO/`, que está sincronizado con los scripts de `Assets/_GameEncava/` y `Assets/_Frameworks/`.
>
> 📁 **Recomendación (no ejecutada):** cuando se decida limpiar el directorio, mover los documentos originales a `Docs/_ARCHIVO_ORIGINAL/` y los módulos de Game Jam a `Docs/_REFERENCIA_GAME_JAM/`, dejando `LIBRERIA/` como única fuente activa.

---

## 📄 Convenciones usadas

- Rutas de código relativas a `EncavaRacingGJ+/Assets/` (ej.: `_Frameworks/Core/EventBus.cs`, `_GameEncava/Bus/BusMotor.cs`).
- `[ScriptableObject]`, `[MonoBehaviour]`, `[static class]`, `[struct]` indican el tipo de cada pieza.
- Los módulos del framework usan namespaces `Framework.*` (con particularidades reales: carpeta `Dialoge` → namespace `Framework.Dialogue`; `CursorStateSwitcher` → `Framework.Camerarig`; `CityCallsUpdated` de `_Frameworks/Core/Events/` no tiene namespace). El código del juego en `Assets/_GameEncava/` usa el espacio de nombres global (sin namespace explícito) y compila en `Assembly-CSharp`.
- Los eventos del `EventBus` son `struct` (la mayoría `readonly struct`) y están restringidos a tipos de valor por `where T : struct`.
- Los documentos incluyen enlaces relativos entre sí; se pueden leer directamente en cualquier visor de Markdown.

---

## 🛠️ Mantenimiento de la librería

Al cambiar código que afecte a un sistema:

1. Localiza los documentos que mencionan los archivos tocados (busca por ruta o nombre de clase).
2. Actualiza valores de escena/assets (los documentos citan los valores reales, no solo los defaults del script).
3. Si cambia el estado de un bug, muévelo entre "corregidos" y "abiertos" en `JUEGO/12-PENDIENTES-BUGS.md` con evidencia.
4. Si añades un sistema nuevo, crea un documento en `JUEGO/` (o `FRAMEWORK/` si es reutilizable) y añádelo a este README.

---

## 👥 Equipo

Estudio **Hi5+3** — Proyecto **Super Bus Racing** — Unity `6000.3.13f1` (Unity 6.3 LTS) — URP
