# 🚌 04 — Módulo: Bus y conducción

> Física, movimiento y estadísticas del bus, con la **tabla exacta de `BusConfig.cs` (defaults del script) vs `BusConfig.asset` (valor real en escena)**.

## 🚍 El bus en escena

**Objeto:** `'Encava '` (nombre con espacio al final), tag y capa `Player` (6).

| Componente | Configuración real |
|------------|--------------------|
| `Transform` | posición inicial en escena |
| `Rigidbody` | masa 3, damping lineal 0, angular 0.05, gravedad activa, no kinematic, interpolación `Interpolate`, detección `Continuous` |
| `BoxCollider` | tamaño `(1.7, 1.721, 4.697)`, centro `(0, 0.956, 0.018)`, material físico asignado |
| `BusMotor` | `config = BusConfig.asset`, `input = InputReader.asset`, `ground = BusGroundCheck`, `useFrictionlessContact = 1` |
| `BusGroundCheck` | 4 probes, `groundMask` 128 (`Ground`), pendiente máxima 45°, mínimo 2 ruedas, gracia 0.5 s |
| `LookRotator` | `input`, `yawTarget`/`pitchTarget` = hijo `CameraTarget`, ratón 0.12, mando 150, pitch ±80 |
| `InputDebug` | solo depuración |
| `Interactor` | **desactivado**, radio 2, máscara 256 (`Interact`) |
| `CameraTarget` (hijo) | posición local `(0, 1.8, 0)` |
| `BodyTilt Pivot` (hijo) | visual del bus y `BusBodyTilt` |
| `BusCameraFX` | ajusta FOV de Cinemachine según velocidad |

## ⚙️ BusConfig: script vs asset real

**Script:** `_GameEncava/Bus/BusConfig.cs`  
**Asset:** `_GameEncava/Bus/BusConfig.asset`

| Campo | Default del script | Valor en el asset (escena) | Uso |
|-------|-------------------|----------------------------|-----|
| `maxSpeed` | 25 | 22 m/s | tope normal |
| `boostSpeed` | 38 | 38 m/s | tope durante boost |
| `acceleration` | 10 | 8 m/s² | aceleración base |
| `brakeDeceleration` | 30 | 30 m/s² | freno activo |
| `coastDeceleration` | 1.5 | 3 m/s² | arrastre al soltar |
| `reverseSpeed` | 8 | 8 m/s | reversa máxima |
| `reverseAcceleration` | 6 | 8 m/s² | aceleración reversa |
| `boostDuration` | 1.5 s | 2 s | duración del boost |
| `boostCooldown` | 4 | 4 s | cooldown base (se divide por stat `BoostCooldown`) |
| `accelerationBySpeed` | `(0,1)`, `(0.6,0.55)`, `(1,0.15)` | `(0,1)`, `(0.6,0.80904764)`, `(1.0166626,0.35440674)` | curva de aceleración por velocidad |
| `wheelBase` | 5.5 | 5.5 m | modelo bicicleta |
| `maxSteerAngle` | 28° | 45° | giro max a baja velocidad |
| `maxSteerAngleAtTopSpeed` | 7° | 25° | giro max a tope |
| `steerAngleRate` | 60 °/s | 85 °/s | velocidad del volante |
| `steerReturnRate` | 90 °/s | 90 °/s | retorno al centro |
| `gripAcceleration` | 40 | 25 m/s² | corrección de deslizamiento lateral |
| `yawResponse` | 6 | 22 rad/s² | respuesta de giro del chasis |
| `terrainAlignSpeed` | 20 | 12 | suavizado alineación pendiente |
| `maxTerrainTilt` | 40 | 40° | inclinación max terreno |
| `maxTerrainAlignRate` | 90 | 90 | tasa max alineación |
| `crashImpactThreshold` | 6 | 6 m/s | umbral de choque |
| `invulnerability` | 1.2 | 1.2 s | tiempo sin repetir choque |
| `rightingAngleThreshold` | 50 | 50° | umbral auto-righting |
| `rightingMaxSpeed` | 1 | 1 m/s | velocidad max para enderezar |
| `rightingSpeed` | 70 | 70 | velocidad de enderezado |
| `rightingMaxGroundDistance` | 2.5 | 2.5 | distancia max al suelo |
| `rollPerAccel` | 0.6 | 0.6 | roll visual por aceleración |
| `pitchPerAccel` | 0.4 | 0.4 | pitch visual por aceleración |

> Nota: el viejo bug "boostSpeed 20 < maxSpeed 50" **ya no aplica**; el asset actual tiene `boostSpeed 38 > maxSpeed 22`.

## 📊 BusStats

**Archivo:** `_GameEncava/Bus/BusStats.cs`

`StatType` (orden verificado en código): `MaxSpeed=0`, `Acceleration=1`, `BrakeForce=2`, `Handling=3`, `BoostSpeed=4`, `BoostCooldown=5`, `Capacity=6`, `FareMultiplier=7`, `TimeBonus=8`, `Armor=9`.

