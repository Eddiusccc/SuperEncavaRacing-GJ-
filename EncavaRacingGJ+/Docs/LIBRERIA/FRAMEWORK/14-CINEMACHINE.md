# 🎬 14 — Integración externa: Cinemachine

> Documentación de integración y configuración del framework externo **Cinemachine** en Super Bus Racing. No describe el funcionamiento interno de Cinemachine, solo cómo se usa en el proyecto.

**Uso en SBR:** `CameraRigSwitcher`, `CM_ThirdPerson` (raíz de escena), `BusCameraFX`

## 1. Cómo se usa en el proyecto

- `CameraRigSwitcher` (`_Frameworks/CameraRig/CameraRigSwitcher.cs`) gestiona tres `CinemachineCamera`: primera persona, tercera persona y follow 2D. Cambia entre ellas por prioridad (20 activa / 0 inactiva).
- La escena tiene `CM_ThirdPerson` como raíz de cámara y `CameraRig` como objeto contenedor.
- `BusCameraFX` (`_GameEncava/Bus/BusCameraFX.cs`) ajusta el `FieldOfView` de una `CinemachineCamera` según la velocidad del bus (evento `BusSpeedChanged`), con `extraFov = 14` al tope.

## 2. Qué configurar en el inspector

| Componente | Campo | Qué asignar |
|------------|-------|-------------|
| `CameraRigSwitcher` | `firstPerson` / `thirdPerson` / `follow2D` | `CinemachineCamera` de cada modo |
| `CameraRigSwitcher` | `firstPersonLook` / `thirdPersonLook` | `LookRotator` opcional por modo |
| `CameraRigSwitcher` | `playerVisual` | GameObject a ocultar en primera persona |
| `BusCameraFX` | `cam` | `CinemachineCamera` cuya FOV se modifica |
| `LookRotator` | `yawTarget` / `pitchTarget` | Objetos de rotación (ej. `CameraTarget` del bus) |

## 3. Cómo añadir una nueva cámara virtual

1. Crear un `CinemachineCamera` en escena (GameObject → Cinemachine → CinemachineCamera).
2. Configurar su `Body` y `Aim` según el comportamiento deseado.
3. Asignarla como campo en `CameraRigSwitcher` y extender el enum `CameraMode` si es necesario (ver `FRAMEWORK/13-CAMERARIG-CINEMACHINE.md`).
4. Ajustar prioridades si se quiere que se active por defecto.

## 4. Problemas conocidos

- `BusCameraFX` lee `BusSpeedChanged.Max`, que publica el tope normal incluso durante boost (bug B-26), saturando la FOV con boost activo.
- No hay integración automática de Cinemachine con estados de `GameFlow` más allá de `CameraRigSwitcher`.

---

*Véase `FRAMEWORK/10-CAMERARIG.md` y `FRAMEWORK/13-CAMERARIG-CINEMACHINE.md`.*
