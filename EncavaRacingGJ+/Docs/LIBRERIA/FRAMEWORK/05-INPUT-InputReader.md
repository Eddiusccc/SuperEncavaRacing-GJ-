# ⌨️ FRAMEWORK / 05 — Input: InputReader

**Archivo principal:** `_Frameworks/Input/InputReader.cs`  
**Archivo de bindings:** `_Frameworks/Input/GameInput.inputactions` (y su clase generada `GameInput.cs`)  
**Asset real:** `_Frameworks/Input/InputReader.asset`  
**Namespace:** `Framework.Input`  
**Tipo:** `ScriptableObject`, `[CreateAssetMenu(fileName = "InputReader", menuName = "Framework/Input Reader")]`

## ¿Qué es?

`InputReader` es un wrapper que encapsula el sistema de entrada (sin depender directamente de Unity Input System en el resto del código). Expone valores consultables en cualquier momento (polling) y eventos de "acabo de presionar".

## Valores de polling

| Propiedad | Tipo | Descripción |
|-----------|------|-------------|
| `Move` | `Vector2` | Movimiento (teclado W/S/A/D o flechas, gamepad left stick / D-pad). |
| `Look` | `Vector2` | Mira (ratón o stick derecho). |
| `LookFromGamepad` | `bool` | Si la entrada de mira proviene del mando. |
| `JumpHeld` | `bool` | Salto mantenido. |
| `CrouchHeld` | `bool` | Agachado mantenido. |

## Eventos (se disparan al presionar)

| Evento | Descripción |
|--------|-------------|
| `JumpPressed` | Salto justo pulsado. |
| `InteractPressed` | Interactuar justo pulsado. |
| `PausePressed` | Pausa justo pulsada. |

> La lista completa de acciones depende del asset `GameInput.inputactions` generado (Move, Look, Attack, Interact, Crouch, Jump, Previous, Next, Dash y sus bindings por grupo: `;Gamepad`, `;Keyboard&Mouse`).

## Cómo se usa

- Se asigna el asset `InputReader.asset` a los componentes que lo necesitan (p. ej. `BusMotor` lo recibe como `input` en la escena; `Interactor`, `LookRotator`, `InputDebug` también lo consumen).
- Los scripts se suscriben en `OnEnable` y se desuscriben en `OnDisable`.
- `InputDebug` (`_Frameworks/Input/InputDebug.cs`) es una clase global (sin namespace) que escucha `JumpPressed`, `InteractPressed`, `PausePressed` y muestra `Move` en consola; solo para depuración.

## Problemas conocidos

- `InputDebug` está bajo `_Frameworks/Input/` aunque es una clase de depuración global sin namespace; verificar a qué ensamblado compila realmente.
- Los bindings de `Dash` y otras acciones pueden no tener mapeo explícito en todas las plataformas; revisar `GameInput.inputactions` antes de usarlas.

---

*Véase `JUEGO/03-MODULO-FLUJO.md` sobre cómo `GameFlow` gestiona el input de pausa (`OnPauseInput`) y `GameplayInputChanged`.*