Cada fuente (mejora, perk) registra su multiplicador con `Set(source, stat, multiplier)`. `Get(stat, baseValue)` multiplica **todos** los modificadores activos:

```
valorFinal = baseValue × multiplicador₁ × multiplicador₂ × …
```

Acumulación **multiplicativa**, no aditiva.

## ⚙️ BusMotor

**Archivo:** `_GameEncava/Bus/BusMotor.cs` (`RequireComponent(typeof(Rigidbody))`)

### Eventos publicados

| Evento | Descripción |
|--------|-------------|
| `BusSpeedChanged(speed, max)` | cuando la velocidad cambia más de 0.25 m/s; `max` es el tope **normal** incluso durante boost (bug B-26) |
| `BusCrashed(impact)` | choque con impacto ≥ umbral |

### Lógica (FixedUpdate)

1. Lee velocidad hacia adelante y deslizamiento lateral del `Rigidbody`.
2. Si está en el suelo: aplica aceleración, freno/reversa y corrige deslizamiento lateral.
   - Teclado: `W` acelera, `S` frena/reversa (eje Y de `Move`).
   - Mando: `A` acelera, `B` frena/reversa (`IsAccelerating` / `IsBraking`); el stick Y no afecta velocidad.
3. Dirección tipo bicicleta: `yaw = speed / wheelBase × tan(steerAngle)`. En reversa se invierte porque `speed` es negativo.
4. Aplica una sola escritura de velocidad lineal al `Rigidbody`; en suelo ajusta velocidad vertical y rota para alinearse con la pendiente.
5. Calcula `BodyRoll` y `BodyPitch` para `BusBodyTilt`.
6. Auto-righting si el bus está volcado y detenido.

### Choques (`OnCollisionEnter`)

- Ignora contactos con normal vertical > 0.7 (suelo).
- Exige impacto ≥ `crashImpactThreshold × Stats.Get(Armor, 1f)`.
- Activa invulnerabilidad (`invulnerability`).
- Publica `BusCrashed(impact)`.

### Boost (`TryBoost`)

- Activado por `DashPressed` (Shift izquierdo / clic stick izquierdo).
- Duración `boostDuration`; cooldown `boostCooldown / Stats.Get(BoostCooldown, 1f)`.
- Tope durante boost: `Stats.Get(BoostSpeed, config.boostSpeed)`.

### Público

```csharp
public void ResetRuntimeState()
// resetea boost, cooldown, dirección, velocidad, timers y datos visuales.
// Llamar desde RunResetter al iniciar nueva partida.
```

## 🦶 BusGroundCheck

**Archivo:** `_GameEncava/Bus/BusGroundCheck.cs`

- 4 raycasts desde probes en las ruedas hacia abajo, filtrados por `groundMask`.
- Calcula normal promedio, ángulo de pendiente, ruedas en suelo y `GroundPitch`.
- `IsGrounded` exige al menos `minWheelsGrounded` y pendiente ≤ `maxSlopeAngle`, con gracia para baches.

## 🎨 BusBodyTilt

**Archivo:** `_GameEncava/Bus/BusBodyTilt.cs` (en `BodyTilt Pivot`)

- Toma `BodyRoll` y `BodyPitch` de `BusMotor`, limita a `maxDynamicAngle` (6°) y combina con `GroundPitch` (máx 35°) suavizado (`terrainSmoothing 8`).
- Aplica rotación local al pivot visual, no al Rigidbody. En el aire vuelve a neutro.

## 🎥 BusCameraFX

**Archivo:** `_GameEncava/Bus/BusCameraFX.cs`

- Ajusta progresivamente el FOV de la `CinemachineCamera` según la velocidad (`extraFov = 14` al tope).
- Escucha `BusSpeedChanged`. Como `BusSpeedChanged` publica el tope normal incluso durante boost (B-26), el FOV puede saturarse a alta velocidad con boost.

## 🚗 TrafficCar

**Archivo:** `_GameEncava/Bus/TrafficCar.cs` — vehículo de tráfico (pool gestionado por `RoadStreamer`).

## ⚠️ Problemas conocidos

| ID | Problema | Impacto |
|----|----------|---------|
| B-26 | `BusSpeedChanged.Max` usa tope normal durante boost | FOV de cámara saturado en boost |
| B-12 (histórico) | `RunResetter` no llamaba a `ResetRuntimeState` | revisar si aún aplica |
| — | `Interactor` desactivado en el bus | no funciona la interacción desde el bus |

---

*Véase `JUEGO/13-SPLINES-CARRETERA.md` para vías y spawn, `JUEGO/05-MODULO-RUTAS-PASAJEROS.md` para paradas y tarifas, `JUEGO/12-PENDIENTES-BUGS.md`.*
