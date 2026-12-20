# 🛞 16 — Complementos visuales del bus

> `BusSpriteSteering`, `BusWheelController` y `BusWheelVisual`: componentes visuales y de dirección del bus en `_GameEncava/Bus/`. **Nota:** el bus activo en escena (`'Encava '`) usa `BusMotor` + `BusGroundCheck`; estos tres son implementaciones complementarias o alternativas que deben asignarse manualmente si se quiere usarlas.

## 🎨 BusSpriteSteering

**Archivo:** `_GameEncava/Bus/BusSpriteSteering.cs`

Cambia el sprite 2D del bus según la dirección del giro y aplica una inclinación visual en Z (roll).

| Campo | Valor por defecto | Descripción |
|-------|-------------------|-------------|
| `bus` | — | `BusMotor` de donde se extraen `YawAngle` y `BodyRoll`. |
| `sprite` | — | `SpriteRenderer` donde se representa el bus. |
| `center` | — | Sprite cuando va recto. |
| `left` | — | Sprite al girar a la izquierda. |
| `right` | — | Sprite al girar a la derecha. |
| `threshold` | 6° | Umbral de `YawAngle` para cambiar a sprite de giro. |
| `maxRoll` | 10° | Límite de inclinación visual en Z. |
| `enableTilt` | true | Activa/desactiva la inclinación por fuerzas dinámicas. |

### Comportamiento (`LateUpdate`)

- Lee `bus.YawAngle`:
  - `< -threshold` → sprite `left`
  - `> threshold` → sprite `right`
  - otro → `center`
- Si `enableTilt`: clampa `bus.BodyRoll` a ±`maxRoll` y lo aplica en `transform.localRotation` sobre el eje Z.

> Es un sistema visual 2D/sprite, independiente de la física de `BusMotor`. No publica eventos.

---

## 🎯 BusWheelController

**Archivo:** `_GameEncava/Bus/BusWheelController.cs` (`RequireComponent(typeof(Rigidbody))`)

Controlador basado en **WheelColliders** (alternativa al movimiento sin colliders de ruedas de `BusMotor`). Publica `BusSpeedChanged` para `BusCameraFX` y expone una API compatible con `BusMotor`.

### API expuesta

| Miembro | Tipo | Descripción |
|---------|------|-------------|
| `IsGrounded` | bool | ¿Está en suelo? (prioridad `BusGroundCheck`, fallback WheelColliders). |
| `ForwardSpeed` | float | Velocidad hacia adelante (m/s). |
| `LateralSpeed` | float | Deslizamiento lateral (m/s). |
| `SteerAngle` | float | Ángulo de dirección actual. |
| `YawAngle` | float | Ángulo de guiñada del cuerpo. |
| `BodyRoll` / `BodyPitch` | float | Inclinación visual del chasis. |
| `IsBoosting` | bool | ¿Está en boost? |
| `IsReversing` | bool | ¿Está en reversa? |
| `GroundNormal` / `SlopeAngle` / `GroundPitch` | — | Delegados a `BusGroundCheck` si existe. |
| `GroundedWheels` | int | Ruedas en suelo. |

### Configuración real (inspector)

| Campo | Valor |
|-------|-------|
| `maxMotorTorque` | 1500 Nm |
| `maxBrakeTorque` | 3000 Nm |
| `maxSteerAngle` | 35° |
| `rearWheelDrive` | true |
| `handbrakeTorque` | 5000 Nm (solo traseras) |
| `antiRollForce` | 5000 N |
| `downforceAtSpeed` | 200 N |
| `maxSpeedForDownforce` | 30 m/s |
| `springRate` | 40000 |
| `damperRate` | 4000 |
| `suspensionDistance` | 0.2 m |
| `forwardFriction` / `sidewaysFriction` | curvas conservadoras |

### Lógica clave

- **Input:** `input.Move.y` (gas/freno), `input.Move.x` (dirección), `input.CrouchHeld` (freno de mano, solo traseras), `input.DashPressed` (boost).
- **Boost:** `boostTimer = config.boostDuration`; cooldown `config.boostCooldown / stats.Get(BoostCooldown)`. Mientras dura, el motor se multiplica ×2.5.
- **Reversa estilo BusMotor:** si `ForwardSpeed > 0.5`, frena a 0; si no, motor negativo.
- **Publica:** `EventBus.Publish(new BusSpeedChanged(shown, maxSpeed))` cuando la velocidad cambia > 0.25 m/s. `maxSpeed` usa `config.boostSpeed` si está boosting, o `normalMaxSpeed` (25 hardcoded, sobrescrito por `config.maxSpeed` si existe).

> Este componente **no está montado en el bus de escena activa** (`'Encava '` usa `BusMotor`). Está disponible como implementación alternativa basada en WheelColliders.

---

## 🛞 BusWheelVisual

**Archivo:** `_GameEncava/Bus/BusWheelVisual.cs`

Anima visualmente las mesas de ruedas del bus sin usar física. Las ruedas no deben tener colliders.

| Campo | Valor por defecto | Descripción |
|-------|-------------------|-------------|
| `bus` | — | `BusMotor` para leer velocidad y ángulo de dirección. |
| `wheels` | — | Todas las ruedas visuales (delanteras y traseras). |
| `steerWheels` | — | Ruedas que giran con la dirección (delanteras). |
| `wheelRadius` | 0.45 m | Radio real para calcular giro de rodadura. |
| `steerSmooth` | 12 | Suavizado del ángulo de dirección visual. |

### Comportamiento (`LateUpdate`)

- Guarda rotación base de cada rueda en `Awake`.
- Dirección visual: `Lerp` suavizado hacia `bus.SteerAngle` solo en `steerWheels`.
- Giro de rodadura: `spinAngle += (ForwardSpeed / wheelRadius) * Rad2Deg`, repetido cada 360°, aplicado en el eje X de cada rueda.
- Las ruedas con dirección aplican tanto `spinAngle` como `currentSteer`.

---

*Véase `JUEGO/04-MODULO-BUS-CONDUCCION.md` para `BusMotor` (el activo en escena) y `FRAMEWORK/11-UI-WIDGETS-E-INTERFACES.md` para `BusSpeedChanged`.*
