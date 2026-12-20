# 🎥 FRAMEWORK / 10 — Cámara y cursor

**Carpeta:** `_Frameworks/CameraRig/`  
**Asmdef:** `Framework.CameraRig`  
**Namespace principal:** `Framework.CameraRig` (salvo `CursorStateSwitcher` → `Framework.Camerarig`)

## Piezas

| Clase | Namespace | Rol |
|-------|-----------|-----|
| `CameraRigSwitcher` | `Framework.CameraRig` | Cambia entre cámaras virtuales Cinemachine (primera persona, tercera persona, follow 2D) por prioridad (20 activa / 0 inactiva). `startMode` por defecto `ThirdPerson`. Puede ocultar un `playerVisual` en primera persona. |
| `LookRotator` | `Framework.CameraRig` | Rota un objetivo de yaw y otro de pitch a partir de `input.Look` (ratón 0.12°/unidad, mando 150°/s, pitch limitado ±80°). |
| `CursorStateSwitcher` | `Framework.Camerarig` | Escucha `GameplayInputChanged` y bloquea/libera el cursor: gameplay activo → cursor bloqueado e invisible; inactivo → cursor libre y visible. |

## Uso en el juego

La escena tiene `CameraRig` y `CM_ThirdPerson` como raíces, y el bus lleva un `CameraTarget` (hijo) usado por `LookRotator` y como objetivo de cámara. `BusCameraFX` (en `_GameEncava/Bus/`, no es framework puro) ajusta el FOV según la velocidad usando eventos `BusSpeedChanged`.

## Problemas conocidos

- `CursorStateSwitcher` usa el namespace `Framework.Camerarig` (con 'a' en lugar de 'i'), inconsistente con la carpeta `CameraRig` y el resto `Framework.CameraRig`.
- `CameraRigSwitcher` expone `LookRotator` opcionales para primera y tercera persona, pero su cableado real en la escena debe verificarse objeto por objeto.

---

*Véase `FRAMEWORK/07-INTERACION-Interactor.md` para `GameplayInputChanged` y `JUEGO/04-MODULO-BUS-CONDUCCION.md` para `BusCameraFX`.*
