# ⌨️ 15 — Integración externa: Unity Input System

> Documentación de integración del framework externo **Unity Input System** en Super Bus Racing. No describe el paquete en sí, solo cómo se usa en el proyecto.

**Uso en SBR:** `InputReader`, `GameInput.inputactions`, `GameInput.cs`

**Archivos:** `_Frameworks/Input/InputReader.cs`, `_Frameworks/Input/GameInput.inputactions`, `_Frameworks/Input/GameInput.cs` (generado), `_Frameworks/Input/InputReader.asset`

## 1. Arquitectura

- `InputReader` es un `ScriptableObject` (`[CreateAssetMenu(menuName = "Framework/Input Reader")]`) que implementa `GameInput.IGameplayActions` y `GameInput.ICommonActions`.
- Expone valores de polling (`Move`, `Look`, `LookFromGamepad`, `JumpHeld`, `CrouchHeld`) y eventos de pulsación (`JumpPressed`, `InteractPressed`, `PausePressed`, etc.).
- El asset real es `_Frameworks/Input/InputReader.asset`, asignado a componentes como `BusMotor`, `Interactor`, `LookRotator` y `InputDebug`.

## 2. Acciones reales del proyecto (`GameInput.inputactions`)

| Acción | Tipo | Uso en SBR |
|--------|------|------------|
| `Move` | Value | Dirección de movimiento (WASD/flechas o stick izquierdo) |
| `Look` | Value | Mirada (ratón o stick derecho) |
| `Attack` | Button | (disponible en el asset) |
| `Interact` | Button | Interactuar (`E` / gamepad) |
| `Crouch` | Button | Agachar / freno de mano en `BusWheelController` |
| `Jump` | Button | Salto |
| `Previous` | Button | Navegación anterior |
| `Next` | Button | Navegación siguiente |
| `Dash` | Button | Boost del bus (Shift / clic stick izquierdo) |

### Grupos de bindings observados

- `;Gamepad` — gamepad
- `;Keyboard&Mouse` — teclado y ratón

Ejemplos de binding de `Move`: `<Gamepad>/leftStick`, `Dpad`, `<Keyboard>/w`, `<Keyboard>/s`, `<Keyboard>/a`, `<Keyboard>/d`, flechas.

## 3. Cómo se consume

- Los scripts se suscriben en `OnEnable` y se desuscriben en `OnDisable` a los eventos de `InputReader`.
- `GameFlow.OnPauseInput` escucha `PausePressed` y cierra `OptionsMenu` antes de alternar pausa.
- `InputDebug` (solo depuración) escucha `JumpPressed`, `InteractPressed`, `PausePressed` y muestra `Move` en consola.

## 4. Cómo cambiar bindings

1. Abrir `_Frameworks/Input/GameInput.inputactions` en el Input Action Editor de Unity.
2. Modificar acciones, bindings o grupos según necesite el nuevo esquema de control.
3. Regenerar `GameInput.cs` (se hace automáticamente al guardar el `.inputactions`).
4. Reasignar el `InputReader.asset` si se cambia el nombre o estructura.

## 5. Problemas conocidos

- `InputDebug` está bajo `_Frameworks/Input/` aunque es una clase global sin namespace; verificar a qué ensamblado compila.
- Algunos bindings de `Dash` u otras acciones pueden no tener mapeo explícito en todas las plataformas.

---

*Véase `FRAMEWORK/05-INPUT-InputReader.md` y `JUEGO/03-MODULO-FLUJO.md` (gestión de pausa).*
