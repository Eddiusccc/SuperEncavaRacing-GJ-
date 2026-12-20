# 🎥 13 — Cámara: cómo añadir una nueva cámara virtual Cinemachine

> Ampliación de `FRAMEWORK/10-CAMERARIG.md`. Procedimiento para agregar un nuevo modo de cámara al `CameraRigSwitcher` del proyecto.

**Carpeta:** `_Frameworks/CameraRig/`  
**Namespace:** `Framework.CameraRig`

## 1. Estado actual

`CameraRigSwitcher` gestiona tres cámaras virtuales Cinemachine:

| Campo | Tipo | Modo |
|-------|------|------|
| `firstPerson` | `CinemachineCamera` | Primera persona |
| `thirdPerson` | `CinemachineCamera` | Tercera persona |
| `follow2D` | `CinemachineCamera` | Seguimiento 2D |

- `startMode` define el modo inicial (por defecto `ThirdPerson`).
- `ActivePriority = 20`, `InactivePriority = 0`.
- `Switch(mode)` activa solo la cámara del modo seleccionado y desactiva las demás.
- `LookRotator` opcionales para primera y tercera persona.
- `playerVisual` se oculta en primera persona.

## 2. Cómo añadir un nuevo modo (ejemplo: "TopDown")

1. **Agregar la cámara virtual:** crear un `CinemachineCamera` en escena (o prefab) y configurar su cuerpo/aim.
2. **Extender el enum `CameraMode`:**
   ```csharp
   public enum CameraMode
   {
       FirstPerson,
       ThirdPerson,
       Follow2D,
       TopDown  // nuevo
   }
   ```
3. **Agregar el campo en `CameraRigSwitcher`:**
   ```csharp
   [SerializeField] CinemachineCamera topDown;
   ```
4. **Actualizar `Switch(mode)`:** añadir el caso para activar/desactivar la nueva cámara según el modo.
5. **Asignar en el inspector:** arrastrar la nueva `CinemachineCamera` al campo correspondiente de `CameraRigSwitcher` en escena.

## 3. Relación con `LookRotator` y `CursorStateSwitcher`

- Si el nuevo modo necesita control de mirada, añadir un `LookRotator` con sus `yawTarget`/`pitchTarget` y asignarlo en `CameraRigSwitcher`.
- `CursorStateSwitcher` (namespace `Framework.Camerarig`) escucha `GameplayInputChanged` y bloquea/libera el cursor según el gameplay esté activo; funciona independientemente del modo de cámara.

## 4. Problemas conocidos

- `CursorStateSwitcher` usa namespace `Framework.Camerarig` (con 'a'), inconsistente con la carpeta `CameraRig` y el resto `Framework.CameraRig`.
- `CameraRigSwitcher` expone `LookRotator` opcionales para primera y tercera persona, pero no para cada nuevo modo que se añada; hay que adaptar el switch manualmente.

---

*Véase `FRAMEWORK/10-CAMERARIG.md` y `FRAMEWORK/14-CINEMACHINE.md` (integración con Cinemachine como framework externo).*
