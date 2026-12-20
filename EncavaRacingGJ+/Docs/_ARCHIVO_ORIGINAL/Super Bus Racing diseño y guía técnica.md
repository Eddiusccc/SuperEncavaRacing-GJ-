# Super Bus Racing: diseño y guía técnica

*Unity 6.3 LTS · proyecto `EncavaRacingGJ+` · escena de juego `Assets/Scenes/Main Level Scene.unity` · Framework propio (`Framework.Core`, `Framework.Input`, `Framework.StateMachine`, `Framework.UI`, `Framework.Save`) · código de juego en `Assets/_GameEncava`.*

> Esta guía describe **lo que existe hoy en el proyecto**, no solo lo que se diseñó. La versión anterior hablaba de una carpeta `_Game/` y de un `BusMotor` de carriles; el código actual vive en `Assets/_GameEncava`, el bus usa física 3D con dirección tipo bicicleta y las rutas se generan sobre paradas precolocadas en la ciudad.

> **Documento complementario:** [`Super Bus Racing - Pendientes, bugs y mejoras.md`](<Super Bus Racing - Pendientes, bugs y mejoras.md>) recoge los bugs, sistemas incompletos, decisiones pendientes, valores recomendados y roadmap.

> **Código completo:** la sección 18 contiene una copia literal de todos los scripts propios de `Assets/_GameEncava`, `Assets/_Frameworks` y `Assets/Scripts`, incluidos los generados por Input System, como respaldo para reconstruir el proyecto. No incluye plugins de terceros como DOTween.

## Leyenda de estado

| Estado | Significado |
| --- | --- |
| **Implementado** | Está montado en la escena y funciona. |
| **Parcial** | El código existe, pero falta montaje, UI o una llamada que lo active. |
| **No integrado** | El script existe, pero no está en la escena, está desactivado o es legado. |
| **Ajuste pendiente** | Funciona técnicamente, pero sus valores actuales rompen el diseño (ver documento de pendientes). |

---

## 1. Visión y bucle de juego

**Pitch:** conduces un autobús por una ciudad latinoamericana, recoges pasajeros en una parada y los dejas en otra, ganas dinero según la distancia, los pasajeros y la rapidez, y usas ese dinero para mejorar el bus entre partidas. La dificultad sube con el tiempo y la reputación de las paradas premia el buen servicio.

**Pilares**

1. **Velocidad con riesgo:** entregar rápido paga más; chocar cuesta tiempo.
2. **Decisiones rápidas:** qué grupos de pasajeros subir y a qué parada llevarlos con capacidad limitada.
3. **Progreso visible:** cada run deja dinero para mejorar el bus de forma permanente.
4. **Claridad:** el HUD debe decir tiempo, dinero, pasajeros y destino.

**Bucle actual**

```text
Menú -> Playing (run) -> GameOver -> Tienda -> Playing (nueva run)
                  \-> Pausa -> Playing / Menú
```

No hay pantalla de resultados separada: `GameOver` hace de fin de run y desde ahí se abre la tienda.

---

## 2. Mapa de escena y arquitectura

### 2.1 Objetos raíz importantes de `Main Level Scene`

| Objeto | Componentes / contenido | Función |
| --- | --- | --- |
| `GameManager` | `GameFlow`, `RunTimer`, `RunResetter`, `SaveManager` | Flujo global, reloj, reset de run y guardado. |
| `EconomyManager` | `Wallet`, `UpgradeService`, `PerkService` | Dinero, mejoras permanentes y perks de run. |
| `RoutesManager` | `CityRouteManager`, `FareBoard`, `ReputationService`, `PassengerHandler` | Rutas, viajes, pasajeros y reputación. |
| `SoundManager` | `AudioManager` | Música de playlist y SFX. |
| `Canvas` | `ScreenManager`, `UIFlowController`, HUD y pantallas | Toda la UI. |
| `CM_ThirdPerson` | `CinemachineCamera`, `CinemachineThirdPersonFollow`, `CinemachineRotateWithFollowTarget`, `BusCameraFX` | Cámara de persecución del bus. |
| `'Encava '` | `Rigidbody`, `BoxCollider`, `BusMotor`, `BusGroundCheck`, `LookRotator`, `InputDebug`, `Interactor` desactivado, hijo `CameraTarget` | El bus jugable. |
| `BodyTilt Pivot` | `BusBodyTilt`, hijo visual | Inclinación visual del chasis. |
| `Objective_Arrow` | `WaypointArrow` | Flecha que apunta a la parada objetivo. |
| `Main Camera` | `CinemachineBrain` | Cámara real de Unity. |
| `CameraRig` | `CameraRigSwitcher`, `CursorStateSwitcher` | Rig de cámara y bloqueo/liberación del cursor. |
| `Dialogue` | `DialogueRunner` | Sistema de diálogo del Framework, montado pero no usado por el gameplay. |
| `TrackStreamer` | `RoadStreamer` **desactivado** y con referencias vacías | Sistema legado de carretera infinita; no se usa. |

La escena también contiene terreno, edificios, rampas, tráfico estático/decoración y cinco paradas bajo `----- PARADAS -----`.

### 2.2 Capas y tags

| Elemento | Valor |
| --- | --- |
| Capa `Player` | 6 (`'Encava '` está en esta capa y tiene tag `Player`). |
| Capa `Ground` | 7 (`BusGroundCheck.groundMask = 128`). |
| Capa `Interact` | 8 (`Interactor.mask = 256`, aunque el Interactor está desactivado). |
| Capa `UI` | 5. |
| Tags | `OutOfBox`, `Waypoint`, `Player`. |

**Requisito:** la carretera, rampas y superficies transitables deben estar en la capa `Ground` (7). Si no, los raycasts de `BusGroundCheck` no detectan suelo y el bus no acelera, no gira y cae.

### 2.3 Ensamblados

- El Framework usa `.asmdef` por módulo (`Framework.Core`, `Framework.Input`, `Framework.StateMachine`, `Framework.UI`, `Framework.Save`, etc.).
- El código de `Assets/_GameEncava` **no tiene asmdef**: compila en `Assembly-CSharp`.
- El juego referencia el Framework por ensamblados auto-referenciados.
- El bus usa `Unity.Cinemachine`, `Unity.TextMeshPro`, `UnityEngine.UI`, `Unity.InputSystem` y `DG.Tweening` (DOTween).

### 2.4 Flujo de eventos principal

```text
InputReader
   | Move / DashPressed / PausePressed
   v
BusMotor ------> BusSpeedChanged ------> SpeedWidget, BusCameraFX
   |                    |
   |                    +--------------> (audio/feedback futuro)
   +--> BusCrashed ---------------------> RunTimer (penalización)
   |
   +--> colisiones físicas

BusStop --BusArrivedAtStop--> FareBoard
                               |-- entrega --> FareDelivered --> Wallet
                               |                              --> RunTimer
                               |                              --> ReputationService
                               |                              --> PerkService
                               |                              --> CityRouteManager
                               |-- subida --> FaresChanged --> PassengersWidget

GameFlow --GameStateChanged--> UIFlowController, RunTimer, RunResetter, CityRouteManager
CityRouteManager --TargetDestinationChanged--> WaypointArrow
CityRouteManager --PickupStopsCountChanged / DropoffStopsCountChanged--> (sin widget montado)
```

Todos los eventos son `readonly struct`; `EventBus.Subscribe/Publish` exige `where T : struct`.

---

## 3. Módulo 0: núcleo del Framework

### 3.1 Qué aporta

| Pieza | Archivo | Uso en el juego |
| --- | --- | --- |
| `EventBus` | `_Frameworks/Core/EventBus.cs` | Comunicación desacoplada por structs. |
| `GameState` / `GameStateChanged` | `_Frameworks/Core/Events/GameStateChanged.cs` | Estados `Menu`, `Playing`, `Paused`, `GameOver`, `Shop`. |
| `InputReader` | `_Frameworks/Input/InputReader.cs` | Movimiento, dash/nitro, pausa. |
| `ScreenManager` / `UIScreen` | `_Frameworks/UI/` | Pila de pantallas con `CanvasGroup`. |
| `SaveManager` / `SaveRegistry` / `ISaveable` | `_Frameworks/Save/` | Guardado en `PlayerPrefs`. |

### 3.2 Input

`InputReader` es un `ScriptableObject` (`InputReader.asset`) que envuelve el asset `GameInput.inputactions`.

| Acción | Teclado / ratón | Mando |
| --- | --- | --- |
| `Move` | WASD / flechas | Stick izquierdo, D-pad, joystick, XR |
| `Look` | Ratón | Stick derecho |
| `Dash` (nitro) | `LeftShift` | Click del stick izquierdo |
| `Pause` | `Escape` | `Start` |
| `Jump`, `Interact`, `Attack`, `Crouch` | existen, pero el gameplay actual no las usa | — |

**Montaje necesario**

1. El asset `GameInput.inputactions` debe tener los mapas `Gameplay`, `UI` y `Common`.
2. Crear/asignar un `InputReader` con el campo `controls` apuntando a ese asset.
3. Asignar el mismo `InputReader` a `GameFlow`, `BusMotor`, `LookRotator` y `DialogueRunner`.
4. `GameFlow` habilita/deshabilita el mapa `Gameplay` al entrar/salir de `Playing`. El mapa `Common` (pausa) sigue activo durante la pausa.

### 3.3 Cómo se monta una pantalla UI

1. Crear un GameObject hijo del `Canvas` con `RectTransform`.
2. Añadir `CanvasGroup`.
3. Añadir `UIScreen` o una subclase (`MainMenuScreen`, `PauseScreen`, `ShopScreen`, etc.).
4. Añadirlo a la lista `screens` del `ScreenManager` (en `Canvas`).
5. Asignarlo en `UIFlowController` (`hudScreen`, `menuScreen`, `pauseScreen`, `gameOverScreen`, `shopScreen`).
6. Opcional: asignar `firstSelected` para que teclado/mando seleccionen un botón al abrir.

`ScreenManager.Awake` activa y oculta todas las pantallas registradas. `UIScreen` no usa `SetActive(false)` para poder seguir recibiendo eventos del `EventBus`.

---

## 4. Módulo 1: flujo de juego

### 4.1 `GameFlow`

Archivo: `Assets/_GameEncava/Flow/GameFlow.cs`. Está en `GameManager`.

| Campo | Valor actual |
| --- | --- |
| `input` | `InputReader.asset` |
| `startingState` | `Menu` (0) |

**Máquina de estados**

| Desde | Hacia | Condición |
| --- | --- | --- |
| `Menu` | `Playing` | `RequestStart()` |
| `Playing` | `Paused` | `RequestPause()` o `PausePressed` |
| `Playing` | `GameOver` | `RequestGameOver()` (lo llama `RunTimer`) |
| `Paused` | `Playing` | `RequestResume()` o `PausePressed` |
| `Paused` | `Menu` | `RequestMenu()` |
| `GameOver` | `Shop` | `RequestShop()` |
| `GameOver` | `Playing` | `RequestStart()` |
| `GameOver` | `Menu` | `RequestMenu()` |
| `Shop` | `Playing` | `RequestStart()` |
| `Shop` | `Menu` | `RequestMenu()` |

Al entrar en un estado, `GameFlow`:

1. Ajusta `Time.timeScale` (`0` en menú, pausa, game over y tienda; `1` en `Playing`).
2. Habilita o deshabilita el input de gameplay.
3. Limpia las banderas de transición.
4. Publica `GameStateChanged(previous, current)`.

`RequestShop()` además llama a `ShopScreen.ChangeContainersFirstTime()` para rellenar la tienda gratis antes de mostrarla.

**Montaje necesario**

- `GameFlow` en un objeto persistente de la escena (hoy `GameManager`).
- Asignar `InputReader`.
- Asignar los botones de UI a `RequestStart`, `RequestPause`, `RequestResume`, `RequestMenu`, `RequestShop`.
- `GameOver` se dispara desde `RunTimer` al llegar a cero; no hay otro consumidor de `RequestGameOver`.

> Nota: `GameFlow` llama a `FindAnyObjectByType<ShopScreen>()` sin comprobar `null`. Si no hay `ShopScreen` activo en la escena, `RequestShop()` lanzará una excepción. Ver documento de pendientes.

### 4.2 `RunTimer`

Archivo: `Assets/_GameEncava/Flow/RunTimer.cs`. Está en `GameManager`.

| Campo | Valor actual en escena | Comentario |
| --- | --- | --- |
| `flow` | `GameFlow` | Referencia directa. |
| `startTime` | **5** | El valor por defecto del script es 90, pero la escena tiene 5. |
| `crashPenalty` | 2 | Segundos que resta cada choque. |

**Funcionamiento**

- Al entrar en `Playing` desde un estado que no sea `Paused`, fija `remaining = startTime` y publica `TimeChanged`.
- Cada `FareDelivered` suma `BonusTime` (base 4 s × `TimeStat`).
- Cada `BusCrashed` resta `crashPenalty`.
- En `Update`, mientras `running`, resta `Time.deltaTime` y publica `TimeChanged` cada frame.
- Si `remaining <= 0`, deja de correr y llama a `flow.RequestGameOver()`.

**Montaje necesario**

- El objeto debe tener `RunTimer` y una referencia a `GameFlow`.
- Asignar un `startTime` coherente con el diseño (90 s es el valor de diseño; hoy está en 5 s).
- El HUD necesita un `TimerWidget` suscrito a `TimeChanged`.

### 4.3 `RunResetter`

Archivo: `Assets/_GameEncava/Flow/RunResetter.cs`. Está en `GameManager`.

Se suscribe a `GameStateChanged`. Cuando se entra en `Playing` y el estado anterior **no** es `Paused`, ejecuta `ResetRun()`:

1. Pone a cero la velocidad lineal y angular del `Rigidbody` del bus.
2. Coloca el bus en `startPosition` (`-118.16, 0.83, -144.42` en la escena). **No** resetea la rotación (la línea está comentada).
3. `FareBoard.ClearAll()`.
4. `CityRouteManager.InitCityRoutes()`.
5. `RoadStreamer.InitRoad()` si existe (hoy el `RoadStreamer` está desactivado y sin referencias).
6. `PerkService.ResetRunPerks()`.

**Montaje necesario**

- Referencias a `BusMotor`, `FareBoard`, `CityRouteManager`, `PerkService`; `RoadStreamer` es opcional.
- Asignar `startPosition` a un punto seguro de la ciudad.
- Si se quiere que el bus reaparezca mirando en una dirección concreta, añadir el reset de rotación.

---

## 5. Módulo 2: bus y conducción

### 5.1 Objeto `'Encava '`

| Componente | Configuración actual |
| --- | --- |
| `Transform` | Posición inicial `(-118.16, 0.83, -144.42)`. |
| `Rigidbody` | Masa 3, damping lineal 0, angular 0.05, gravedad activa, no kinematic, interpolación `Interpolate` (forzada en `Awake`), detección `Continuous` (forzada en `Awake`). |
| `BoxCollider` | Tamaño `(1.7, 1.721, 4.697)`, centro `(0, 0.956, 0.018)`, material físico asignado. |
| `BusMotor` | `config = BusConfig.asset`, `input = InputReader.asset`, `ground = BusGroundCheck`. |
| `BusGroundCheck` | 4 probes, `groundMask` 128 (`Ground`), `startHeight` 0.51, `reach` 0.75, pendiente máxima 45°, mínimo 2 ruedas, gracia 0.5 s. |
| `LookRotator` | `input`, `yawTarget` y `pitchTarget` = hijo `CameraTarget`, sensibilidad ratón 0.12, mando 150, pitch ±80. |
| `InputDebug` | Solo depuración. |
| `Interactor` | **Desactivado**; radio 2, máscara 256 (`Interact`). |
| Hijo `CameraTarget` | Posición local `(0, 1.8, 0)`. Es el objetivo de cámara y del `LookRotator`. |
| Hijo `BodyTilt Pivot` | Contiene el visual del bus y `BusBodyTilt`; rota el chasis sin mover el `Rigidbody`. |

El bus tiene tag `Player` y capa `Player` (6).

### 5.2 `BusConfig`

Archivo: `Assets/_GameEncava/Bus/BusConfig.asset`. Es un `ScriptableObject` de solo lectura en ejecución.

| Campo | Valor actual | Uso |
| --- | --- | --- |
| `maxSpeed` | 50 m/s (180 km/h) | Tope normal. |
| `boostSpeed` | 20 m/s (72 km/h) | **Tope durante el boost; actualmente menor que `maxSpeed`.** |
| `acceleration` | 10 m/s² | Aceleración base. |
| `brakeDeceleration` | 30 m/s² | Freno activo. |
| `coastDeceleration` | 3 m/s² | Pérdida de velocidad al soltar. |
| `reverseSpeed` | 8 m/s | Velocidad máxima en reversa. |
| `reverseAcceleration` | 6 m/s² | Aceleración en reversa. |
| `boostDuration` | 1.5 s | Duración del boost. |
| `boostCooldown` | 4 s | Recarga base; se divide por el stat `BoostCooldown`. |
| `accelerationBySpeed` | (0,1), (0.6,0.55), (1,0.15) | Curva que reduce la aceleración al acercarse al tope. |
| `wheelBase` | 5.5 m | Distancia entre ejes del modelo de bicicleta. |
| `maxSteerAngle` | 28° | Giro máximo a baja velocidad. |
| `maxSteerAngleAtTopSpeed` | 7° | Giro máximo a velocidad tope. |
| `steerAngleRate` | 60°/s | Velocidad del volante. |
| `steerReturnRate` | 90°/s | Retorno al centro. |
| `gripAcceleration` | 40 m/s² | Eliminación del deslizamiento lateral. |
| `yawResponse` | 6 rad/s² | Respuesta de giro del chasis. |
| `terrainAlignSpeed` | 20 | Suavizado de alineación con la pendiente. |
| `crashImpactThreshold` | 6 m/s | Impacto mínimo para contar choque. |
| `invulnerability` | 1.2 s | Tiempo sin repetir choque. |
| `rollPerAccel` | 0.6 | Inclinación lateral visual por aceleración lateral. |
| `pitchPerAccel` | 0.4 | Cabeceo visual por aceleración longitudinal. |

### 5.3 `BusStats`

Archivo: `Assets/_GameEncava/Bus/BusStats.cs`.

`StatType`: `MaxSpeed`, `Acceleration`, `BrakeForce`, `Handling`, `BoostSpeed`, `BoostCooldown`, `Capacity`, `FareMultiplier`, `TimeBonus`, `Armor`.

Cada fuente (una mejora, un perk, etc.) registra su multiplicador con `Set(source, stat, multiplier)`. `Get(stat, baseValue)` multiplica **todos** los modificadores activos:

```text
valorFinal = baseValue * multiplicadorFuente1 * multiplicadorFuente2 * ...
```

Esto es importante: las mejoras y los perks se acumulan de forma multiplicativa, no aditiva.

### 5.4 `BusMotor`

Archivo: `Assets/_GameEncava/Bus/BusMotor.cs`.

- **Un solo escritor de velocidad:** el `Rigidbody` se lee para calcular velocidad real y se escribe una sola vez al final de `FixedUpdate`.
- **Dirección tipo bicicleta:** `yaw = speed / wheelBase * tan(steerAngle)`. En reversa el giro se invierte solo porque `speed` es negativa.
- **Aceleración con curva:** la aceleración se multiplica por `accelerationBySpeed` según `speed / max`.
- **Freno/reversa:** `Move.y < 0` frena si el bus avanza y luego acelera en reversa.
- **Agarre:** elimina el deslizamiento lateral a `gripAcceleration * Handling`.
- **Suelo:** si `BusGroundCheck.IsGrounded`, sigue la normal y alinea la rotación con la pendiente; en el aire mantiene la gravedad.
- **Boost:** `DashPressed` activa `boostDuration`; el cooldown se divide por `Stats.Get(BoostCooldown)`. Mientras dura, el tope es `Stats.Get(BoostSpeed, config.boostSpeed)`.
- **Choque:** `OnCollisionEnter` ignora contactos con normal vertical > 0.7 (suelo), exige impacto ≥ `crashImpactThreshold * Armor`, activa invulnerabilidad y publica `BusCrashed(impact)`.
- **Eventos:** publica `BusSpeedChanged(abs(speed), normalMax)` cuando cambia más de 0.25 m/s.
- **Datos visuales:** calcula `BodyRoll` y `BodyPitch` para `BusBodyTilt`.

### 5.5 `BusGroundCheck`

Archivo: `Assets/_GameEncava/Bus/BusGroundCheck.cs`.

- Lanza un `Physics.Raycast` desde cada probe, desde `probe.position + up * startHeight`, hacia abajo, con longitud `startHeight + reach`.
- Filtra por `groundMask` (128 = capa `Ground`) e ignora triggers.
- Calcula normal promedio, ángulo de pendiente, número de ruedas en suelo y `GroundPitch` entre eje delantero y trasero.
- `IsGrounded` exige al menos `minWheelsGrounded` ruedas y pendiente ≤ `maxSlopeAngle`; mantiene una gracia de `groundedGrace` para baches.
- Se llama desde `BusMotor.FixedUpdate` mediante `ground.Refresh()`.

**Montaje necesario**

- Al menos 2 `Transform` en `probes`, situados en las ruedas.
- La máscara debe incluir la capa del suelo.
- El bus debe tener `Rigidbody` y collider.
- Los probes deben estar por encima del punto de contacto para que el rayo alcance el suelo.

### 5.6 `BusBodyTilt`

Archivo: `Assets/_GameEncava/Bus/BusBodyTilt.cs`. Está en `BodyTilt Pivot`, hijo del bus.

- Toma `BusMotor.BodyRoll` y `BodyPitch`, los limita a `maxDynamicAngle` (6°) y los combina con `GroundPitch` (máximo 35°) suavizado.
- Aplica la rotación local al pivot visual, no al `Rigidbody`.
- En el aire vuelve suavemente a la inclinación neutra.

**Montaje necesario**

- El pivot debe ser hijo del bus, con el visual dentro.
- Asignar `bus`.
- No poner el `Rigidbody` en el pivot: debe seguir en el objeto raíz.

### 5.7 Cómo probar el módulo

- Acelerar con `W`/stick y comprobar que la velocidad sube con curva y no de golpe.
- Girar con `A`/`D` y ver que el bus describe una curva de bicicleta, no un giro instantáneo.
- Frenar con `S`; soltar y comprobar la inercia.
- Pulsar `LeftShift` y comprobar el boost (hoy el tope baja a 20 m/s: ver pendientes).
- Chocar contra un edificio a velocidad y comprobar `BusCrashed` + penalización de tiempo.
- Subir una rampa y comprobar que el bus se alinea y no atraviesa el suelo.

---

## 6. Módulo 3: cámara y presentación

### 6.1 Cámara de persecución

`CM_ThirdPerson` contiene:

- `CinemachineCamera`: FOV base 84.66, `TrackingTarget` = `CameraTarget` (hijo del bus), `LookAtTarget` vacío.
- `CinemachineThirdPersonFollow`: distancia 4, `ShoulderOffset` `(0, 0.5, 0)`, `VerticalArmLength` 0.4, `CameraSide` 1, damping `(0.1, 0.5, 0.3)`, evasión de obstáculos activa (máscara 469, ignora tag `Player`, radio 0.2).
- `CinemachineRotateWithFollowTarget`: damping 0.
- `BusCameraFX`: `extraFov` 15; escucha `BusSpeedChanged` y ajusta el FOV de forma suave con `1 - exp(-6 * dt)` sin usar `timeScale`.

`Main Camera` tiene el `CinemachineBrain`.

`LookRotator` está en el bus y usa el `InputReader` para rotar `CameraTarget` (yaw/pitch) con ratón o stick derecho. Permite mirar alrededor sin rotar el chasis.

### 6.2 Montaje necesario

- `Main Camera` con `CinemachineBrain`.
- `CinemachineCamera` con `TrackingTarget` apuntando a un hijo del bus (`CameraTarget`).
- `CinemachineThirdPersonFollow` para la distancia y la evasión de obstáculos.
- `BusCameraFX` en la misma cámara o en un objeto que tenga la referencia `cam`.
- Si se usa `LookRotator`, asignar `yawTarget` y `pitchTarget` al mismo `CameraTarget`.

### 6.3 2.5D / billboards

`Billboard.cs` existe (`Assets/_GameEncava/Visual25D`), pero **no está montado en la escena**. El juego actual es 3D con cámara en perspectiva; si se quiere un acabado 2.5D, hay que:

1. Crear un hijo `Visual` con `SpriteRenderer` en cada vehículo/prop.
2. Añadir `Billboard` a ese hijo.
3. Ajustar `Pixels Per Unit`, `Filter Mode` y `Sorting Layers`.
4. Mantener la lógica y los colliders en 3D.

`BusSpriteSteering` y `BusWheelController` son legado y no están en la escena.

---

## 7. Módulo 4: rutas, paradas y pasajeros

### 7.1 `CityRouteManager`

Archivo: `Assets/_GameEncava/Routes/CityRouteManager.cs`. Está en `RoutesManager`.

| Campo | Valor actual |
| --- | --- |
| `cityStops` | 5 referencias a instancias de `Parada Terminal.prefab`. |
| `fareBoard` | `FareBoard` de `RoutesManager`. |
| `initialActiveCalls` | 2 |
| `maxActiveCalls` | 3 |
| `parSpeed` | 16 m/s |
| `minPassengers` / `maxPassengers` | 1 / 4 |
| `spawnIntervalRange` | (3, 8) s |
| `difficultyInterval` | 60 s |

**Funcionamiento**

- `Awake`: limpia nulos/duplicados de la lista, asigna índices `1..N` a las paradas y las registra en `stopsByIndex`. Si la lista está vacía, busca todas las `BusStop` de la escena.
- `Start` e `InitCityRoutes`: reinician tiempo total, dificultad, agenda de spawn, estados visuales, `FareBoard` y generan `initialActiveCalls` viajes.
- `Update`: aumenta `totalPlayTime`; cada `difficultyInterval` sube el máximo de llamadas hasta `maxActiveCalls`; si hay menos viajes esperando que el máximo, genera uno nuevo cada `spawnIntervalRange`.
- `GenerateNewCall`: elige origen y destino distintos, calcula distancia euclidiana × 1.3 (factor de trazado urbano), `ParTime = distancia / parSpeed`, pasajeros aleatorios 1..4 y añade un `Fare` a `FareBoard`.
- `RefreshStopVisuals`: activa/desactiva los indicadores de pickup/dropoff de cada parada.
- `PublishCounts`: publica `PickupStopsCountChanged` y `DropoffStopsCountChanged`.
- `UpdateWaypointObjective`: si hay pasajeros a bordo, apunta a la primera parada de bajada; si no, a la primera parada de recogida; si no hay nada, publica “Sin Ruta”.

**Montaje necesario**

- Al menos 2 `BusStop` en la escena; con menos, avisa y no genera viajes.
- Asignar las 5 paradas a `cityStops` (o dejar la lista vacía para autodescubrirlas).
- Asignar `FareBoard`.
- Los índices se asignan en runtime; no dependen del `stopIndex` del prefab.

### 7.2 `BusStop` y prefab `Parada Terminal`

Archivo: `Assets/_GameEncava/Routes/BusStop.cs`. Prefab: `Assets/_GameEncava/Routes/Parada Terminal.prefab`.

- Requiere un `Collider` en el mismo GameObject.
- El prefab usa un `BoxCollider` **Is Trigger** de tamaño 1×1×1 en la raíz.
- Campos del prefab: `stopIndex = 0`, `stopName = "Calle del Hambre"`, `maxEnterSpeed = 8`, `dwellTime = 0.5`, referencias a indicadores de pickup/dropoff.
- `OnTriggerEnter` guarda el `BusMotor`; `OnTriggerExit` lo limpia.
- En `Update`, si el bus está dentro y `ForwardSpeed <= maxEnterSpeed`, acumula `dwellTime`; al completarlo publica `BusArrivedAtStop(stopIndex)` una vez por visita.
- `SetState(hasPickup, hasDropoff)` activa/desactiva los indicadores visuales.

**Montaje necesario**

1. Crear un GameObject con `BoxCollider` trigger que cubra la zona de parada.
2. Añadir `BusStop`.
3. Asignar `indicatorPickup` e `indicatorDropoff` (opcional, pero sin ellos no hay feedback visual).
4. Colocar el trigger junto a la carretera, accesible al bus.
5. Instanciar el prefab 5 veces; `CityRouteManager` sobrescribe los índices.

> Las cinco instancias conservan `stopName = "Calle del Hambre"` porque no se sobrescribe en la escena. Si se asignan etiquetas al `WaypointArrow`, todas mostrarán el mismo nombre.

### 7.3 `Fare` y `FareBoard`

`Fare` (`Routes/Fare.cs`) es una clase serializable:

| Campo | Significado |
| --- | --- |
| `Origin` | Índice de parada de recogida. |
| `Destination` | Índice de parada de entrega. |
| `Passengers` | Tamaño del grupo (1..4). |
| `Distance` | Metros estimados (con factor 1.3). |
| `ParTime` | Segundos “justos” de viaje. |
| `PickedAt` | `Time.time` cuando subió; `-1` mientras espera. |

`FareBoard` (`Routes/FareBoard.cs`) está en `RoutesManager`:

| Campo | Valor actual |
| --- | --- |
| `bus` | Vacío; se autodescubre con `FindFirstObjectByType<BusMotor>()`. |
| `reputation` | `ReputationService`. |
| `baseCapacity` | 10 |
| `baseBonusTime` | 4 s |

**Al recibir `BusArrivedAtStop`:**

1. **Bajada:** recorre `onboard` de atrás hacia delante; si `Destination == stop`, calcula recompensa y bonus, lo quita y publica `FareDelivered(origin, destination, passengers, reward, bonus, ratio)`.
2. **Subida:** calcula `free = Capacity - Count(onboard)`; recorre `waiting`; si `Origin == stop` y el grupo cabe entero, lo pasa a `onboard`, le pone `PickedAt = Time.time`, lo quita de `waiting` y descuenta capacidad.
3. Publica `FaresChanged(Count(onboard), Capacity)`.

`Capacity = round(bus.Stats.Get(Capacity, baseCapacity))`. Con `baseCapacity = 10` y mejoras multiplicativas, la capacidad puede crecer mucho.

**Reglas actuales**

- Un grupo no puede subir si no cabe entero.
- No se descartan viajes de paradas ya pasadas; se quedan esperando hasta que el jugador vuelva.
- No hay timeout de pasajeros.

### 7.4 `FareCalculator`

Archivo: `Assets/_GameEncava/Routes/FareCalculator.cs`.

```text
elapsed      = max(now - PickedAt, 0.01)
timeRatio    = ParTime / elapsed          // >1 = antes del tiempo justo
timeFactor   = clamp(timeRatio, 0.4, 1.6)
basePay      = Distance * Passengers * 0.1
reward       = basePay * timeFactor * FareMultiplier * ReputationMultiplier
```

- `RatePerMeterPerPassenger = 0.1`.
- `ReputationMultiplier = 1 + (nivelParada - 1) * 0.15`.
- El tiempo se mide con `Time.time` (escala de tiempo normal durante `Playing`).

**Ejemplo:** viaje de 300 m, 3 pasajeros, `ParTime = 300 * 1.3 / 16 = 24.4 s`.

- `basePay = 300 * 3 * 0.1 = 90`.
- Llegando en 24.4 s: `timeFactor ≈ 1` → 90.
- Llegando en 15 s: `timeFactor ≈ 1.6` → 144.
- Llegando en 60 s: `timeFactor ≈ 0.4` → 36.

### 7.5 `ReputationService`

Archivo: `Assets/_GameEncava/Routes/ReputationService.cs`. Está en `RoutesManager` y es `ISaveable` (`SaveId = "game.reputation"`).

| Campo | Valor |
| --- | --- |
| `pointsPerLevel` | 100 |
| `onTimeReputationGain` | 25 |
| `lateReputationLoss` | 15 |

- Escucha `FareDelivered`.
- Usa `e.OriginStop` como parada afectada.
- Si `TimeRatio >= 1`: suma `25 * clamp(TimeRatio, 1, 1.5)`.
- Si `TimeRatio < 1`: resta `15 * (1 - TimeRatio)`.
- Sube/baja niveles al cruzar 100 puntos; el nivel mínimo es 1.
- `GetReputationMultiplier(stop)` = `1 + (nivel - 1) * 0.15`.
- Publica `StopReputationChanged(stop, level, points)`, pero **no hay widget que lo escuche**.
- `ResetForNewRun()` está vacío: la reputación no se reinicia entre runs.

> Detalle de diseño: la reputación se acumula en la parada de **origen**, no en la de destino. `FareBoard` también usa `f.Origin` para el multiplicador de recompensa. Ver documento de pendientes.

### 7.6 `WaypointArrow`

Archivo: `Assets/_GameEncava/UI/WaypointArrow.cs`. Está en `Objective_Arrow`.

- Escucha `TargetDestinationChanged`.
- Activa/desactiva `arrowVisual`.
- Si hay etiquetas, muestra `DESTINO: nombre` o `PASAJEROS EN: nombre`.
- En `LateUpdate`, se coloca sobre el bus (`heightOffset = 3.5`), apunta horizontalmente al objetivo y muestra la distancia.
- Si hay `arrowRenderer`, cambia el color (verde pickup, amarillo dropoff).

**Valores actuales en escena:** `labelDistance` y `labelStopName` están vacíos, `arrowRenderer` vacío. Por eso solo se ve la flecha, sin texto ni color.

**Montaje necesario**

- Asignar `busTransform` (o dejar que lo autodescubra).
- Asignar `arrowVisual` (hijo que se muestra/oculta).
- Asignar `labelDistance` y `labelStopName` si se quieren textos.
- Asignar `arrowRenderer` si se quiere cambiar el color.

### 7.7 Eventos de conteo

`CityRouteManager.PublishCounts()` publica:

- `PickupStopsCountChanged(paradasConRecogida, pasajerosEsperando)`.
- `DropoffStopsCountChanged(paradasDeBajada, pasajerosABordo)`.

`CityStopsWidget` existe y sabe escucharlos, pero **no está en la escena**. Es el widget que falta para mostrar “paradas por recoger / por entregar”.

---

## 8. Módulo 5: economía, mejoras y tienda

### 8.1 `Wallet`

Archivo: `Assets/_GameEncava/Economy/Wallet.cs`. Está en `EconomyManager`.

| Campo | Valor actual |
| --- | --- |
| `startingMoney` | 500 |
| `SaveId` | `game.wallet` |

- `Awake` fija `Money = startingMoney`.
- Escucha `FareDelivered` y suma `Mathf.RoundToInt(e.Reward)`.
- Publica `MoneyChanged(Money)` al cambiar y en `Start`.
- `TrySpend(amount)` devuelve `true` si `amount <= 0` o si hay dinero; descuenta y publica.
- `AddMoney` existe pero no se usa.
- `Capture/Restore` guardan el dinero en JSON.

### 8.2 `UpgradeData` y `UpgradeService`

`UpgradeData` (`Economy/UpgradeData.cs`) es un `ScriptableObject`:

```text
CostFor(level)       = round(baseCost * costGrowth^level)
MultiplierFor(level) = 1 + bonusPerLevel * level
```

`UpgradeService` (`Economy/UpgradeService.cs`) está en `EconomyManager`:

| Campo | Contenido |
| --- | --- |
| `catalog` | 6 assets `UD - ...` |
| `bus` | `BusMotor` |
| `wallet` | `Wallet` |
| `SaveId` | `game.upgrades` |

- `Start` llama a `ApplyAll()`, que aplica el multiplicador de cada mejora según su nivel actual.
- `TryBuy(u)`: comprueba nivel máximo, gasta `CostFor(level)`, sube el nivel, aplica `MultiplierFor(nextLevel)` con la mejora como dueño y publica `UpgradeBought(u, nextLevel)`.
- `ReturnRandomUpgradeDataArray(3)`: elige 3 mejoras al azar e intenta evitar duplicados (hasta 10 intentos por hueco). Puede devolver duplicados si no encuentra una opción distinta.
- `Capture/Restore` guardan `ids` y `levels`.

### 8.3 Catálogo actual

| Asset | `id` | Stat | `bonusPerLevel` | `maxLevel` | `baseCost` | `costGrowth` |
| --- | --- | --- | --- | --- | --- | --- |
| `UD - Accel` | `acceleration_plus` | `Acceleration` (1) | 1 | 6 | 100 | 3 |
| `UD - Capacity` | `capacity_plus` | `Capacity` (6) | 5 | 6 | 100 | 2 |
| `UD - VEL` | `top_speed` | `MaxSpeed` (0) | 10 | 6 | 100 | 2 |
| `UD- Brake` | `Freno` | `BrakeForce` (2) | 1.1 | 6 | 100 | 2 |
| `UD- Handling` | `manejo` | `Handling` (3) | 4 | 6 | 100 | 2 |
| `UD- Time` | `tiempo` | `TimeBonus` (8) | 3 | 6 | 100 | 2 |

**Consecuencias numéricas actuales**

- `MultiplierFor(1)` en `UD - VEL` = 11 → la velocidad máxima pasa de 50 a 550 m/s.
- `MultiplierFor(1)` en `UD - Capacity` = 6 → la capacidad pasa de 10 a 60.
- `MultiplierFor(1)` en `UD - Accel` = 2 → el doble de aceleración.
- `MultiplierFor(1)` en `UD- Handling` = 5 → cinco veces el agarre.
- `UD- Time` nivel 1 = 4 → el bonus base de 4 s pasa a 16 s.
- `UD - Accel` con `costGrowth = 3`: 100, 300, 900, 2700, 8100, 24300.

Estos valores están pensados para revisarse; ver documento de pendientes.

### 8.4 `ShopScreen` y `UpgradeContainer`

`ShopScreen` (`UI/ShopScreen.cs`) está en `Shop_Screen`:

| Campo | Valor |
| --- | --- |
| `upgradeService` | `UpgradeService` |
| `wallet` | `Wallet` |
| `flow` | `GameFlow` |
| `moneyLabel` | Etiqueta del dinero de la tienda |
| `containers` | 3 `UpgradeContainer` (hijos de `PostIts`) |
| `refreshButton` | Botón `Refresh` |
| `refreshCost` | 3 |

- `RefreshContainers(cost = 1)` gasta `refreshCost * cost`; si no hay dinero, no hace nada.
- `ChangeContainersFirstTime()` llama a `RefreshContainers(0)` (gratis). La usa `GameFlow.RequestShop()`.
- `RefreshContainers` pide 3 mejoras aleatorias y llama a `SetContainer(data, level)` en cada contenedor.
- `BuyUpgrade(u)` delega en `UpgradeService.TryBuy`.
- `OnShown` refresca el dinero y se suscribe a `MoneyChanged` y `UpgradeBought`; `OnHidden` se desuscribe.

`UpgradeContainer` (`Ed/UpgradeContainer.cs`):

- Campos: `bg` (Image), `colors` (array de colores), `title`, `description`, `cost`, `baseLevel`, `newLevel`, `baseBonus`, `newBonus`, `selec` (Button).
- `Awake` enlaza `selec.onClick` a `OnButton`.
- `SetContainer` rellena textos, asigna el `UpgradeData`, elige un color aleatorio y reactiva el botón.
- Al comprar, si `TryBuy` devuelve `true`, desactiva el botón.
- Muestra los multiplicadores como número bruto (`11`, `6`, etc.), no como porcentaje.

**Montaje necesario**

- El `Shop_Screen` debe tener `CanvasGroup` y `ShopScreen` (subclase de `UIScreen`).
- Asignar los 3 `UpgradeContainer`, el botón de refresco, la etiqueta de dinero y los servicios.
- Cada `UpgradeContainer` necesita sus `TMP_Text`, `Image`, `Button` y al menos un color en `colors`.
- El botón de refresco debe llamar a `ChangeContainers` (UnityEvent) o a `RefreshContainers`.
- El botón de iniciar run debe llamar a `GameFlow.RequestStart`.

---

## 9. Módulo 6: perks de run

### 9.1 `PerkData`

Archivo: `Assets/_GameEncava/Economy/PerkData.cs`.

```text
id, displayName, description, stat (StatType), multiplier
```

Es un `ScriptableObject` con menú `GameEncava/Perk`.

### 9.2 `PerkService`

Archivo: `Assets/_GameEncava/Economy/PerkService.cs`. Está en `EconomyManager`.

| Campo | Valor actual |
| --- | --- |
| `perkPool` | 1 asset: `Perk - SpeedBoost` |
| `deliveriesPerPerk` | 3 |
| `bus` | `BusMotor` |

- Escucha `FareDelivered`; cada 3 entregas llama a `OfferPerks()`.
- `OfferPerks` baraja el pool, toma hasta 3 y publica `PerkOffered(choices)`.
- `SelectPerk(perk)` añade el perk a `activePerks` y aplica `bus.Stats.Set(perk, perk.stat, perk.multiplier)`.
- `ResetRunPerks()` limpia los modificadores de los perks activos y vacía la lista.

### 9.3 Estado actual

- El pool tiene un solo perk: `Perk - SpeedBoost` (`id = speed_boost`, `stat = BoostSpeed` (4), `multiplier = 1.2`, nombre “Merengue Malandro”).
- **No hay ningún suscriptor de `PerkOffered`**: no se muestra la elección, no se pausa el juego y `SelectPerk` nunca se llama desde la UI.
- Por tanto, el sistema está **Parcial**: la lógica existe, pero no se puede jugar.

### 9.4 Montaje necesario para terminarlo

1. Crear una pantalla o panel de selección de perks (3 botones).
2. Suscribirse a `PerkOffered` y mostrar `choices`.
3. Al pulsar una opción, llamar a `PerkService.SelectPerk(choice)`.
4. Pausar el juego (`GameFlow.RequestPause()` o un estado específico) mientras se elige.
5. Añadir más `PerkData` al `perkPool` para que haya variedad real.
6. Decidir si los perks se ofrecen cada 3 entregas (actual) o al final de la run (diseño anterior).

---

## 10. Módulo 7: UI, HUD y pantallas

### 10.1 Jerarquía del Canvas

```text
Canvas
  HUD
    FondoKM / SpeedWidget
    fondoDinero / MoneyWidget, MoneyWidget (1)
    FondoTiempo / TimerWidget, PassengersWidget
    ScoreLabel / ScoreWidget
    InteracPromt Label / InteractPromt Background, InteractPromt Text
    Dialogue Panel / DialogueUI, textos y botones
    MediaPlayer / prev, PlayPause, next
  MainMenuScreen
  PauseScreen
  GameOverScreen
  Shop_Screen
    Upgrade_Screen
      Locker / PostIts (3 UpgradeContainer)
      Refresh
      Title / Logo / Shop_StartRunButton
      mONEY / MoneyLabel, MoneyLabel (1)
```

Todas las pantallas tienen `CanvasGroup` y `UIScreen` (o subclase). `HUD` y `GameOverScreen` usan `UIScreen` base; `MainMenuScreen` usa `MainMenuScreen`; `PauseScreen` usa `PauseScreen`; `Shop_Screen` usa `ShopScreen`.

### 10.2 Widgets del HUD

| Widget | Evento | Texto actual |
| --- | --- | --- |
| `SpeedWidget` | `BusSpeedChanged` | `km/h` (`speed * 3.6`). |
| `MoneyWidget` | `MoneyChanged` | `$` con separador de miles. |
| `TimerWidget` | `TimeChanged` | `MM:SS`. |
| `PassengersWidget` | `FaresChanged` | `Onboard / Capacity`. |
| `ScoreWidget` | `ScoreChanged` | `Puntos: N`. |
| `InteractPromtWidget` | `InteractPromptChanged` | Prompt contextual. |
| `DialogueUI` | eventos de diálogo | Panel de diálogo. |

**Problemas de montaje actuales**

- `ScoreWidget` existe, pero ningún sistema de gameplay publica `ScoreChanged`; solo `UITestPublisher` lo hace desde el menú de contexto. El marcador no representa la partida.
- `CityStopsWidget` no está en la escena; los eventos de conteo se publican pero no se muestran.
- No hay widget de reputación (`StopReputationChanged` no tiene consumidor).
- Hay dos `InteractPromtWidget` con las mismas referencias de label/background; es redundante.

### 10.3 Botones cableados

| Botón | Acción |
| --- | --- |
| `MainMenuScreen/Button` | `GameFlow.RequestStart` |
| `PauseScreen/Button` | `GameFlow.RequestResume` |
| `PauseScreen/Button (1)` | `GameFlow.RequestMenu` |
| `GameOverScreen/GameOver_RetryButton` | `GameFlow.RequestStart` |
| `GameOverScreen/GameOver_ShopButton` | `GameFlow.RequestShop` |
| `Shop_Screen/Shop_StartRunButton` | `GameFlow.RequestStart` |
| `Shop_Screen/Refresh` | `ShopScreen.ChangeContainers` (script) |
| `MediaPlayer/prev`, `PlayPause`, `next` | `MediaPlayer` (script) |

**Faltan botones** para volver al menú desde `GameOver` y desde `Shop`, aunque la FSM tiene transiciones `GameOver -> Menu` y `Shop -> Menu`. También falta un botón de salir del juego.

### 10.4 `UIFlowController`

Archivo: `Assets/_GameEncava/UI/UIFlowController.cs`. Está en `Canvas`.

| Referencia | Pantalla |
| --- | --- |
| `screens` | `ScreenManager` del Canvas |
| `hudScreen` | `HUD` |
| `menuScreen` | `MainMenuScreen` |
| `pauseScreen` | `PauseScreen` |
| `gameOverScreen` | `GameOverScreen` |
| `shopScreen` | `Shop_Screen` |

- En `Start`, aplica el estado actual de `GameFlow` (o `Menu` si no lo encuentra).
- En cada `GameStateChanged`:
  - `Menu`: limpia y muestra el menú.
  - `Playing`: si venía de `Paused`, hace `Pop()` de la pausa; si no, limpia y muestra el HUD.
  - `Paused`: apila la pausa sobre el HUD sin ocultarlo.
  - `GameOver`: limpia y muestra `GameOverScreen`.
  - `Shop`: limpia y muestra `Shop_Screen`.

### 10.5 Montaje de un widget nuevo

1. Crear el script heredando `EventWidget<TEvento>`.
2. Añadirlo a un GameObject que **no se desactive** (el widget se desuscribe en `OnDisable`).
3. Asignar la etiqueta TMP.
4. Añadirlo al HUD o a la pantalla correspondiente.
5. Asegurarse de que el evento se publica en el momento correcto.

---

## 11. Módulo 8: audio y música

### 11.1 `AudioManager`

Archivo: `Assets/_GameEncava/Ed/AudioManager.cs`. Está en `SoundManager`.

- `Awake` asigna `instance = this` y llama a `SetupAudios()`.
- `SetupAudios` crea un `AudioSource` por cada `Sound` de `sounds` y de `playlist`.
- `Sound` contiene `name`, `clip`, `volume`, `pitch`, `isLoop`, `isPlayAwake`, `author`, `songName`.
- **Selección aleatoria por partida:** `StartPlaylistRandom()` elige un índice aleatorio distinto del actual (`UnityEngine.Random.Range`) y lo reproduce con crossfade si ya había una canción sonando; si no, usa `PlayCurrentPlaylist()`. Así cada partida empieza con una canción diferente.
- **Inicio seguro:** `GameFlow.Start()` arranca la primera canción aleatoria solo si ninguna está sonando (`IsPlaylistPlaying()`), sin depender del orden de `Awake` entre objetos.
- **Cambio al iniciar run:** `GameFlow.Enter()` llama a `StartPlaylistRandom()` cada vez que se entra en `Playing` desde una run nueva (`Menu`, `Shop`, `GameOver`), pero **no** al reanudar desde `Paused` ni al cerrar `PerkSelection`.
- **Siguiente/anterior:** `NextSongButton`/`PrevSongButton` recorren la playlist en orden con módulo (wrap-around) desde el índice actual, también aleatorio. Requieren al menos 2 canciones; con menos, no hacen nada.
- **Sin solapamiento:** `FadePlaylist`, `PlayCurrentPlaylist` y `StartPlaylistRandom` cancelan tweens pendientes con `DOTween.Kill` y ponen el volumen a 0 antes del fade-in, evitando que dos canciones suenen a la vez.
- `StartPlaylist(index)` sigue disponible para forzar una canción concreta; valida playlist vacía y clampea el índice.
- `IsPlaylistPlaying()` indica si alguna fuente de la playlist está sonando (útil para el arranque y para depuración).
- `MediaPlayer` (en el Canvas) enlaza `prev`, `next` y `playpause` a `PrevSongButton`, `NextSongButton` y `PlayPauseButton`; los botones operan sobre el índice aleatorio actual y siguen la cola de la playlist.
- `fadeTransition = 1.5 s` controla el crossfade de DOTween.

### 11.2 Playlist actual

| Índice | Nombre | Canción | Autor |
| --- | --- | --- | --- |
| 0 | `merengue1` | Otro día | Segundo Proyecto |
| 1 | `merengue2` | Huele Huele | Pandy & Sapo |
| 2 | `reggaeton1` | Te volví a ver (Remix) | Good Bunny |
| 3 | `bachata1` | Embrujado | Rey Rosales |
| 4 | `bachata2` | Viviendo la vida | Pixel Playa |
| 5 | `latin1` | Detallazo | Oscar del Tigre |
| 6 | `latin2` | Quimbara-Cumbara | Seria Cross |

Todas están en bucle. `latin2` usa el mismo `AudioClip` que `latin1` (mismo GUID), así que suena la misma canción con otro nombre.

### 11.3 SFX

- `sounds` está **vacío** en la escena.
- No hay ninguna llamada a `PlaySFX`, `Play`, `StopSFX`, etc. desde el gameplay.
- Por tanto, choques, entregas, boost y UI no tienen sonido.

**Montaje necesario para audio de gameplay**

1. Añadir entradas a `sounds` con `name` y `clip` (por ejemplo `crash`, `deliver`, `boost`, `click`).
2. Suscribirse a `BusCrashed`, `FareDelivered`, `UpgradeBought` y eventos de UI para llamar a `AudioManager.instance.PlaySFX("...")`.
3. Asegurar que `AudioManager.instance` existe antes de `GameFlow.Awake` (orden de ejecución o `null` check).
4. Opcional: usar `AudioMixer` para separar música/SFX y exponer volumen.

---

## 12. Módulo 9: guardado y persistencia

### 12.1 Piezas

| Pieza | Archivo | Función |
| --- | --- | --- |
| `ISaveable` | `_Frameworks/Save/ISaveable.cs` | `SaveId`, `Capture()`, `Restore(json)`. |
| `SaveRegistry` | `_Frameworks/Save/SaveRegistry.cs` | Registro estático de `ISaveable`. |
| `SaveManager` | `_Frameworks/Save/SaveManager.cs` | Guarda/carga todos los registrados en `PlayerPrefs`. |
| `GameSaved` / `GameLoaded` | `_Frameworks/Save/SaveEvents.cs` | Eventos de confirmación. |

`SaveManager` está en `GameManager`; usa la clave `SuperBusRacing_SaveSlot_0` por defecto y `DontDestroyOnLoad`.

### 12.2 `ISaveable` actuales

| Componente | `SaveId` | Datos |
| --- | --- | --- |
| `Wallet` | `game.wallet` | Dinero. |
| `UpgradeService` | `game.upgrades` | IDs y niveles de mejoras. |
| `ReputationService` | `game.reputation` | Índices, niveles y puntos de reputación. |

### 12.3 Estado real

**El sistema está montado, pero no se usa.** No hay ninguna llamada a `SaveManager.Save()` ni a `SaveManager.Load()` en todo el proyecto. Los componentes se registran y saben capturar/restaurar, pero nadie dispara el guardado ni la carga.

Consecuencias:

- Al cerrar y abrir el juego, el dinero vuelve a 500.
- Las mejoras compradas se pierden.
- La reputación se pierde.
- Durante una misma sesión, el dinero, las mejoras y la reputación sí se mantienen entre runs porque la escena no se recarga.

### 12.4 Montaje necesario para activarlo

1. Añadir un `SaveController` (o llamadas desde `GameFlow`) que:
   - En `Start`, espere a que todos los `OnEnable` se hayan ejecutado y llame a `SaveManager.Instance.Load()`.
   - Guarde al entrar en `GameOver` o `Shop` (y opcionalmente cada compra/entrega).
   - Guarde al salir del juego (`OnApplicationQuit` o `OnApplicationPause`).
2. Añadir UI de “Borrar progreso” si se quiere (`ClearSave`).
3. Decidir si el guardado es automático o manual.
4. Añadir versión de guardado si se van a cambiar los `SaveId` o los formatos.

---

## 13. Módulo 10: sistemas montados pero no integrados

| Sistema | Archivos | Estado | Qué falta |
| --- | --- | --- | --- |
| Diálogo | `_Frameworks/Dialoge/*`, `DialogueRunner` en `Dialogue`, `DialogueUI` en HUD | Montado, sin contenido de gameplay | No hay NPC ni `DialogueRequested`; solo existe `DialogueData Demo.asset`. |
| Interacción | `Framework.Interaction.Interactor` en el bus (desactivado), `InteractPromtWidget` | Montado y desactivado | Activar el Interactor, poner objetos en capa `Interact` e implementar `IInteractable`. |
| Score | `ScoreWidget`, `ScoreChanged`, `UITestPublisher` | Parcial | Ningún sistema publica `ScoreChanged` durante la partida. |
| Pasajeros visuales | `PassengerHandler` en `RoutesManager` (`Assets/Scripts/Passenger`), `Passenger`, `PoolFactory` | Parcial | `PassengerHandler` está montado y crea un pool de 30, pero `SpawnVisualPassengersAtStop` nunca se llama; no se generan peatones. |
| Carretera infinita | `RoadStreamer` en `TrackStreamer` | No integrado | Componente desactivado y con referencias vacías; la ciudad usa paradas precolocadas. |
| Tráfico | `TrafficCar` | No integrado | No hay prefab de tráfico ni spawner activo. |
| Ruedas físicas | `BusWheelController` | No integrado | No está en la escena; el bus usa `BusMotor`. |
| Sprites de giro | `BusSpriteSteering` | No integrado | No está en la escena. |
| Billboard | `Billboard` | No integrado | No está en la escena; el arte actual es 3D. |
| Conteo de paradas | `CityStopsWidget` | Parcial | El widget existe, pero no está montado en el HUD. |
| Reputación en UI | `StopReputationChanged` | Parcial | No hay widget suscrito. |
| `GameOverScreen` | `GameOverScreen.cs` | No usado | La pantalla usa `UIScreen` base; la clase vacía no está adjunta. |
| `BusStat.asset` | `Assets/Data/Bus/BusStat.asset` | Huérfano | `BusStatSO` existe en `Assets/Scripts/Upgrades/BusStatSO.cs` y el GUID del asset coincide; `UpgradeHandler` no está montado ni conectado al flujo actual. |
| Scripts legacy | `Assets/Scripts/Car/CarController.cs`, `Input/InputController.cs`, `Upgrades/UpgradeHandler.cs`, `BusStatSO.cs` | Parcial | `CarController` e `InputController` no están en la escena; `UpgradeHandler` no está montado; el sistema de mejoras activo es `_GameEncava/Economy/UpgradeService`. |

### 13.1 Escenas secundarias

- `Assets/Scenes/AudioScene.unity`: solo contiene `SoundManager`; no está en Build Settings.
- `Assets/Scenes/UpgradeScene.unity`: escena de pruebas de mejoras; no está en Build Settings.
- `EditorBuildSettings` solo incluye `Main Level Scene`.

---

## 14. Módulo 11: escena, prefabs y build

### 14.1 Checklist para reconstruir la escena

1. **Capas y tags** (`Project Settings > Tags and Layers`):
   - `Player = 6`, `Ground = 7`, `Interact = 8`, `UI = 5`.
   - Tags `Player`, `Waypoint`, `OutOfBox`.
2. **Bus**:
   - GameObject raíz con `Rigidbody`, `BoxCollider`, `BusMotor`, `BusGroundCheck`, capa `Player`, tag `Player`.
   - Hijo `CameraTarget` a `(0, 1.8, 0)`.
   - Hijo `BodyTilt Pivot` con el visual y `BusBodyTilt`.
   - 4 probes en `BusGroundCheck`, `groundMask` = `Ground`.
   - Asignar `BusConfig.asset` e `InputReader.asset`.
3. **Cámara**:
   - `Main Camera` con `CinemachineBrain`.
   - `CM_ThirdPerson` con `CinemachineCamera` + `CinemachineThirdPersonFollow` + `BusCameraFX`.
   - `TrackingTarget` = `CameraTarget`.
4. **Rutas**:
   - 5 instancias de `Parada Terminal.prefab` con trigger.
   - `RoutesManager` con `CityRouteManager`, `FareBoard`, `ReputationService`.
   - Asignar las 5 paradas y el `FareBoard`.
5. **Economía**:
   - `EconomyManager` con `Wallet`, `UpgradeService`, `PerkService`.
   - Asignar los 6 `UpgradeData` y el `PerkData` al catálogo/pool.
6. **Flujo**:
   - `GameManager` con `GameFlow`, `RunTimer`, `RunResetter`, `SaveManager`.
   - Asignar `InputReader`, `GameFlow`, `BusMotor`, `FareBoard`, `CityRouteManager`, `PerkService`.
7. **UI**:
   - Canvas con `ScreenManager` y `UIFlowController`.
   - HUD y 4 pantallas con `CanvasGroup` y `UIScreen`/subclase.
   - Asignar todas las pantallas al `ScreenManager` y al `UIFlowController`.
   - Cablear botones de start, pausa, reanudar, menú, tienda y reinicio.
8. **Audio**:
   - `SoundManager` con `AudioManager`.
   - Rellenar `sounds` y `playlist`.
   - `MediaPlayer` en el Canvas con sus 3 botones.
9. **Build**:
   - Añadir `Main Level Scene` a `File > Build Settings`.
   - Activar `Input System` en `Project Settings > Player > Active Input Handling`.

### 14.2 Paquetes necesarios

- Input System.
- Cinemachine (`Unity.Cinemachine`).
- TextMeshPro.
- DOTween.
- ProBuilder (la escena usa `ProBuilderMesh`).
- URP (el proyecto usa render pipeline; la escena tiene `Global Volume`).

### 14.3 Assets y GUIDs útiles

| Asset | GUID |
| --- | --- |
| `Main Level Scene.unity` | `788016c7dea5c6b49b1d02e7619f29c8` |
| `BusConfig.asset` | `14ac90b5672ac4249b07a95079cb0fc7` |
| `InputReader.asset` | `e3661ae17d91d92458e2f06893e72a6d` |
| `UD - Accel.asset` | `4e665e71a0737fe46a74764bebeaeb2a` |
| `UD - Capacity.asset` | `53ce25d3ead443c4ba95015c9ec8e73a` |
| `UD - VEL.asset` | `3822b3548f0c70b4da40980c0bff0267` |
| `UD- Brake.asset` | `4554e1c3058e67a4c987529c6c1ab2b9` |
| `UD- Handling.asset` | `4ae019cb0a6acd94aa0eace91c49c8b6` |
| `UD- Time.asset` | `a91219007ba8e2d469a29a23f6a268f2` |
| `Perk - SpeedBoost.asset` | `ee14fad7ac5c74d4ababc357e7d15697` |
| `Parada Terminal.prefab` | `fd7e02cf639d5e649a0a0761ef2ef586` |

---

## 15. Flujo completo de una partida (estado actual)

1. **Arranque**
   - `ScreenManager.Awake` activa y oculta todas las pantallas.
   - `GameFlow.Awake` crea la FSM, entra en `Menu` (`timeScale = 0`, input de gameplay deshabilitado) y arranca la playlist.
   - `UIFlowController.Start` muestra `MainMenuScreen`.
   - `CityRouteManager.Start` genera dos llamadas iniciales en la ciudad (aunque el jugador aún esté en el menú).

2. **Inicio de run**
   - El botón del menú llama a `GameFlow.RequestStart()`.
   - Se entra en `Playing`: `timeScale = 1`, input habilitado, HUD visible.
   - `RunResetter.ResetRun()` recoloca el bus, limpia viajes, reinicia rutas y perks.
   - `RunTimer` fija `remaining = startTime` (hoy 5 s) y publica `TimeChanged`.
   - `CityRouteManager.InitCityRoutes()` vuelve a generar las llamadas iniciales (puede ejecutarse dos veces en el primer arranque: `Start` + reset).

3. **Conducción y viajes**
   - `BusMotor.FixedUpdate` mueve el bus y publica `BusSpeedChanged`.
   - Al frenar dentro de una parada, `BusStop` publica `BusArrivedAtStop`.
   - `FareBoard` baja a los pasajeros cuyo destino coincide y paga; luego sube a los grupos que caben.
   - `Wallet` suma dinero; `RunTimer` suma bonus; `ReputationService` ajusta reputación; `PerkService` cuenta entregas; `CityRouteManager` refresca visuales y objetivo.
   - `WaypointArrow` apunta a la primera parada de bajada (si hay pasajeros) o a la primera de recogida.

4. **Pausa**
   - `Escape`/`Start` llama a `RequestPause()` si está en `Playing`.
   - `timeScale = 0`, input de gameplay deshabilitado, se apila `PauseScreen` sobre el HUD.
   - `RequestResume()` vuelve a `Playing` sin reiniciar el reloj (`RunTimer` no resetea si el estado anterior es `Paused`).

5. **Game Over**
   - Cuando `remaining <= 0`, `RunTimer` llama a `RequestGameOver()`.
   - `timeScale = 0`, HUD se oculta y aparece `GameOverScreen`.
   - Los botones permiten reintentar (`RequestStart`) o abrir la tienda (`RequestShop`).

6. **Tienda**
   - `RequestShop()` rellena los 3 contenedores gratis y entra en `Shop`.
   - El jugador compra mejoras con el dinero acumulado; cada compra aplica el multiplicador al `BusMotor` y actualiza la UI.
   - `Refresh` cuesta 3 × `refreshCost` (3 $) y vuelve a tirar 3 mejoras.
   - `Shop_StartRunButton` llama a `RequestStart` y comienza una nueva run con las mejoras aplicadas.

7. **Reinicio**
   - `RunResetter` recoloca el bus, limpia viajes y rutas, y quita los perks de la run anterior.
   - Las mejoras permanentes y el dinero se mantienen durante la sesión (no se guardan al cerrar).

---

## 16. Checklist de verificación

### Núcleo y flujo
- [ ] `GameFlow` arranca en `Menu` y el HUD/menú se ven correctos.
- [ ] `RequestStart` entra en `Playing` con `timeScale = 1`.
- [ ] `Escape` pausa y reanuda sin reiniciar el reloj.
- [ ] `GameOver` se abre al llegar a 0 y `Shop` se abre desde el botón.
- [ ] `RequestMenu` desde pausa vuelve al menú.

### Bus
- [ ] El bus acelera, frena, gira y reversa con las teclas/mando.
- [ ] Los 4 probes detectan suelo en la carretera y rampas.
- [ ] El bus se alinea con la pendiente y no atraviesa el terreno.
- [ ] El boost dura 1.5 s y respeta el cooldown.
- [ ] Un choque fuerte publica `BusCrashed` y resta tiempo.
- [ ] `BusSpeedChanged` actualiza el `SpeedWidget` y el FOV.

### Rutas
- [ ] Hay al menos 2 paradas con trigger y la capa del bus es `Player`.
- [ ] Al frenar en una parada se publica `BusArrivedAtStop`.
- [ ] Los pasajeros suben si caben y bajan en su destino.
- [ ] El destino de la flecha cambia a la parada correcta.
- [ ] Los indicadores de pickup/dropoff se activan y desactivan.
- [ ] `PickupStopsCountChanged` y `DropoffStopsCountChanged` se publican.

### Economía y tienda
- [ ] `Wallet` empieza con 500 y suma recompensas.
- [ ] La tienda muestra 3 mejoras y el dinero actual.
- [ ] Comprar resta dinero, sube nivel y aplica el stat.
- [ ] `Refresh` cuesta 3 $ y cambia las opciones.
- [ ] `Shop_StartRunButton` inicia una run nueva.

### Perks
- [ ] Cada 3 entregas se publica `PerkOffered`.
- [ ] Hay una UI que muestra las opciones (hoy no).
- [ ] `SelectPerk` aplica el multiplicador y `ResetRunPerks` lo limpia.

### UI y audio
- [ ] Todas las pantallas tienen `CanvasGroup` y están en `ScreenManager`.
- [ ] Los botones usan las transiciones correctas.
- [ ] La playlist suena y los botones prev/next/play-pause funcionan.
- [ ] Los SFX de choque/entrega/boost suenan (hoy no hay SFX).

### Guardado
- [ ] Guardar y cargar conserva dinero, mejoras y reputación (hoy no se llama a `Save/Load`).
- [ ] `ClearSave` borra el progreso.

---

## 17. Referencias rápidas

### Scripts principales

| Sistema | Ruta |
| --- | --- |
| Flujo | `_GameEncava/Flow/GameFlow.cs`, `RunTimer.cs`, `RunResetter.cs` |
| Bus | `_GameEncava/Bus/BusConfig.cs`, `BusMotor.cs`, `BusGroundCheck.cs`, `BusStats.cs`, `BusBodyTilt.cs`, `BusCameraFX.cs` |
| Rutas | `_GameEncava/Routes/CityRouteManager.cs`, `BusStop.cs`, `Fare.cs`, `FareBoard.cs`, `FareCalculator.cs`, `ReputationService.cs`, `RouteEvents.cs` |
| Economía | `_GameEncava/Economy/Wallet.cs`, `UpgradeData.cs`, `UpgradeService.cs`, `PerkData.cs`, `PerkService.cs` |
| UI | `_GameEncava/UI/UIFlowController.cs`, `ShopScreen.cs`, `MoneyWidget.cs`, `TimerWidget.cs`, `SpeedWidget.cs`, `PassengersWidget.cs`, `WaypointArrow.cs`, `CityStopsWidget.cs` |
| Audio | `_GameEncava/Ed/AudioManager.cs`, `MediaPlayer.cs` |
| Framework | `_Frameworks/Core/EventBus.cs`, `_Frameworks/Input/InputReader.cs`, `_Frameworks/UI/UIScreen.cs`, `_Frameworks/UI/ScreenManager.cs`, `_Frameworks/Save/SaveManager.cs` |

### Escena y assets

| Recurso | Ruta |
| --- | --- |
| Escena jugable | `Assets/Scenes/Main Level Scene.unity` |
| Config del bus | `Assets/_GameEncava/Bus/BusConfig.asset` |
| Mejoras | `Assets/_GameEncava/Economy/UD - *.asset` |
| Perk | `Assets/_GameEncava/Economy/Perk - SpeedBoost.asset` |
| Parada | `Assets/_GameEncava/Routes/Parada Terminal.prefab` |
| Input | `Assets/_Frameworks/Input/GameInput.inputactions`, `InputReader.asset`, `Assets/Scripts/Input/InputActions.inputactions` |
| Build | `ProjectSettings/EditorBuildSettings.asset` |

---

*Documento actualizado a partir de la escena `Main Level Scene`, los scripts de `Assets/_GameEncava`, `Assets/_Frameworks` y `Assets/Scripts`, y los assets serializados. Los valores marcados como “actuales” son los que están guardados en la escena/asset, no los valores por defecto del script.*


---

## 18. Anexo A: código fuente completo

> **Copia literal de los scripts del proyecto.** Este anexo sirve como respaldo para reconstruir el gameplay si se pierde un archivo. El código fuente real sigue siendo la referencia; aquí no se corrigieron bugs ni se cambiaron valores.

**Alcance:** todos los .cs propios de `Assets/_GameEncava`, `Assets/_Frameworks` y `Assets/Scripts`, incluidos `_Frameworks/Input/GameInput.cs` y `Scripts/Input/InputActions.cs`, que son generados por Unity Input System. No incluye plugins de terceros como DOTween.

**Cómo usarlo:** copia el bloque de un script a un archivo .cs con el mismo nombre de clase. Si el proyecto está en Unity, deja que Unity regenere los .meta; no copies los .meta de este documento.

### 18.1 Índice de scripts

| # | Script | Líneas |
| --- | --- | --- |
| 1 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusBodyTilt.cs` | 37 |
| 2 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusCameraFX.cs` | 46 |
| 3 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusConfig.cs` | 63 |
| 4 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusGroundCheck.cs` | 101 |
| 5 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusMotor.cs` | 236 |
| 6 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusSpriteSteering.cs` | 40 |
| 7 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusStats.cs` | 67 |
| 8 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusWheelController.cs` | 276 |
| 9 | `EncavaRacingGJ+/Assets/_GameEncava/Bus/TrafficCar.cs` | 7 |
| 10 | `EncavaRacingGJ+/Assets/_GameEncava/Economy/PerkData.cs` | 10 |
| 11 | `EncavaRacingGJ+/Assets/_GameEncava/Economy/PerkService.cs` | 95 |
| 12 | `EncavaRacingGJ+/Assets/_GameEncava/Economy/UpgradeData.cs` | 25 |
| 13 | `EncavaRacingGJ+/Assets/_GameEncava/Economy/UpgradeService.cs` | 158 |
| 14 | `EncavaRacingGJ+/Assets/_GameEncava/Economy/Wallet.cs` | 61 |
| 15 | `EncavaRacingGJ+/Assets/_GameEncava/Ed/AudioManager.cs` | 225 |
| 16 | `EncavaRacingGJ+/Assets/_GameEncava/Ed/MediaPlayer.cs` | 26 |
| 17 | `EncavaRacingGJ+/Assets/_GameEncava/Ed/Scale_animation.cs` | 22 |
| 18 | `EncavaRacingGJ+/Assets/_GameEncava/Ed/UpgradeContainer.cs` | 49 |
| 19 | `EncavaRacingGJ+/Assets/_GameEncava/Flow/GameFlow.cs` | 130 |
| 20 | `EncavaRacingGJ+/Assets/_GameEncava/Flow/RunResetter.cs` | 51 |
| 21 | `EncavaRacingGJ+/Assets/_GameEncava/Flow/RunTimer.cs` | 57 |
| 22 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/BusStop.cs` | 93 |
| 23 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/CityRouteManager.cs` | 283 |
| 24 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/Fare.cs` | 11 |
| 25 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/FareBoard.cs` | 71 |
| 26 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/FareCalculator.cs` | 20 |
| 27 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/ReputationService.cs` | 144 |
| 28 | `EncavaRacingGJ+/Assets/_GameEncava/Routes/RouteEvents.cs` | 96 |
| 29 | `EncavaRacingGJ+/Assets/_GameEncava/Track/RoadStreamer.cs` | 187 |
| 30 | `EncavaRacingGJ+/Assets/_GameEncava/UI/CityStopsWidget.cs` | 42 |
| 31 | `EncavaRacingGJ+/Assets/_GameEncava/UI/GameOverScreen.cs` | 2 |
| 32 | `EncavaRacingGJ+/Assets/_GameEncava/UI/MainManuScreen.cs` | 2 |
| 33 | `EncavaRacingGJ+/Assets/_GameEncava/UI/MoneyWidget.cs` | 22 |
| 34 | `EncavaRacingGJ+/Assets/_GameEncava/UI/PassengersWidget.cs` | 21 |
| 35 | `EncavaRacingGJ+/Assets/_GameEncava/UI/PauseScreen.cs` | 2 |
| 36 | `EncavaRacingGJ+/Assets/_GameEncava/UI/ShopScreen.cs` | 114 |
| 37 | `EncavaRacingGJ+/Assets/_GameEncava/UI/SpeedWidget.cs` | 21 |
| 38 | `EncavaRacingGJ+/Assets/_GameEncava/UI/TimerWidget.cs` | 26 |
| 39 | `EncavaRacingGJ+/Assets/_GameEncava/UI/UIFlowController.cs` | 74 |
| 40 | `EncavaRacingGJ+/Assets/_GameEncava/UI/UITestPublisher.cs` | 17 |
| 41 | `EncavaRacingGJ+/Assets/_GameEncava/UI/WaypointArrow.cs` | 69 |
| 42 | `EncavaRacingGJ+/Assets/_GameEncava/Visual25D/Billboard.cs` | 25 |
| 43 | `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/CameraRigSwitcher.cs` | 49 |
| 44 | `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/CursorStateSwitcher.cs` | 18 |
| 45 | `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/LookRotator.cs` | 40 |
| 46 | `EncavaRacingGJ+/Assets/_Frameworks/Core/EventBus.cs` | 53 |
| 47 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/CityCallsUpdated.cs` | 12 |
| 48 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/GameplayInputChanged.cs` | 11 |
| 49 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/GameStateChanged.cs` | 24 |
| 50 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/HealthChanged.cs` | 17 |
| 51 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/InteractPromptChanged.cs` | 11 |
| 52 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/MoneyChanged.cs` | 11 |
| 53 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/SaveEvents.cs` | 14 |
| 54 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/ScoreChanged.cs` | 11 |
| 55 | `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/TimeChanged.cs` | 11 |
| 56 | `EncavaRacingGJ+/Assets/_Frameworks/Core/IDamageable.cs` | 8 |
| 57 | `EncavaRacingGJ+/Assets/_Frameworks/Core/IHealable.cs` | 7 |
| 58 | `EncavaRacingGJ+/Assets/_Frameworks/Core/IInteractable.cs` | 9 |
| 59 | `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueData.cs` | 34 |
| 60 | `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueEvents.cs` | 30 |
| 61 | `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueRunner.cs` | 68 |
| 62 | `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueUI.cs` | 103 |
| 63 | `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/NpcDialogue.cs` | 12 |
| 64 | `EncavaRacingGJ+/Assets/_Frameworks/Input/InputDebug.cs` | 29 |
| 65 | `EncavaRacingGJ+/Assets/_Frameworks/Input/InputReader.cs` | 151 |
| 66 | `EncavaRacingGJ+/Assets/_Frameworks/Interaction/Interactor.cs` | 79 |
| 67 | `EncavaRacingGJ+/Assets/_Frameworks/Save/ISaveable.cs` | 9 |
| 68 | `EncavaRacingGJ+/Assets/_Frameworks/Save/SaveManager.cs` | 103 |
| 69 | `EncavaRacingGJ+/Assets/_Frameworks/Save/SaveRegistry.cs` | 31 |
| 70 | `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/DelegateState.cs` | 20 |
| 71 | `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/IState.cs` | 9 |
| 72 | `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/StateMachine.cs` | 78 |
| 73 | `EncavaRacingGJ+/Assets/_Frameworks/UI/EventWidget.cs` | 21 |
| 74 | `EncavaRacingGJ+/Assets/_Frameworks/UI/ScreenManager.cs` | 84 |
| 75 | `EncavaRacingGJ+/Assets/_Frameworks/UI/UIScreen.cs` | 51 |
| 76 | `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/HealthWidget.cs` | 17 |
| 77 | `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/InteractPromptWidget.cs` | 20 |
| 78 | `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/ScoreWidget.cs` | 14 |
| 79 | `EncavaRacingGJ+/Assets/Scripts/Car/CarController.cs` | 58 |
| 80 | `EncavaRacingGJ+/Assets/Scripts/Data/Data.cs` | 78 |
| 81 | `EncavaRacingGJ+/Assets/Scripts/Input/InputActions.cs` | 470 |
| 82 | `EncavaRacingGJ+/Assets/Scripts/Input/InputController.cs` | 42 |
| 83 | `EncavaRacingGJ+/Assets/Scripts/Passenger/Passenger.cs` | 29 |
| 84 | `EncavaRacingGJ+/Assets/Scripts/Passenger/PassengerHandler.cs` | 149 |
| 85 | `EncavaRacingGJ+/Assets/Scripts/Upgrades/BusStatSO.cs` | 78 |
| 86 | `EncavaRacingGJ+/Assets/Scripts/Upgrades/UpgradeHandler.cs` | 63 |
| 87 | `EncavaRacingGJ+/Assets/_Frameworks/Input/GameInput.cs` | 1995 |

### 18.2 Scripts de juego (Assets/_GameEncava)

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusBodyTilt.cs`

```csharp
using UnityEngine;

/// <summary>
/// Controla la inclinación visual (cabeceo y alabeo) del chasis del autobús.
/// Combina las fuerzas dinámicas de aceleración y giro con la pendiente del terreno detectada.
/// </summary>
public class BusBodyTilt : MonoBehaviour
{
    [Tooltip("Referencia al controlador del motor del bus.")]
    [SerializeField] BusMotor bus;

    [Tooltip("Ángulo máximo de alabeo (roll) y cabeceo (pitch) provocado por aceleración, frenado y curvas.")]
    [SerializeField] float maxDynamicAngle = 6f;

    [Tooltip("Ángulo máximo de cabeceo permitido por la inclinación de rampas o desniveles del terreno.")]
    [SerializeField] float maxTerrainPitch = 35f;

    [Tooltip("Velocidad de suavizado con la que el chasis se adapta a la pendiente del terreno. A mayor valor, más rápida la respuesta.")]
    [SerializeField] float terrainSmoothing = 8f;

    Quaternion baseRotation;
    float terrainPitch;

    void Awake() => baseRotation = transform.localRotation;

    /// <summary>
    /// Aplica el cálculo de inclinación en LateUpdate para garantizar que el motor ya actualizó sus físicas en este frame.
    /// </summary>
    void LateUpdate()
    {
        // Limita los ángulos dinámicos generados por fuerzas del motor
        float roll = Mathf.Clamp(bus.BodyRoll, -maxDynamicAngle, maxDynamicAngle);
        float dynamicPitch = Mathf.Clamp(bus.BodyPitch, -maxDynamicAngle, maxDynamicAngle);

        // Si está en el suelo sigue la pendiente del terreno; en el aire vuelve suavemente al nivel horizontal
        float target = bus.IsGrounded
            ? Mathf.Clamp(bus.GroundPitch, -maxTerrainPitch, maxTerrainPitch)
            : 0f;
        terrainPitch = Mathf.Lerp(terrainPitch, target, 1f - Mathf.Exp(-terrainSmoothing * Time.deltaTime));

        // En Unity, una rotación positiva en X inclina hacia abajo (baja el morro).
        // Como GroundPitch positivo representa morro arriba, se invierte el signo (-terrainPitch).
        float pitch = -terrainPitch + dynamicPitch;
        transform.localRotation = Quaternion.Euler(pitch, 0f, roll) * baseRotation;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusCameraFX.cs`

```csharp
using Framework.Core;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Gestiona efectos dinámicos de cámara vinculados a la velocidad del autobús.
/// Ajusta progresivamente el campo de visión (FOV) de la CinemachineCamera según la velocidad actual.
/// </summary>
public class BusCameraFX : MonoBehaviour
{
    [Tooltip("Cámara Cinemachine a controlar. Si no se asigna, intentará obtenerla del mismo GameObject.")]
    [SerializeField] CinemachineCamera cam;

    [Tooltip("Cantidad de FOV adicional que se sumará al alcanzar la velocidad máxima.")]
    [SerializeField] float extraFov = 14f;

    float baseFov, target;

    void Awake()
    {
        if (cam == null) cam = GetComponent<CinemachineCamera>();
        if (cam != null)
        {
            baseFov = cam.Lens.FieldOfView;
            target = baseFov;
        }
    }

    void OnEnable()  => EventBus.Subscribe<BusSpeedChanged>(OnSpeed);
    void OnDisable() => EventBus.Unsubscribe<BusSpeedChanged>(OnSpeed);

    /// <summary>
    /// Manejador de evento que calcula el FOV objetivo proporcional a la relación de velocidad actual vs máxima.
    /// </summary>
    /// <param name="e">Datos del evento de velocidad del autobús.</param>
    void OnSpeed(BusSpeedChanged e)
    {
        if (cam == null) return;
        float ratio = e.Max > 0.01f ? Mathf.Clamp01(e.Speed / e.Max) : 0f;
        target = baseFov + extraFov * ratio;
    }

    /// <summary>
    /// Suaviza la transición del campo de visión (FOV) hacia el valor objetivo de forma independiente del timescale.
    /// </summary>
    void Update()
    {
        if (cam == null) return;
        var lens = cam.Lens;
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, target, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
        cam.Lens = lens;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusConfig.cs`

```csharp
using UnityEngine;

/// <summary>
/// Configuración de físicas, maniobrabilidad y comportamiento visual del autobús.
/// Define las velocidades, aceleraciones, modelo de dirección tipo bicicleta y límites de impacto.
/// </summary>
[CreateAssetMenu(fileName = "BusConfig", menuName = "GameEncava/Bus Config")]
public class BusConfig : ScriptableObject
{
    [Header("Velocidad (m/s; x3.6 = km/h)")]
    [Tooltip("Velocidad máxima estándar de avance en m/s (ej. 25 m/s = 90 km/h).")]
    public float maxSpeed = 25f;

    [Tooltip("Velocidad máxima alcanzable con nitro/turbo en m/s (ej. 38 m/s = 137 km/h).")]
    public float boostSpeed = 38f;

    [Tooltip("Tasa de aceleración estándar en m/s².")]
    public float acceleration = 10f;

    [Tooltip("Tasa de frenado activo en m/s².")]
    public float brakeDeceleration = 30f;

    [Tooltip("Desaceleración pasiva por inercia/fricción al soltar el acelerador en m/s².")]
    public float coastDeceleration = 3f;

    [Header("Marcha atrás")]
    [Tooltip("Velocidad máxima en reversa en m/s.")]
    public float reverseSpeed = 8f;

    [Tooltip("Tasa de aceleración en reversa en m/s².")]
    public float reverseAcceleration = 6f;

    [Header("Nitro")]
    [Tooltip("Duración activa del impulso en segundos.")]
    public float boostDuration = 1.5f;

    [Tooltip("Tiempo de recarga antes de poder usar nitro nuevamente en segundos.")]
    public float boostCooldown = 4f;

    [Header("Aceleración")]
    [Tooltip("Modificador de aceleración según el porcentaje de velocidad actual (0 a 1). Permite simular pérdida de potencia a altas velocidades.")]
    public AnimationCurve accelerationBySpeed =
        new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.55f), new Keyframe(1f, 0.15f));

    [Header("Dirección (modelo bicicleta)")]
    [Tooltip("Distancia entre ejes en metros. A mayor longitud, giros más amplios y estables.")]
    public float wheelBase = 5.5f;

    [Tooltip("Ángulo de giro máximo de las ruedas a baja velocidad en grados.")]
    public float maxSteerAngle = 28f;

    [Tooltip("Ángulo de giro máximo de las ruedas cuando se viaja a velocidad tope en grados.")]
    public float maxSteerAngleAtTopSpeed = 7f;

    [Tooltip("Velocidad de giro del volante en grados por segundo.")]
    public float steerAngleRate = 60f;

    [Tooltip("Velocidad de retorno del volante a posición neutra al soltar la dirección en grados por segundo.")]
    public float steerReturnRate = 90f;

    [Tooltip("Aceleración centrípeta máxima que soportan los neumáticos antes de comenzar a derrapar (m/s²).")]
    public float gripAcceleration = 40f;

    [Header("Giro")]
    [Tooltip("Tasa angular de respuesta en rad/s² para alcanzar el giro deseado.")]
    public float yawResponse = 6f;

    [Header("Terreno")]
    [Tooltip("Velocidad de suavizado con la que el cuerpo físico se alinea con la pendiente del terreno. A mayor valor, más rápida la respuesta.")]
    public float terrainAlignSpeed = 10f;

    [Header("Choque")]
    [Tooltip("Velocidad de impacto mínima en m/s para registrar una colisión como choque crítico.")]
    public float crashImpactThreshold = 6f;

    [Tooltip("Tiempo de invulnerabilidad tras un choque en segundos.")]
    public float invulnerability = 1.2f;

    [Header("Cuerpo (visual)")]
    [Tooltip("Grados de inclinación lateral (roll) generados por cada m/s² de aceleración lateral.")]
    public float rollPerAccel = 0.6f;

    [Tooltip("Grados de inclinación longitudinal (pitch) generados por cada m/s² de aceleración longitudinal.")]
    public float pitchPerAccel = 0.4f;
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusGroundCheck.cs`

```csharp
using UnityEngine;

/// <summary>
/// Sistema de detección de contacto con el suelo mediante raycasts en las ruedas del autobús.
/// Calcula el estado de contacto, la normal promedio de la superficie, el ángulo de pendiente
/// y el cabeceo del terreno entre ejes delantero y trasero.
/// </summary>
public class BusGroundCheck : MonoBehaviour
{
    [Header("Ruedas (puntos de contacto con el suelo)")]
    [Tooltip("Puntos de origen en cada rueda (delanteras y traseras; mínimo 2 requeridas).")]
    [SerializeField] Transform[] probes;

    [Header("Detección")]
    [Tooltip("Máscara de capas considerada como superficie transitable.")]
    [SerializeField] LayerMask groundMask = ~0;

    [Tooltip("Distancia por encima de la rueda desde donde se dispara el raycast hacia abajo.")]
    [SerializeField] float startHeight = 0.5f;

    [Tooltip("Distancia por debajo de la rueda que aún se considera contacto con el suelo.")]
    [SerializeField] float reach = 0.25f;

    [Tooltip("Ángulo de pendiente máximo admisible para considerar el suelo como transitable.")]
    [SerializeField] float maxSlopeAngle = 45f;

    [Tooltip("Número mínimo de ruedas que deben estar en contacto para considerarse en suelo.")]
    [SerializeField, Range(1, 4)] int minWheelsGrounded = 2;

    [Tooltip("Tiempo de gracia en segundos tras perder contacto para tolerar baches sin despegar de inmediato.")]
    [SerializeField] float groundedGrace = 0.1f;

    bool[] wheelHit;
    float graceTimer;

    /// <summary>Indica si el vehículo se considera actualmente apoyado sobre el suelo.</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>Normal promedio de las superficies donde hacen contacto las ruedas.</summary>
    public Vector3 Normal { get; private set; } = Vector3.up;

    /// <summary>Ángulo de inclinación del terreno en grados con respecto a la vertical.</summary>
    public float SlopeAngle { get; private set; }

    /// <summary>Cantidad de ruedas actualmente en contacto físico con el suelo.</summary>
    public int GroundedWheels { get; private set; }

    /// <summary>Ángulo de cabeceo del terreno en grados formado entre los ejes delantero y trasero (+ = morro arriba).</summary>
    public float GroundPitch { get; private set; }

    void Awake()
    {
        if (probes == null || probes.Length == 0)
        {
            Debug.LogError("BusGroundCheck: asigna al menos 2 puntos de rueda en 'Probes'.", this);
            probes = new Transform[0];
        }
        wheelHit = new bool[probes.Length];
    }

    /// <summary>
    /// Realiza los raycasts de cada rueda y recalcula normales, pendientes y estado de contacto.
    /// Diseñado para invocarse periódicamente desde el motor en FixedUpdate.
    /// </summary>
    public void Refresh()
    {
        Vector3 normalSum = Vector3.zero, frontSum = Vector3.zero, rearSum = Vector3.zero;
        int hits = 0, frontHits = 0, rearHits = 0;
        float length = startHeight + reach;

        for (int i = 0; i < probes.Length; i++)
        {
            Vector3 origin = probes[i].position + Vector3.up * startHeight;
            wheelHit[i] = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, length,
                                        groundMask, QueryTriggerInteraction.Ignore);
            if (!wheelHit[i]) continue;

            normalSum += hit.normal;
            hits++;

            // Determina si la rueda se encuentra por delante o detrás del origen local del vehículo
            if (transform.InverseTransformPoint(probes[i].position).z > 0f) { frontSum += hit.point; frontHits++; }
            else { rearSum += hit.point; rearHits++; }
        }

        GroundedWheels = hits;

        if (hits > 0)
        {
            Normal = normalSum.normalized;               // promedio de las normales de las ruedas
            SlopeAngle = Vector3.Angle(Normal, Vector3.up);
        }

        // Pendiente del terreno entre el eje delantero y el trasero
        GroundPitch = 0f;
        if (frontHits > 0 && rearHits > 0)
        {
            Vector3 d = frontSum / frontHits - rearSum / rearHits;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat > 0.01f) GroundPitch = Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg;
        }

        // Tolerancia: no pierde el suelo por un bache de un instante
        bool raw = hits >= minWheelsGrounded && SlopeAngle <= maxSlopeAngle;
        graceTimer = raw ? groundedGrace : graceTimer - Time.fixedDeltaTime;
        IsGrounded = graceTimer > 0f;

        if (!IsGrounded) { Normal = Vector3.up; SlopeAngle = 0f; }
    }

    void OnDrawGizmosSelected()
    {
        if (probes == null) return;
        float length = startHeight + reach;

        for (int i = 0; i < probes.Length; i++)
        {
            if (probes[i] == null) continue;
            bool hit = Application.isPlaying && wheelHit != null && i < wheelHit.Length && wheelHit[i];
            Gizmos.color = hit ? Color.green : Color.red;

            Vector3 origin = probes[i].position + Vector3.up * startHeight;
            Gizmos.DrawLine(origin, origin + Vector3.down * length);
            Gizmos.DrawWireSphere(probes[i].position, 0.1f);
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusMotor.cs`

```csharp
using Framework.Core;
using Framework.Input;
using UnityEngine;

/// <summary>
/// Evento que se publica cuando la velocidad del autobús cambia.
/// </summary>
public readonly struct BusSpeedChanged
{
    /// <summary>La velocidad actual del autobús.</summary>
    public readonly float Speed;
    /// <summary>La velocidad máxima actual del autobús.</summary>
    public readonly float Max;
    /// <summary>
    /// Constructor para <see cref="BusSpeedChanged"/>.
    /// </summary>
    /// <param name="speed">Velocidad actual.</param>
    /// <param name="max">Velocidad máxima.</param>
    public BusSpeedChanged(float speed, float max) { Speed = speed; Max = max; }
}

/// <summary>
/// Evento que se publica cuando el autobús colisiona significativamente.
/// </summary>
public readonly struct BusCrashed
{
    /// <summary>La magnitud del impacto de la colisión en m/s.</summary>
    public readonly float Impact;      // m/s de la colisión
    /// <summary>
    /// Constructor para <see cref="BusCrashed"/>.
    /// </summary>
    /// <param name="impact">Magnitud del impacto.</param>
    public BusCrashed(float impact) => Impact = impact;
}

/// <summary>
/// Componente que gestiona el movimiento físico y las interacciones del autobús.
/// Requiere un Rigidbody en el mismo GameObject.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BusMotor : MonoBehaviour
{
    [Header("Configuración")]
    [SerializeField] BusConfig config;
    [SerializeField] InputReader input;
    [SerializeField] BusGroundCheck ground;

    /// <summary>Indica si el autobús está tocando el suelo.</summary>
    public bool IsGrounded => ground.IsGrounded;
    /// <summary>El ángulo de inclinación del terreno bajo el autobús (en grados).
    /// Positivo si el morro está hacia arriba, negativo si está hacia abajo.</summary>
    public float GroundPitch => ground.GroundPitch;    // grados: + = morro hacia arriba
    Rigidbody rb;
    float speed;            // REAL, a lo largo del chasis: + adelante, - reversa
    float lateral;          // REAL, deslizamiento lateral
    float steerAngle;       // grados de las ruedas delanteras
    float lastSpeed;
    float boostTimer, boostCooldown, invulnTimer, lastPublished;

    /// <summary>Las estadísticas actuales del autobús, obtenidas de <see cref="BusStats"/>.</summary>
    public BusStats Stats { get; } = new();
    /// <summary>Velocidad del autobús hacia adelante (a lo largo de su eje Z local).</summary>
    public float ForwardSpeed => speed;
    /// <summary>Velocidad de deslizamiento lateral del autobús (a lo largo de su eje X local).</summary>
    public float LateralSpeed => lateral;
    /// <summary>Ángulo de dirección actual de las ruedas delanteras (en grados).</summary>
    public float SteerAngle => steerAngle;
    /// <summary>Ángulo de guiñada (yaw) del autobús en el eje Y (rotación horizontal).</summary>
    public float YawAngle => Mathf.DeltaAngle(0f, rb.rotation.eulerAngles.y);
    /// <summary>Rotación del cuerpo del autobús en el eje X (balanceo).</summary>
    public float BodyRoll { get; private set; }
    /// <summary>Rotación del cuerpo del autobús en el eje Z (cabeceo).</summary>
    public float BodyPitch { get; private set; }
    /// <summary>Indica si el autobús está actualmente en modo boost.</summary>
    public bool IsBoosting => boostTimer > 0f;
    /// <summary>Indica si el autobús se está moviendo en reversa.</summary>
    public bool IsReversing => speed < -0.1f;
    /// <summary>Configuración actual del autobús.</summary>
    public BusConfig Config => config;

    /// <summary>
    /// Método llamado cuando el script se carga o el Inspector restablece un valor.
    /// Asigna automáticamente el componente <see cref="BusGroundCheck"/> si existe.
    /// </summary>
    void Reset() => ground = GetComponent<BusGroundCheck>();

    /// <summary>
    /// Se llama cuando el script se carga.
    /// Inicializa el Rigidbody y configura sus restricciones físicas y modo de detección de colisiones.
    /// </summary>
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Solo congelamos X y Z: el bus puede girar en Y (rumbo) y la física resuelve los choques
        rb.constraints = RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        // Baja el centro de masas para subir rampas más suave y con menos tendencia a engancharse
        rb.centerOfMass = new Vector3(0f, -0.4f, 0f);
    }

    /// <summary>
    /// Se suscribe al evento de entrada de "Dash" cuando el componente se habilita.
    /// </summary>
    void OnEnable()  => input.DashPressed += TryBoost;
    /// <summary>
    /// Se desuscribe del evento de entrada de "Dash" cuando el componente se deshabilita.
    /// </summary>
    void OnDisable() => input.DashPressed -= TryBoost;

    /// <summary>
    /// Intenta activar el boost del autobús si no está activo y el cooldown ha terminado.
    /// </summary>
    void TryBoost()
    {
        if (IsBoosting || boostCooldown > 0f) return;
        boostTimer = config.boostDuration;
        float cdMod = Stats.Get(StatType.BoostCooldown, 1f);
        boostCooldown = config.boostCooldown / Mathf.Max(cdMod, 0.1f);
    }

    /// <summary>
    /// Se llama en un intervalo de tiempo fijo para actualizaciones de física.
    /// Esta función es el corazón del sistema de movimiento del autobús, gestionando:
    /// <list type="number">
    ///     <item>La lectura de la velocidad y el deslizamiento real del Rigidbody.</item>
    ///     <item>La aplicación del motor, freno y agarre de las ruedas, solo cuando el autobús está en el suelo.</item>
    ///     <item>El cálculo del ángulo de dirección y la aplicación del giro del chasis.</item>
    ///     <item>La aplicación final de la velocidad lineal al Rigidbody.</item>
    ///     <item>El cálculo de los datos para la inclinación visual del cuerpo (balanceo y cabeceo).</item>
    ///     <item>La publicación de eventos de cambio de velocidad.</item>
    /// </list>
    /// </summary>
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        ground.Refresh();
        boostTimer -= dt; boostCooldown -= dt; invulnTimer -= dt;
        bool grounded = ground.IsGrounded;

        // ----- 0) Leer la realidad: la física ya aplicó choques, paredes, etc. -----
        // Calcula la velocidad hacia adelante (speed) y el deslizamiento lateral (lateral)
        // del autobús basándose en la velocidad lineal del Rigidbody y su orientación actual.
        Vector3 vel = rb.linearVelocity;
        Vector3 planar = new Vector3(vel.x, 0f, vel.z);
        Vector3 fwd = rb.rotation * Vector3.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);        // derecha del bus

        speed = Vector3.Dot(planar, fwd);
        lateral = Vector3.Dot(planar, right);

        float normalMax = Stats.Get(StatType.MaxSpeed, config.maxSpeed);
        float max = IsBoosting ? Stats.Get(StatType.BoostSpeed, config.boostSpeed) : normalMax;

        // ----- 1) Motor, freno y agarre: solo con las ruedas en el suelo -----
        // Aplica la aceleración, el freno y corrige el deslizamiento lateral
        // si el autobús está en el suelo, utilizando las entradas del jugador
        // y las estadísticas del autobús.
        if (grounded)
        {
            float ratio = Mathf.Clamp01(Mathf.Max(speed, 0f) / max);
            float accel = Stats.Get(StatType.Acceleration, config.acceleration)
                          * config.accelerationBySpeed.Evaluate(ratio);

            float throttle = input.Move.y;
            float brakeDecel = config.brakeDeceleration * Stats.Get(StatType.BrakeForce, 1f);
            if (speed > max)
                speed = Mathf.MoveTowards(speed, max, config.coastDeceleration * 2f * dt);
            else if (throttle > 0.1f)
                speed = Mathf.MoveTowards(speed, max, (speed < 0f ? brakeDecel : accel) * dt);
            else if (throttle < -0.1f)
                speed = speed > 0.5f
                    ? Mathf.MoveTowards(speed, 0f, brakeDecel * dt)
                    : Mathf.MoveTowards(speed, -config.reverseSpeed, config.reverseAcceleration * dt);
            else
                speed = Mathf.MoveTowards(speed, 0f, config.coastDeceleration * dt);

            // El agarre elimina el deslizamiento lateral
            float grip = config.gripAcceleration * Stats.Get(StatType.Handling, 1f);
            lateral = Mathf.MoveTowards(lateral, 0f, grip * dt);
        }

        // ----- 2) Dirección: ángulo de ruedas -> giro del chasis -----
        // Calcula el ángulo de dirección de las ruedas delanteras y lo utiliza
        // para determinar la velocidad angular deseada del Rigidbody (guiñada).
        float angleLimit = Mathf.Lerp(config.maxSteerAngle, config.maxSteerAngleAtTopSpeed,
                                    Mathf.Clamp01(Mathf.Abs(speed) / normalMax));
        angleLimit *= Stats.Get(StatType.Handling, 1f);

        float steerInput = input.Move.x;
        float angleRate = Mathf.Abs(steerInput) > 0.05f ? config.steerAngleRate : config.steerReturnRate;
        steerAngle = Mathf.MoveTowards(steerAngle, steerInput * angleLimit, angleRate * dt);

        // Modelo de bicicleta (rad/s). En reversa el giro se invierte solo
        float targetYaw = grounded
            ? speed / config.wheelBase * Mathf.Tan(steerAngle * Mathf.Deg2Rad)
            : rb.angularVelocity.y;

        Vector3 av = rb.angularVelocity;
        av.y = Mathf.MoveTowards(av.y, targetYaw, config.yawResponse * dt);   // los choques pueden perturbarlo
        rb.angularVelocity = av;

        // ----- 3) Aplicar: UNA sola escritura de velocidad -----
        // Combina la velocidad hacia adelante, lateral y vertical para establecer
        // la velocidad lineal final del Rigidbody. Si está en el suelo, ajusta
        // la velocidad vertical para seguir la superficie.
        Vector3 newPlanar = fwd * speed + right * lateral;
        Vector3 v = new Vector3(newPlanar.x, vel.y, newPlanar.z);   // en el aire: gravedad normal
        if (grounded)
        {
            Vector3 n = ground.Normal;
            v.y = (-n.x * v.x - n.z * v.z) / n.y;                   // sigue rampas

            // Alinear el cuerpo físico con la pendiente sin forzar el giro en Y
            Vector3 up = n;
            Vector3 rightProj = Vector3.ProjectOnPlane(rb.rotation * Vector3.right, up).normalized;
            Vector3 fwdProj = Vector3.ProjectOnPlane(rb.rotation * Vector3.forward, up).normalized;
            if (rightProj.sqrMagnitude < 0.001f) rightProj = Vector3.ProjectOnPlane(Vector3.right, up).normalized;
            if (fwdProj.sqrMagnitude < 0.001f) fwdProj = Vector3.Cross(up, rightProj).normalized;
            Quaternion slopeRot = Quaternion.LookRotation(fwdProj, up);
            // Preservar yaw actual para no pelear con el giro por dirección
            float yaw = rb.rotation.eulerAngles.y;
            Quaternion targetSlope = Quaternion.Euler(slopeRot.eulerAngles.x, yaw, slopeRot.eulerAngles.z);
            rb.rotation = Quaternion.Slerp(rb.rotation, targetSlope, (config.terrainAlignSpeed > 0f ? config.terrainAlignSpeed : 10f) * dt);
        }
        rb.linearVelocity = v;

        // ----- 4) Datos para el cuerpo visual -----
        // Calcula el balanceo (roll) y cabeceo (pitch) del cuerpo del autobús
        // para fines visuales, basándose en la aceleración lateral y longitudinal.
        float lateralAccel = speed * rb.angularVelocity.y;           // v·ω
        float longAccel = (speed - lastSpeed) / dt;
        lastSpeed = speed;
        float smooth = 1f - Mathf.Exp(-6f * dt);
        BodyRoll  = Mathf.Lerp(BodyRoll,  -lateralAccel * config.rollPerAccel,  smooth);
        BodyPitch = Mathf.Lerp(BodyPitch, -longAccel * config.pitchPerAccel, smooth);

        float shown = Mathf.Abs(speed);
        if (Mathf.Abs(shown - lastPublished) > 0.25f)
        {
            lastPublished = shown;
            EventBus.Publish(new BusSpeedChanged(shown, normalMax));
        }
    }

    /// <summary>
    /// Se llama cuando este collider/rigidbody ha comenzado a tocar otro Rigidbody/Collider.
    /// Gestiona los impactos del autobús y publica el evento <see cref="BusCrashed"/> si el impacto supera un umbral.
    /// </summary>
    /// <param name="c">Información sobre la colisión.</param>
    void OnCollisionEnter(Collision c)
    {
        if (invulnTimer > 0f) return;
        if (c.contactCount > 0 && c.GetContact(0).normal.y > 0.7f) return;   // es el suelo, no un choque

        float impact = c.relativeVelocity.magnitude;
        float threshold = config.crashImpactThreshold * Stats.Get(StatType.Armor, 1f);
        if (impact < threshold) return;

        invulnTimer = config.invulnerability;
        EventBus.Publish(new BusCrashed(impact));
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusSpriteSteering.cs`

```csharp
using UnityEngine;

/// <summary>
/// Gestiona la representación visual en 2D/Sprite del autobús según la dirección del giro.
/// Cambia el sprite entre centro, izquierda y derecha según el ángulo de guiñada (YawAngle)
/// y aplica opcionalmente una inclinación en el eje Z (Roll).
/// </summary>
public class BusSpriteSteering : MonoBehaviour
{
    [Tooltip("Referencia al motor del autobús de donde se extraen los valores de guiñada y alabeo.")]
    [SerializeField] BusMotor bus;

    [Tooltip("SpriteRenderer donde se representará el bus.")]
    [SerializeField] SpriteRenderer sprite;

    [Tooltip("Sprite a mostrar cuando el bus va recto.")]
    [SerializeField] Sprite center;

    [Tooltip("Sprite a mostrar al girar a la izquierda.")]
    [SerializeField] Sprite left;

    [Tooltip("Sprite a mostrar al girar a la derecha.")]
    [SerializeField] Sprite right;

    [Tooltip("Umbral de ángulo de guiñada (YawAngle) a partir del cual se cambia el sprite a giro.")]
    [SerializeField] float threshold = 6f;

    [Tooltip("Límite máximo en grados para la inclinación visual en Z (Roll).")]
    [SerializeField] float maxRoll = 10f;

    [Tooltip("Activa o desactiva la inclinación en Z provocada por las fuerzas dinámicas.")]
    [SerializeField] bool enableTilt = true;

    /// <summary>
    /// Actualiza el sprite visual y la rotación en Z tras procesar las físicas del frame.
    /// </summary>
    void LateUpdate()
    {
        // Cambio de sprite según el ángulo relativo de guiñada
        float yaw = bus.YawAngle;
        sprite.sprite = yaw < -threshold ? left : yaw > threshold ? right : center;

        // Inclinación dinámica (alabeo) aplicada sobre el eje local Z del sprite
        if (enableTilt)
        {
            float roll = Mathf.Clamp(bus.BodyRoll, -maxRoll, maxRoll);
            transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusStats.cs`

```csharp
using System.Collections.Generic;

/// <summary>
/// Define los diferentes tipos de estadísticas que puede tener un autobús.
/// </summary>
public enum StatType
{
    /// <summary>Velocidad máxima del autobús.</summary>
    MaxSpeed,
    /// <summary>Aceleración del autobús.</summary>
    Acceleration,
    /// <summary>Fuerza de frenado del autobús.</summary>
    BrakeForce,
    /// <summary>Manejo/control del autobús.</summary>
    Handling,
    /// <summary>Velocidad adicional al usar el boost.</summary>
    BoostSpeed,
    /// <summary>Tiempo de enfriamiento del boost.</summary>
    BoostCooldown,
    /// <summary>Capacidad de pasajeros del autobús.</summary>
    Capacity,
    /// <summary>Multiplicador de tarifa por pasajero.</summary>
    FareMultiplier,
    /// <summary>Bonificación de tiempo en el juego.</summary>
    TimeBonus,
    /// <summary>Resistencia del autobús a los impactos.</summary>
    Armor
}

/// <summary>
/// Gestiona las estadísticas de un autobús, permitiendo aplicar y combinar multiplicadores de diferentes fuentes.
/// </summary>
public class BusStats
{
    readonly Dictionary<StatType, Dictionary<object, float>> mods = new();

    /// <summary>
    /// Establece o actualiza un multiplicador para una estadística específica desde una fuente dada.
    /// </summary>
    /// <param name="source">El objeto que aplica el multiplicador (por ejemplo, una mejora, un efecto, etc.).</param>
    /// <param name="stat">El tipo de estadística a modificar.</param>
    /// <param name="multiplier">El valor del multiplicador a aplicar (por ejemplo, 1.2f para un aumento del 20%).</param>
    public void Set(object source, StatType stat, float multiplier)
    {
        if (!mods.TryGetValue(stat, out var bySource))
            mods[stat] = bySource = new Dictionary<object, float>();
        bySource[source] = multiplier;
    }

    /// <summary>
    /// Elimina todos los multiplicadores aplicados por una fuente específica en todas las estadísticas.
    /// </summary>
    /// <param name="source">El objeto cuya influencia en las estadísticas debe eliminarse.</param>
    public void Clear(object source)
    {
        foreach (var d in mods.Values) d.Remove(source);
    }

    /// <summary>
    /// Obtiene el valor final de una estadística después de aplicar todos los multiplicadores registrados.
    /// </summary>
    /// <param name="stat">El tipo de estadística a consultar.</param>
    /// <param name="baseValue">El valor base de la estadística antes de aplicar cualquier multiplicador.</param>
    /// <returns>El valor de la estadística con todos los multiplicadores aplicados.</returns>
    public float Get(StatType stat, float baseValue)
    {
        float total = baseValue;
        if (mods.TryGetValue(stat, out var bySource))
            foreach (float m in bySource.Values) total *= m;
        return total;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/BusWheelController.cs`

```csharp
using UnityEngine;
using Framework.Input;
using Framework.Core;

/// <summary>
/// Controlador estable de WheelColliders para autobús (masa ~2).
/// Publica BusSpeedChanged para BusCameraFX y expone API compatible con BusMotor.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BusWheelController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] WheelCollider[] wheels;
    [SerializeField] Transform[] wheelVisuals;
    [SerializeField] Transform centerOfMass;
    [SerializeField] InputReader input;
    [SerializeField] BusGroundCheck groundCheck; // opcional: para Normal, SlopeAngle, GroundPitch

    [Header("Motor / Freno")]
    [SerializeField] float maxMotorTorque = 1500f;
    [SerializeField] float maxBrakeTorque = 3000f;
    [SerializeField] float maxSteerAngle = 35f;
    [SerializeField] bool rearWheelDrive = true;

    [Header("Boost (desde BusConfig)")]
    [SerializeField] BusConfig config;

    [Header("Freno de mano (solo ruedas traseras)")]
    [SerializeField] float handbrakeTorque = 5000f;  // Nm por rueda trasera  // para boostDuration, boostCooldown, boostSpeed

    [Header("Estabilidad (anti-vuelo)")]
    [SerializeField] float antiRollForce = 5000f;
    [SerializeField] float downforceAtSpeed = 200f;
    [SerializeField] float maxSpeedForDownforce = 30f;

    [Header("Suspensión (ajustada para masa 2)")]
    [SerializeField] float springRate = 40000f;
    [SerializeField] float damperRate = 4000f;
    [SerializeField] float suspensionDistance = 0.2f;
    [SerializeField] float forceAppPointDist = 0.15f;

    [Header("Fricción (curvas conservadoras)")]
    [SerializeField] WheelFrictionCurve forwardFriction = new() {
        extremumSlip = 0.3f, extremumValue = 1.8f,
        asymptoteSlip = 0.6f, asymptoteValue = 1.0f,
        stiffness = 1f
    };
    [SerializeField] WheelFrictionCurve sidewaysFriction = new() {
        extremumSlip = 0.2f, extremumValue = 1.5f,
        asymptoteSlip = 0.5f, asymptoteValue = 0.8f,
        stiffness = 1f
    };

    // --- API compatible con BusMotor ---
    public bool IsGrounded { get; private set; }
    public float ForwardSpeed { get; private set; }
    public float LateralSpeed { get; private set; }
    public float SteerAngle { get; private set; }
    public float YawAngle => Mathf.DeltaAngle(0f, rb.rotation.eulerAngles.y);
    public float BodyRoll { get; private set; }
    public float BodyPitch { get; private set; }
    public bool IsBoosting => boostTimer > 0f;
    public bool IsReversing => ForwardSpeed < -0.1f;

    // Delegados a BusGroundCheck si existe
    public Vector3 GroundNormal => groundCheck ? groundCheck.Normal : Vector3.up;
    public float SlopeAngle => groundCheck ? groundCheck.SlopeAngle : 0f;
    public float GroundPitch => groundCheck ? groundCheck.GroundPitch : 0f;
    public int GroundedWheels => groundCheck ? groundCheck.GroundedWheels : (grounded ? wheels.Length : 0);

    Rigidbody rb;
    float steerInput, throttleInput, brakeInput;
    float boostTimer, boostCooldown;
    float lastSpeed, lastPublishedSpeed;
    float normalMaxSpeed = 25f;
    BusStats stats; // para modificadores // fallback, sobrescrito por BusConfig si existe

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMass ? centerOfMass.localPosition : new Vector3(0, -0.6f, 0);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotationZ;

        if (input != null)
            input.DashPressed += OnBoostPressed;

        // BusConfig (para boostDuration, boostCooldown, maxSpeed)
        if (config == null) config = GetComponent<BusConfig>();
        if (config)
        {
            normalMaxSpeed = config.maxSpeed;
        }

        // BusStats (clase plain, no MonoBehaviour)
        stats = new BusStats();

        ConfigureWheels();
    }

    void OnDestroy()
    {
        if (input != null)
            input.DashPressed -= OnBoostPressed;
    }

    void OnBoostPressed()
    {
        if (IsBoosting || boostCooldown > 0f) return;
        if (config == null) return;

        boostTimer = config.boostDuration;
        float cdMod = stats.Get(StatType.BoostCooldown, 1f);
        boostCooldown = config.boostCooldown / Mathf.Max(cdMod, 0.1f);
    }

    void ConfigureWheels()
    {
        foreach (var w in wheels)
        {
            w.mass = 25f;                           // Masa por rueda (no del vehículo)
            w.radius = 0.45f;                       // Radio real en metros
            w.suspensionDistance = suspensionDistance;
            w.forceAppPointDistance = forceAppPointDist;

            var spring = w.suspensionSpring;
            spring.spring = springRate;
            spring.damper = damperRate;
            spring.targetPosition = 0.5f;
            w.suspensionSpring = spring;

            w.forwardFriction = forwardFriction;
            w.sidewaysFriction = sidewaysFriction;

            w.ConfigureVehicleSubsteps(5f, 12, 12); // Substeps para estabilidad a alta velocidad
        }
    }

    bool handbrakeHeld;
    bool reversing; // para lógica de reversa estilo BusMotor

    void Update()
    {
        if (input == null) return;

        // Input analógico: Move.y > 0 = gas, Move.y < 0 = freno/reversa
        float moveY = input.Move.y;
        throttleInput = Mathf.Max(moveY, 0f);
        brakeInput  = Mathf.Max(-moveY, 0f);
        steerInput  = input.Move.x;

        // Freno de mano: Crouch (C / Gamepad B) - bloquea ruedas traseras
        handbrakeHeld = input.CrouchHeld;

        // Reversa estilo BusMotor: Move.y < -0.1f
        // Si velocidad > 0.5f → frena a 0; si <= 0.5f → motor negativo (reversa)
        reversing = moveY < -0.1f;

        // Update visual wheels
        for (int i = 0; i < wheels.Length && i < wheelVisuals.Length; i++)
            UpdateWheelVisual(wheels[i], wheelVisuals[i]);
    }

void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // Grounded: prioridad a BusGroundCheck (más robusto), fallback a WheelColliders
        bool wcGrounded = CheckGrounded();
        grounded = groundCheck ? groundCheck.IsGrounded : wcGrounded;
        IsGrounded = grounded;

        // Refresh ground check si existe (hace raycasts)
        if (groundCheck) groundCheck.Refresh();

        boostTimer -= dt; boostCooldown -= dt;

        // --- Downforce por velocidad ---
        float speed = rb.linearVelocity.magnitude;
        float downforce = Mathf.Clamp01(speed / maxSpeedForDownforce) * downforceAtSpeed;
        rb.AddForce(Vector3.down * downforce);

        // --- Anti-roll bar (estabilidad lateral) ---
        ApplyAntiRoll();

        // --- Leer velocidades reales (para evento + visual) ---
        Vector3 vel = rb.linearVelocity;
        Vector3 planar = new Vector3(vel.x, 0f, vel.z);
        Vector3 fwd = rb.rotation * Vector3.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

        ForwardSpeed = Vector3.Dot(planar, fwd);
        LateralSpeed = Vector3.Dot(planar, right);

        // --- Body roll/pitch (para visual) ---
        float lateralAccel = ForwardSpeed * rb.angularVelocity.y;
        float longAccel = (ForwardSpeed - lastSpeed) / dt;
        lastSpeed = ForwardSpeed;
        float smooth = 1f - Mathf.Exp(-6f * dt);
        BodyRoll  = Mathf.Lerp(BodyRoll,  -lateralAccel * 0.02f, smooth);
        // BodyPitch: combina aceleración longitudinal + pendiente del terreno (GroundPitch)
        float targetPitch = -longAccel * 0.02f + (groundCheck ? groundCheck.GroundPitch * Mathf.Deg2Rad * 0.5f : 0f);
        BodyPitch = Mathf.Lerp(BodyPitch, targetPitch, smooth);

        // --- Motor / Freno / Dirección ---
        float motor = throttleInput * maxMotorTorque;
        float brake = brakeInput * maxBrakeTorque;
        float steer = steerInput * maxSteerAngle;
        SteerAngle = steer;

        // Boost: duplica torque mientras boostTimer > 0
        if (IsBoosting) motor *= 2.5f;

        // Reversa estilo BusMotor
        if (reversing)
        {
            if (ForwardSpeed > 0.5f)
            {
                brake = maxBrakeTorque * 2f;
                motor = 0f;
            }
            else
            {
                motor = -config.reverseAcceleration * maxMotorTorque * 0.5f;
                brake = 0f;
            }
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            bool isFront = transform.InverseTransformPoint(w.transform.position).z > 0f;
            bool isRear = !isFront;
            bool driven = rearWheelDrive ? isRear : isFront;

            if (isFront) w.steerAngle = steer;

            if (driven && grounded)
                w.motorTorque = motor / (rearWheelDrive ? CountRear() : CountFront());
            else
                w.motorTorque = 0f;

            // Freno normal en todas
            w.brakeTorque = brake;

            // Freno de mano: SOLO ruedas traseras
            if (handbrakeHeld && isRear)
                w.brakeTorque += handbrakeTorque;
        }

        // --- Publicar BusSpeedChanged (para BusCameraFX) ---
        float shown = Mathf.Abs(ForwardSpeed);
        float maxSpeed = IsBoosting ? (config ? config.boostSpeed : normalMaxSpeed * 1.5f) : normalMaxSpeed;
        if (Mathf.Abs(shown - lastPublishedSpeed) > 0.25f)
        {
            lastPublishedSpeed = shown;
            EventBus.Publish(new BusSpeedChanged(shown, maxSpeed));
        }
    }

    bool grounded;

bool CheckGrounded()
    {
        int count = 0;
        foreach (var w in wheels) if (w.isGrounded) count++;
        return count >= 3;
    }

    void ApplyAntiRoll()
    {
        // Parejas: FL-FR, RL-RR (y RRL-RRR si 6 ruedas)
        for (int i = 0; i < wheels.Length; i += 2)
        {
            if (i + 1 >= wheels.Length) break;
            WheelCollider L = wheels[i], R = wheels[i + 1];
            if (!L.isGrounded || !R.isGrounded) continue;

            float travelL = 1f - L.suspensionSpring.targetPosition; // aprox
            float travelR = 1f - R.suspensionSpring.targetPosition;
            // Mejor: usa suspensionDistance y raycast real
            float compressionL = GetCompression(L);
            float compressionR = GetCompression(R);

            float diff = (compressionL - compressionR) * antiRollForce;
            Vector3 upForce = transform.up * diff;
            rb.AddForceAtPosition( upForce, L.transform.position);
            rb.AddForceAtPosition(-upForce, R.transform.position);
        }
    }

    float GetCompression(WheelCollider w)
    {
        // Raycast manual para compresión real
        if (Physics.Raycast(w.transform.position, -transform.up, out RaycastHit hit,
                            w.suspensionDistance + w.radius, ~0, QueryTriggerInteraction.Ignore))
        {
            float dist = hit.distance - w.radius;
            return 1f - Mathf.Clamp01(dist / w.suspensionDistance);
        }
        return 0f; // extendida
    }

    void UpdateWheelVisual(WheelCollider col, Transform visual)
    {
        col.GetWorldPose(out Vector3 pos, out Quaternion rot);
        visual.SetPositionAndRotation(pos, rot);
    }

    int CountFront()
    {
        int c = 0;
        foreach (var w in wheels) if (transform.InverseTransformPoint(w.transform.position).z > 0f) c++;
        return Mathf.Max(c, 1);
    }
    int CountRear() => wheels.Length - CountFront();

    void OnDrawGizmosSelected()
    {
        if (wheels == null) return;
        Gizmos.color = Color.yellow;
        foreach (var w in wheels)
        {
            if (!w) continue;
            Gizmos.DrawWireSphere(w.transform.position, w.radius);
            Gizmos.DrawLine(w.transform.position, w.transform.position - transform.up * (w.suspensionDistance + w.radius));
        }
        if (centerOfMass) Gizmos.DrawSphere(centerOfMass.position, 0.15f);
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Bus/TrafficCar.cs`

```csharp
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]   // kinematic + collider Is Trigger
public class TrafficCar : MonoBehaviour
{
    public float Speed = 12f;           // m/s, siempre menor que el bus
    void Update() => transform.position += Vector3.forward * (Speed * Time.deltaTime);
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Economy/PerkData.cs`

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "NewPerk", menuName = "GameEncava/Perk")]
public class PerkData : ScriptableObject
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    public StatType stat;
    public float multiplier = 1.2f; // ej: +20%
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Economy/PerkService.cs`

```csharp
using System;
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

/// <summary>
/// Evento que se publica cuando se ofrecen mejoras temporales (perks) al jugador.
/// </summary>
public readonly struct PerkOffered
{
    /// <summary>Las opciones de perks disponibles para elegir.</summary>
    public readonly PerkData[] Choices;
    /// <summary>
    /// Constructor para <see cref="PerkOffered"/>.
    /// </summary>
    /// <param name="choices">Array de opciones.</param>
    public PerkOffered(PerkData[] choices) => Choices = choices;
}

/// <summary>
/// Servicio que gestiona la lógica de obtención y aplicación de beneficios temporales (perks) durante una partida.
/// </summary>
public class PerkService : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Lista de todos los perks posibles que pueden aparecer.")]
    [SerializeField] List<PerkData> perkPool = new();
    [Tooltip("Número de entregas requeridas para que se ofrezca un nuevo grupo de perks.")]
    [SerializeField] int deliveriesPerPerk = 3;

    [Header("Referencias")]
    [SerializeField] BusMotor bus;

    readonly List<PerkData> activePerks = new();
    int deliveriesSinceLastPerk;

    /// <summary>Lista de perks que el jugador ha seleccionado durante la partida actual.</summary>
    public IReadOnlyList<PerkData> ActivePerks => activePerks;

    void Awake()
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
    }

    void OnEnable()  => EventBus.Subscribe<FareDelivered>(OnDelivered);
    void OnDisable() => EventBus.Unsubscribe<FareDelivered>(OnDelivered);

    /// <summary>
    /// Maneja el evento de entrega de pasajeros para contar el progreso hacia la siguiente oferta de perks.
    /// </summary>
    void OnDelivered(FareDelivered _)
    {
        deliveriesSinceLastPerk++;
        if (deliveriesSinceLastPerk >= deliveriesPerPerk)
        {
            deliveriesSinceLastPerk = 0;
            OfferPerks();
        }
    }

    /// <summary>
    /// Selecciona aleatoriamente un grupo de perks del pool y publica la oferta.
    /// </summary>
    void OfferPerks()
    {
        if (perkPool.Count == 0) return;

        // Seleccionar hasta 3 perks al azar
        int count = Mathf.Min(3, perkPool.Count);
        var shuffled = new List<PerkData>(perkPool);
        for (int i = 0; i < shuffled.Count; i++)
        {
            int r = UnityEngine.Random.Range(i, shuffled.Count);
            (shuffled[i], shuffled[r]) = (shuffled[r], shuffled[i]);
        }

        var choices = shuffled.GetRange(0, count).ToArray();
        EventBus.Publish(new PerkOffered(choices));
    }

    /// <summary>
    /// Aplica un perk seleccionado al autobús y lo añade a la lista de activos.
    /// </summary>
    /// <param name="perk">El perk seleccionado por el jugador.</param>
    public void SelectPerk(PerkData perk)
    {
        if (perk == null || bus == null) return;
        activePerks.Add(perk);
        bus.Stats.Set(perk, perk.stat, perk.multiplier);
    }

    /// <summary>
    /// Reinicia los perks acumulados y limpia sus efectos en las estadísticas del autobús.
    /// Debe llamarse al terminar una partida.
    /// </summary>
    public void ResetRunPerks()
    {
        deliveriesSinceLastPerk = 0;
        if (bus != null)
        {
            foreach (var p in activePerks)
            {
                bus.Stats.Clear(p);
            }
        }
        activePerks.Clear();
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Economy/UpgradeData.cs`

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "NewUpgrade", menuName = "GameEncava/Upgrade")]
public class UpgradeData : ScriptableObject
{
    public string id;                      // único y fijo (se guarda)
    public string displayName;
    [TextArea] public string description;
    public StatType stat;
    public float bonusPerLevel = 0.08f;    // +8% por nivel
    [Min(1)] public int maxLevel = 6;
    public int baseCost = 100;
    public float costGrowth = 1.6f;

    public int CostFor(int level) => Mathf.RoundToInt(baseCost * Mathf.Pow(costGrowth, level));
    public float MultiplierFor(int level) => 1f + bonusPerLevel * level;
}

public readonly struct UpgradeBought
{
    public readonly UpgradeData Upgrade;
    public readonly int Level;
    public UpgradeBought(UpgradeData u, int level)
    {
        Upgrade = u;
        Level = level;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Economy/UpgradeService.cs`

```csharp
using Framework.Core;
using Framework.Save;
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Servicio que gestiona las mejoras permanentes del autobús y su persistencia.
/// Implementa <see cref="ISaveable"/> para guardar los niveles de las mejoras.
/// </summary>
public class UpgradeService : MonoBehaviour, ISaveable
{
    /// <summary>
    /// Estructura de datos interna para la serialización del estado de las mejoras.
    /// </summary>
    [Serializable]
    class SaveData
    {
        public string[] ids;
        public int[] levels;
    }

    [Header("Configuración")]
    [Tooltip("Lista de todas las mejoras disponibles en el juego.")]
    [SerializeField] List<UpgradeData> catalog = new();

    [Header("Referencias")]
    [SerializeField] BusMotor bus;
    [SerializeField] Wallet wallet;

    readonly Dictionary<string, int> levels = new();

    #region

    public UpgradeData[] ReturnRandomUpgradeDataArray(int quant = 3)
    {
        UpgradeData[] upgrades = new UpgradeData[quant];
        for (int i = 0; i < upgrades.Length; i++)
        {
            int trys = 10;
            upgrades[i] = ReturnRandomUpgradeData();
            while (trys > 0 && CheckDataCopy(upgrades, upgrades[i]))
            {
                upgrades[i] = ReturnRandomUpgradeData();
                trys--;
            }
        }
        return upgrades;
    }
    bool CheckDataCopy(UpgradeData[] arr, UpgradeData da)
    {
        int contador = 0;

        foreach (UpgradeData item in arr)
        {
            if (item != null && item.Equals(da))
            {
                contador++;
                if (contador > 1)
                {
                    return true;
                }
            }
        }
        return false;
    }
    UpgradeData ReturnRandomUpgradeData()
    {
        int rng = UnityEngine.Random.Range(0, catalog.Count);
        return catalog[rng];
    }
    #endregion

    /// <summary>Obtiene el catálogo de todas las mejoras definidas.</summary>
    public IReadOnlyList<UpgradeData> Catalog => catalog;

    /// <summary>Identificador único para el sistema de guardado.</summary>
    public string SaveId => "game.upgrades";

    void Awake()
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
        if (wallet == null) wallet = FindFirstObjectByType<Wallet>();
    }

    void OnEnable() => SaveRegistry.Register(this);
    void OnDisable() => SaveRegistry.Unregister(this);
    void Start() => ApplyAll();

    /// <summary>
    /// Obtiene el nivel actual de una mejora específica.
    /// </summary>
    /// <param name="u">La mejora a consultar.</param>
    /// <returns>El nivel actual (0 si no se ha comprado nunca).</returns>
    public int Level(UpgradeData u)
    {
        if (u == null || string.IsNullOrEmpty(u.id)) return 0;
        return levels.TryGetValue(u.id, out int l) ? l : 0;
    }

    /// <summary>
    /// Intenta comprar el siguiente nivel de una mejora.
    /// Verifica si hay suficiente dinero y si no se ha alcanzado el nivel máximo.
    /// </summary>
    /// <param name="u">La mejora a intentar comprar.</param>
    /// <returns><c>true</c> si la compra fue exitosa; en caso contrario, <c>false</c>.</returns>
    public bool TryBuy(UpgradeData u)
    {
        if (u == null || wallet == null || bus == null) return false;
        int lvl = Level(u);
        if (lvl >= u.maxLevel) return false;

        int cost = u.CostFor(lvl);
        if (!wallet.TrySpend(cost)) return false;

        int nextLevel = lvl + 1;
        levels[u.id] = nextLevel;
        bus.Stats.Set(u, u.stat, u.MultiplierFor(nextLevel));
        EventBus.Publish(new UpgradeBought(u, nextLevel));
        return true;
    }


    /// <summary>
    /// Aplica los multiplicadores de todas las mejoras compradas a las estadísticas del autobús.
    /// </summary>
    public void ApplyAll()
    {
        if (bus == null) return;
        foreach (var u in catalog)
        {
            if (u == null) continue;
            int lvl = Level(u);
            bus.Stats.Set(u, u.stat, u.MultiplierFor(lvl));
        }
    }

    /// <summary>
    /// Captura el estado actual de los niveles de mejora para el sistema de guardado.
    /// </summary>
    /// <returns>JSON serializado con los IDs y niveles.</returns>
    public string Capture()
    {
        var data = new SaveData
        {
            ids = new string[levels.Count],
            levels = new int[levels.Count]
        };
        int i = 0;
        foreach (var kv in levels)
        {
            data.ids[i] = kv.Key;
            data.levels[i] = kv.Value;
            i++;
        }
        return JsonUtility.ToJson(data);
    }

    /// <summary>
    /// Restaura los niveles de mejora desde un JSON y los aplica al autobús.
    /// </summary>
    /// <param name="json">Datos serializados de los niveles.</param>
    public void Restore(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        var data = JsonUtility.FromJson<SaveData>(json);
        levels.Clear();
        if (data?.ids != null)
        {
            for (int i = 0; i < data.ids.Length; i++)
            {
                levels[data.ids[i]] = data.levels[i];
            }
        }
        ApplyAll();
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Economy/Wallet.cs`

```csharp
using System;
using Framework.Core;
using Framework.Save;
using UnityEngine;

public class Wallet : MonoBehaviour, ISaveable
{
    [Serializable]
    class SaveData
    {
        public int money;
    }

    [SerializeField] int startingMoney = 0;

    public int Money { get; private set; }
    public string SaveId => "game.wallet";

    void Awake()
    {
        Money = startingMoney;
    }

    void OnEnable()
    {
        SaveRegistry.Register(this);
        EventBus.Subscribe<FareDelivered>(OnDelivered);
    }

    void OnDisable()
    {
        SaveRegistry.Unregister(this);
        EventBus.Unsubscribe<FareDelivered>(OnDelivered);
    }

    void Start() => Publish();

    void OnDelivered(FareDelivered e)
    {
        Money += Mathf.RoundToInt(e.Reward);
        Publish();
    }

    public bool TrySpend(int amount)
    {
        if (amount <= 0) return true;
        if (amount > Money) return false;

        Money -= amount;
        Publish();
        return true;
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0) return;
        Money += amount;
        Publish();
    }

    void Publish() => EventBus.Publish(new MoneyChanged(Money));

    public string Capture() => JsonUtility.ToJson(new SaveData { money = Money });

    public void Restore(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        var data = JsonUtility.FromJson<SaveData>(json);
        if (data != null)
        {
            Money = data.money;
            Publish();
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Ed/AudioManager.cs`

```csharp
using DG.Tweening;
using System;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;
    public Sound[] sounds;
    public Sound[] playlist;
    public float fadeTransition = 1.5f;
    public int currentIndexPlaylist = 0;


    private void Awake()
    {
        instance = this;
        SetupAudios();
    }
    void SetupAudios()
    {
        foreach (var sound in sounds)
        {
            sound.source = gameObject.AddComponent<AudioSource>();
            sound.source.clip = sound.clip;
            sound.source.volume = sound.volume;
            sound.source.pitch = sound.pitch;
            sound.source.loop = sound.isLoop;
            sound.source.playOnAwake = sound.isPlayAwake;
        }
        foreach (var sound in playlist)
        {
            sound.source = gameObject.AddComponent<AudioSource>();
            sound.source.clip = sound.clip;
            sound.source.volume = sound.volume;
            sound.source.pitch = sound.pitch;
            sound.source.loop = sound.isLoop;
            sound.source.playOnAwake = sound.isPlayAwake;
        }
    }

    #region PLAYLIST METHODS
    public void FadePlaylist(int prevIndex, int nextIndex)
    {
        Sound prevSound = playlist[prevIndex];
        Sound nextSound = playlist[nextIndex];
        nextSound.source.volume = 0;
        nextSound.source.Play();

        prevSound.source.DOFade(0, fadeTransition).OnComplete(() =>
        {
            prevSound.source.Stop();
        });

        nextSound.source.DOFade(1, fadeTransition);
    }

    public void StartPlaylist(int index = 0)
    {
        currentIndexPlaylist = index;
        PlayCurrentPlaylist();
    }
    public void PlayCurrentPlaylist()
    {
        playlist[currentIndexPlaylist].source.Play();
        playlist[currentIndexPlaylist].source.DOFade(1, fadeTransition / 2f);
    }
    public void StopCurrentPlaylist()
    {
        playlist[currentIndexPlaylist].source.DOFade(0, fadeTransition / 2f).OnComplete(() =>
        {
            playlist[currentIndexPlaylist].source.Stop();
        });
    }
    public void PauseCurrentPlaylist()
    {
        playlist[currentIndexPlaylist].source.DOFade(0, fadeTransition / 2f).OnComplete(() =>
        {
            playlist[currentIndexPlaylist].source.Pause();
        });
    }

    public void PlayPauseButton()
    {
        bool needPause = false;
        if (playlist[currentIndexPlaylist].source.isPlaying)
        {
            needPause = true;
        }

        switch (needPause)
        {
            case true:
                {
                    PauseCurrentPlaylist();
                    break;
                }
            case false:
                {
                    PlayCurrentPlaylist();
                    break;
                }
        }
    }

    public void NextSongButton()
    {
        int prev = currentIndexPlaylist;
        int next = currentIndexPlaylist + 1;
        if (next >= playlist.Length)
        {
            next = 0;
        }
        currentIndexPlaylist = next;
        FadePlaylist(prev, next);
    }
    public void PrevSongButton()
    {
        int prev = currentIndexPlaylist;
        int next = currentIndexPlaylist - 1;
        if (next < 0)
        {
            next = playlist.Length - 1;
        }
        currentIndexPlaylist = next;
        FadePlaylist(prev, next);
    }
    #endregion

    public void PlaySFX(string name)
    {
        //Debug.Log("Trying to play sound: " + name);
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            sound.source.pitch = sound.pitch;
            sound.source.PlayOneShot(sound.clip);
            return;
        }
        else
        {
            Debug.LogWarning("Sound: " + name + " not found!");
        }
    }

    public void PlaySFXRandomPitch(string name, float pitch)
    {
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            float newPitch = UnityEngine.Random.Range(sound.pitch - pitch, sound.pitch + pitch);
            sound.source.pitch = newPitch;
            sound.source.PlayOneShot(sound.clip);
            return;
        }
    }
    public void ChangeSoundVolume(string name, float newVolume, bool withFade)
    {
        newVolume = Mathf.Clamp01(newVolume);
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            if (withFade)
            {
                //sound.source.volume = newVolume;
                sound.source.DOFade(newVolume, 1f);
            }
            else
            {
                sound.source.volume = newVolume;
            }
        }
        else
        {
            Debug.LogWarning("Sound: " + name + " not found!");
        }
    }
    public void ShutDownWithFade(string name, float fadeDuration)
    {
        float newVolume = 0f;
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            sound.source.DOFade(newVolume, fadeDuration).OnComplete(() =>
            {
                sound.source.Stop();
            });
        }
        else
        {
            Debug.LogWarning("Sound: " + name + " not found!");
        }
    }
    public Sound ReturnSound(string name)
    {
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            return sound;
        }
        return null;
    }
    public void Play(string name)
    {
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            sound.source.Play();
        }
        else
        {
            Debug.LogWarning("Sound: " + name + " not found!");
        }
    }
    public void StopSFX(string name)
    {
        Sound sound = Array.Find(sounds, s => s.name == name);
        if (sound != null)
        {
            sound.source.Stop();
        }
    }
}

[System.Serializable]
public class Sound
{
    public string name;
    public AudioClip clip;
    [HideInInspector] public AudioSource source;
    [Range(0f, 1f)] public float volume;
    [Range(0.01f, 3f)] public float pitch;
    public bool isLoop = false;
    public bool isPlayAwake = false;

    [Space(10f)]
    public string author;
    public string songName;
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Ed/MediaPlayer.cs`

```csharp
using UnityEngine;
using UnityEngine.UI;

public class MediaPlayer : MonoBehaviour
{
    public Button prev;
    public Button next;
    public Button playpause;


    private void Awake()
    {
        prev.onClick.AddListener(OnPrev);
        next.onClick.AddListener(OnNext);
        playpause.onClick.AddListener(OnPlayPause);
    }

    void OnPrev()
    {
        AudioManager.instance.PrevSongButton();
    }

    void OnNext()
    {
        AudioManager.instance.NextSongButton();
    }

    void OnPlayPause()
    {
        AudioManager.instance.PlayPauseButton();
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Ed/Scale_animation.cs`

```csharp
using DG.Tweening;
using UnityEngine;

public class Scale_animation : MonoBehaviour
{
    public float scaleTarget;
    public float duration;
    Tween t;

    private void Start()
    {
        RectTransform rectTransform = GetComponent<RectTransform>();
        t = rectTransform.DOScale(scaleTarget, duration).SetLoops(-1, LoopType.Yoyo);
    }

    public void StopScale()
    {
        t.Complete();
        t.Kill();
    }

    public void PlayScale()
    {
        t.Play();
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Ed/UpgradeContainer.cs`

```csharp
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UpgradeContainer : MonoBehaviour
{
    public Image bg;
    public Color[] colors;
    public TMP_Text title;
    public TMP_Text description;
    public TMP_Text cost;
    public TMP_Text baseLevel;
    public TMP_Text newLevel;
    public TMP_Text baseBonus;
    public TMP_Text newBonus;
    public Button selec;
    UpgradeData data;
    ShopScreen shopScreen => FindAnyObjectByType<ShopScreen>();

    private void Awake()
    {
        selec.onClick.AddListener(OnButton);
    }
    public void OnButton()
    {
        TryBuy();
    }

    void TryBuy()
    {
        bool b = shopScreen.BuyUpgrade(data);
        if(b == true)
        {
            selec.interactable = false;
        }
    }

    public void SetContainer(UpgradeData data, int baseLevel)
    {
        title.text = data.displayName;
        description.text = data.description;
        cost.text = data.CostFor(baseLevel).ToString() + " $";
        this.baseLevel.text = baseLevel.ToString();
        this.newLevel.text = (baseLevel + 1).ToString();
        baseBonus.text = data.MultiplierFor(baseLevel).ToString();
        newBonus.text = data.MultiplierFor(baseLevel + 1).ToString();
        this.data = data;
        int rng = Random.Range(0, colors.Length);
        bg.color = colors[rng];
        selec.interactable = true;

    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Flow/GameFlow.cs`

```csharp
using Framework.Core;
using Framework.Input;
using Framework.States;
using UnityEngine;

/// <summary>
/// Gestiona el flujo principal del juego utilizando una máquina de estados (FSM).
/// Se encarga de coordinar las transiciones entre estados como el menú, la partida,
/// la pausa, el Game Over y la tienda, controlando el tiempo y el acceso a los inputs.
/// </summary>
public class GameFlow : MonoBehaviour
{
    [Tooltip("Referencia al lector de input para habilitar/deshabilitar controles según el estado.")]
    [SerializeField] InputReader input;
    [Tooltip("Estado inicial en el que arrancará el juego.")]
    [SerializeField] GameState startingState = GameState.Menu;

    StateMachine fsm;
    GameState currentState;

    // Flags utilizados para disparar las transiciones de la máquina de estados
    bool startRequested;
    bool pauseRequested;
    bool resumeRequested;
    bool gameOverRequested;
    bool shopRequested;
    bool menuRequested;

    /// <summary>
    /// Obtiene el estado actual del juego.
    /// </summary>
    public GameState CurrentState => currentState;

    void Awake()
    {
        fsm = new StateMachine();

        var menuState     = new DelegateState(enter: () => Enter(GameState.Menu, 0f, false));
        var playingState  = new DelegateState(enter: () => Enter(GameState.Playing, 1f, true));
        var pausedState   = new DelegateState(enter: () => Enter(GameState.Paused, 0f, false));
        var gameOverState = new DelegateState(enter: () => Enter(GameState.GameOver, 0f, false));
        var shopState     = new DelegateState(enter: () => Enter(GameState.Shop, 0f, false));

        // Transiciones desde Menú
        fsm.AddTransition(menuState, playingState, () => startRequested);

        // Transiciones desde Playing
        fsm.AddTransition(playingState, pausedState,   () => pauseRequested);
        fsm.AddTransition(playingState, gameOverState, () => gameOverRequested);

        // Transiciones desde Paused
        fsm.AddTransition(pausedState, playingState, () => resumeRequested);
        fsm.AddTransition(pausedState, menuState,    () => menuRequested);

        // Transiciones desde GameOver
        fsm.AddTransition(gameOverState, shopState,    () => shopRequested);
        fsm.AddTransition(gameOverState, playingState, () => startRequested);
        fsm.AddTransition(gameOverState, menuState,    () => menuRequested);

        // Transiciones desde Shop
        fsm.AddTransition(shopState, playingState, () => startRequested);
        fsm.AddTransition(shopState, menuState,    () => menuRequested);

        IState initial = startingState switch
        {
            GameState.Playing => playingState,
            GameState.Shop => shopState,
            GameState.GameOver => gameOverState,
            _ => menuState
        };

        fsm.SetState(initial);
        AudioManager.instance.StartPlaylist();
    }

    void OnEnable()
    {
        if (input != null) input.PausePressed += OnPauseInput;
    }

    void OnDisable()
    {
        if (input != null) input.PausePressed -= OnPauseInput;
    }

    /// <summary>
    /// Actualiza la máquina de estados cada frame, ignorando el timeScale del juego.
    /// </summary>
    void Update()
    {
        fsm.Tick(Time.unscaledDeltaTime);
    }

    /// <summary>
    /// Método centralizado para procesar la entrada a un nuevo estado.
    /// Ajusta el timeScale, habilita/deshabilita el input y notifica el cambio mediante el EventBus.
    /// </summary>
    /// <param name="state">El nuevo estado al que se accede.</param>
    /// <param name="timeScale">Escala de tiempo deseada (ej. 0 para pausa, 1 para juego normal).</param>
    /// <param name="enableInput">Si se deben habilitar los controles de gameplay.</param>
    void Enter(GameState state, float timeScale, bool enableInput)
    {
        GameState prev = currentState;
        currentState = state;
        Time.timeScale = timeScale;

        if (input != null)
        {
            if (enableInput) input.EnableGameplay();
            else input.DisableGameplay();
        }

        ResetFlags();
        EventBus.Publish(new GameStateChanged(prev, state));
    }

    /// <summary>
    /// Reinicia todas las solicitudes de transición para evitar saltos de estado no deseados tras entrar en uno nuevo.
    /// </summary>
    void ResetFlags()
    {
        startRequested = false;
        pauseRequested = false;
        resumeRequested = false;
        gameOverRequested = false;
        shopRequested = false;
        menuRequested = false;
    }

    void OnPauseInput()
    {
        if (currentState == GameState.Playing) RequestPause();
        else if (currentState == GameState.Paused) RequestResume();
    }

    /// <summary>Solicita iniciar o reiniciar la partida.</summary>
    public void RequestStart()    => startRequested = true;
    /// <summary>Solicita pausar el juego.</summary>
    public void RequestPause()    => pauseRequested = true;
    /// <summary>Solicita reanudar el juego tras una pausa.</summary>
    public void RequestResume()   => resumeRequested = true;
    /// <summary>Solicita transicionar al estado de fin de juego (GameOver).</summary>
    public void RequestGameOver() => gameOverRequested = true;
    /// <summary>Solicita abrir el estado de la tienda.</summary>
    public void RequestShop()
    {
        shopRequested = true;
        FindAnyObjectByType<ShopScreen>().ChangeContainersFirstTime();
    }  
    /// <summary>Solicita volver al menú principal.</summary>
    public void RequestMenu()     => menuRequested = true;
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Flow/RunResetter.cs`

```csharp
using Framework.Core;
using UnityEngine;

public class RunResetter : MonoBehaviour
{
    [SerializeField] BusMotor bus;
    [SerializeField] FareBoard fareBoard;
    [SerializeField] CityRouteManager cityRouteManager;
    [SerializeField] RoadStreamer roadStreamer;
    [SerializeField] PerkService perkService;
    [SerializeField] Vector3 startPosition = Vector3.zero;

    void Awake()
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
        if (fareBoard == null) fareBoard = FindFirstObjectByType<FareBoard>();
        if (cityRouteManager == null) cityRouteManager = FindFirstObjectByType<CityRouteManager>();
        if (roadStreamer == null) roadStreamer = FindFirstObjectByType<RoadStreamer>();
        if (perkService == null) perkService = FindFirstObjectByType<PerkService>();
    }

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);

    void OnStateChanged(GameStateChanged e)
    {
        if (e.Current == GameState.Playing && e.Previous != GameState.Paused)
        {
            ResetRun();
        }
    }

    public void ResetRun()
    {
        if (bus != null)
        {
            var rb = bus.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = startPosition;
                //rb.rotation = Quaternion.identity;
            }
            else
            {
                bus.transform.position = startPosition;
                bus.transform.rotation = Quaternion.identity;
            }
        }

        if (fareBoard != null) fareBoard.ClearAll();
        if (cityRouteManager != null) cityRouteManager.InitCityRoutes();
        if (roadStreamer != null) roadStreamer.InitRoad();
        if (perkService != null) perkService.ResetRunPerks();
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Flow/RunTimer.cs`

```csharp
using Framework.Core;
using UnityEngine;

public class RunTimer : MonoBehaviour
{
    [SerializeField] GameFlow flow;
    [SerializeField] float startTime = 90f;
    [SerializeField] float crashPenalty = 2f;

    float remaining;
    bool running;

    void Awake()
    {
        if (flow == null) flow = FindFirstObjectByType<GameFlow>();
    }

    void OnEnable()
    {
        EventBus.Subscribe<GameStateChanged>(OnState);
        EventBus.Subscribe<FareDelivered>(OnDelivered);
        EventBus.Subscribe<BusCrashed>(OnCrashed);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChanged>(OnState);
        EventBus.Unsubscribe<FareDelivered>(OnDelivered);
        EventBus.Unsubscribe<BusCrashed>(OnCrashed);
    }

    void OnState(GameStateChanged e)
    {
        running = e.Current == GameState.Playing;
        // Reanudar desde pausa NO reinicia el reloj
        if (running && e.Previous != GameState.Paused)
        {
            remaining = startTime;
            EventBus.Publish(new TimeChanged(remaining));
        }
    }

    void OnDelivered(FareDelivered e)
    {
        remaining += e.BonusTime;
        EventBus.Publish(new TimeChanged(Mathf.Max(remaining, 0f)));
    }

    void OnCrashed(BusCrashed _)
    {
        remaining -= crashPenalty;
        EventBus.Publish(new TimeChanged(Mathf.Max(remaining, 0f)));
    }

    void Update()
    {
        if (!running) return;

        remaining -= Time.deltaTime;
        EventBus.Publish(new TimeChanged(Mathf.Max(remaining, 0f)));

        if (remaining <= 0f)
        {
            running = false;
            if (flow != null) flow.RequestGameOver();
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/BusStop.cs`

```csharp
using Framework.Core;
using UnityEngine;

/// <summary>
/// Representa una parada de autobús a lo largo de una ruta.
/// Detecta la llegada del autobús, verifica que baje la velocidad y permanezca
/// detenido el tiempo necesario antes de notificar el evento de llegada (<see cref="BusArrivedAtStop"/>).
/// Controla también los indicadores visuales de recogida y bajada de pasajeros.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BusStop : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Índice de la parada en la secuencia de la ruta.")]
    [SerializeField] int stopIndex;

    [Tooltip("Nombre descriptivo de la parada para UI o depuración.")]
    [SerializeField] string stopName = "Parada";

    [Tooltip("Velocidad máxima hacia adelante (en m/s) a la que debe ir el bus para empezar a contar el tiempo de parada.")]
    [SerializeField] float maxEnterSpeed = 8f;

    [Tooltip("Tiempo mínimo en segundos que el bus debe permanecer por debajo de la velocidad máxima para completar la parada.")]
    [SerializeField] float dwellTime = 0.5f;

    [Header("Indicadores Visuales")]
    [Tooltip("Objeto visual que se activa cuando hay pasajeros esperando ser recogidos en esta parada.")]
    [SerializeField] GameObject indicatorPickup;

    [Tooltip("Objeto visual que se activa cuando esta parada es el destino para dejar pasajeros.")]
    [SerializeField] GameObject indicatorDropoff;

    /// <summary>
    /// Obtiene o establece el índice numérico de la parada dentro de la ruta.
    /// </summary>
    public int Index
    {
        get => stopIndex;
        set => stopIndex = value;
    }

    /// <summary>
    /// Nombre descriptivo asignado a esta parada.
    /// </summary>
    public string StopName => stopName;

    BusMotor bus;
    float timer;
    bool servedInThisVisit;

    void Awake()
    {
        SetState(hasPickup: false, hasDropoff: false);
    }

    /// <summary>
    /// Actualiza la visibilidad de los indicadores de recogida y bajada de pasajeros.
    /// </summary>
    /// <param name="hasPickup">Indica si hay pasajeros esperando para subir.</param>
    /// <param name="hasDropoff">Indica si hay pasajeros a bordo con destino a esta parada.</param>
    public void SetState(bool hasPickup, bool hasDropoff)
    {
        if (indicatorPickup != null) indicatorPickup.SetActive(hasPickup);
        if (indicatorDropoff != null) indicatorDropoff.SetActive(hasDropoff);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out BusMotor m))
        {
            bus = m;
            timer = 0f;
            servedInThisVisit = false;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out BusMotor m) && m == bus)
        {
            bus = null;
            timer = 0f;
            servedInThisVisit = false;
        }
    }

    /// <summary>
    /// Verifica si el autobús dentro del área de la parada mantiene una velocidad suficientemente baja
    /// durante el tiempo configurado (<see cref="dwellTime"/>) para publicar el evento de llegada.
    /// </summary>
    void Update()
    {
        if (bus == null || servedInThisVisit) return;

        // Requiere frenar dentro de la parada
        if (bus.ForwardSpeed > maxEnterSpeed)
        {
            timer = 0f;
            return;
        }

        timer += Time.deltaTime;
        if (timer >= dwellTime)
        {
            servedInThisVisit = true;
            EventBus.Publish(new BusArrivedAtStop(stopIndex));
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/CityRouteManager.cs`

```csharp
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

/// <summary>
/// Gestiona la red de rutas urbanas: llamadas de recogida en paradas,
/// asignación de paradas de entrega, visuales y publicación de métricas para la UI.
/// </summary>
public class CityRouteManager : MonoBehaviour
{
    [Header("Configuración de Ciudad")]
    [SerializeField] List<BusStop> cityStops = new();
    [SerializeField] FareBoard fareBoard;
    [SerializeField] int initialActiveCalls = 2; // Cantidad inicial de paradas llamando
    [SerializeField] int maxActiveCalls = 6;     // Límite máximo incremental de llamadas simultáneas
    [SerializeField] float parSpeed = 16f;     // m/s velocidad media esperada en ciudad

    [Header("Pasajeros por Viaje")]
    [SerializeField] int minPassengers = 1;
    [SerializeField] int maxPassengers = 4;

    [Header("RNG e Incremental")]
    [Tooltip("Tiempo mínimo y máximo (en segundos) de espera aleatoria antes de generar una nueva llamada.")]
    [SerializeField] Vector2 spawnIntervalRange = new Vector2(3f, 8f);
    [Tooltip("Cada cuántos segundos de juego aumenta la dificultad/frecuencia de llamadas.")]
    [SerializeField] float difficultyInterval = 60f;

    readonly Dictionary<int, BusStop> stopsByIndex = new();
    float spawnTimer;
    float nextSpawnTime;
    float totalPlayTime;
    int currentMaxCalls;

    void Awake()
    {
        if (fareBoard == null) fareBoard = FindFirstObjectByType<FareBoard>();

        // Si la lista está vacía, buscar todas las paradas en la escena automáticamente
        if (cityStops.Count == 0)
        {
            cityStops.AddRange(FindObjectsByType<BusStop>(FindObjectsSortMode.None));
        }

        // Limpiar nulos y referencias duplicadas
        var uniqueStops = new HashSet<BusStop>();
        for (int i = cityStops.Count - 1; i >= 0; i--)
        {
            if (cityStops[i] == null || !uniqueStops.Add(cityStops[i]))
            {
                cityStops.RemoveAt(i);
            }
        }

        // Asignar y registrar índices únicos garantizados
        stopsByIndex.Clear();
        for (int i = 0; i < cityStops.Count; i++)
        {
            cityStops[i].Index = i + 1;
            stopsByIndex[cityStops[i].Index] = cityStops[i];
        }

        if (cityStops.Count < 2)
        {
            Debug.LogWarning("CityRouteManager: Se necesitan al menos 2 paradas en la ciudad para que el origen y destino sean distintos.");
        }
    }

    void OnEnable()
    {
        EventBus.Subscribe<BusArrivedAtStop>(OnBusArrived);
        EventBus.Subscribe<FareDelivered>(OnFareDelivered);
        EventBus.Subscribe<GameStateChanged>(OnGameState);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<BusArrivedAtStop>(OnBusArrived);
        EventBus.Unsubscribe<FareDelivered>(OnFareDelivered);
        EventBus.Unsubscribe<GameStateChanged>(OnGameState);
    }

    void Start()
    {
        InitCityRoutes();
    }

    void OnGameState(GameStateChanged e)
    {
        if (e.Current == GameState.Playing && e.Previous != GameState.Paused)
        {
            InitCityRoutes();
        }
    }

    public void InitCityRoutes()
    {
        if (cityStops.Count < 2) return;

        totalPlayTime = 0f;
        currentMaxCalls = initialActiveCalls;
        ScheduleNextSpawn();

        // Resetear visuales de todas las paradas
        foreach (var stop in cityStops)
        {
            if (stop != null) stop.SetState(hasPickup: false, hasDropoff: false);
        }

        if (fareBoard != null) 
        {
            fareBoard.ClearAll();
        }

        // Generar llamadas iniciales en la ciudad
        for (int i = 0; i < initialActiveCalls; i++)
        {
            GenerateNewCall();
        }

        RefreshStopVisuals();
        UpdateWaypointObjective();
        PublishCounts();
    }

    void Update()
    {
        totalPlayTime += Time.deltaTime;

        // Incrementar dificultad progresivamente cada X segundos
        int targetCalls = initialActiveCalls + Mathf.FloorToInt(totalPlayTime / difficultyInterval);
        currentMaxCalls = Mathf.Min(targetCalls, maxActiveCalls);

        // Control de generación aleatoria por tiempo
        if (fareBoard != null && fareBoard.WaitingFares.Count < currentMaxCalls)
        {
            spawnTimer += Time.deltaTime;
            if (spawnTimer >= nextSpawnTime)
            {
                GenerateNewCall();
                ScheduleNextSpawn();
            }
        }
    }

    void ScheduleNextSpawn()
    {
        spawnTimer = 0f;
        nextSpawnTime = Random.Range(spawnIntervalRange.x, spawnIntervalRange.y);
    }

    /// <summary>
    /// Genera una solicitud de viaje garantizando que la parada de destino sea distinta a la de recogida.
    /// </summary>
    public void GenerateNewCall()
    {
        if (cityStops.Count < 2 || fareBoard == null) return;

        // 1) Elegir parada origen al azar
        int originIdx = Random.Range(0, cityStops.Count);
        BusStop originStop = cityStops[originIdx];

        // 2) Elegir parada destino ESTRICTAMENTE DIFERENTE
        int destIdx = Random.Range(0, cityStops.Count);
        int attempts = 0;
        while ((destIdx == originIdx || cityStops[destIdx].Index == originStop.Index || cityStops[destIdx] == originStop) && attempts < 50)
        {
            destIdx = Random.Range(0, cityStops.Count);
            attempts++;
        }

        // Búsqueda lineal de seguridad si el azar coincidió
        if (cityStops[destIdx].Index == originStop.Index)
        {
            for (int i = 0; i < cityStops.Count; i++)
            {
                if (cityStops[i].Index != originStop.Index)
                {
                    destIdx = i;
                    break;
                }
            }
        }

        BusStop destStop = cityStops[destIdx];

        // Validación definitiva: jamás pueden ser iguales
        if (destStop == null || destStop.Index == originStop.Index)
        {
            Debug.LogError("CityRouteManager: No se pudo encontrar una parada de destino diferente a la de origen.");
            return;
        }

        float dist = Vector3.Distance(originStop.transform.position, destStop.transform.position);
        // Factor de trazado vial urbano (las curvas y manzanas suelen ser ~1.3x la distancia en línea recta)
        dist *= 1.3f;
        float parTime = dist / Mathf.Max(parSpeed, 1f);

        int passengers = Random.Range(minPassengers, maxPassengers + 1);

        fareBoard.AddWaiting(new Fare
        {
            Origin = originStop.Index,
            Destination = destStop.Index,
            Passengers = passengers,
            Distance = dist,
            ParTime = parTime
        });

        RefreshStopVisuals();
        PublishCounts();
    }

    void OnBusArrived(BusArrivedAtStop e)
    {
        // Al llegar el autobús: se procesa la bajada y subida en FareBoard.
        // Actualizamos los estados visuales y las métricas de la ciudad.
        RefreshStopVisuals();
        UpdateWaypointObjective();
        PublishCounts();
    }

    void OnFareDelivered(FareDelivered e)
    {
        // Al bajarse los pasajeros y completarse la entrega:
        RefreshStopVisuals();
        UpdateWaypointObjective();
        PublishCounts();
    }

    /// <summary>
    /// Actualiza el estado visual (luces/indicadores) de cada parada de la ciudad:
    /// - hasPickup = true si hay pasajeros esperando en esa parada para subir.
    /// - hasDropoff = true si en el autobús van pasajeros que tienen como destino esa parada.
    /// </summary>
    void RefreshStopVisuals()
    {
        if (fareBoard == null) return;

        var waitingOrigins = new HashSet<int>();
        foreach (var f in fareBoard.WaitingFares) waitingOrigins.Add(f.Origin);

        var onboardDests = new HashSet<int>();
        foreach (var f in fareBoard.OnboardFares) onboardDests.Add(f.Destination);

        foreach (var kv in stopsByIndex)
        {
            int idx = kv.Key;
            BusStop stop = kv.Value;
            if (stop == null) continue;

            bool isPickup = waitingOrigins.Contains(idx);
            bool isDropoff = onboardDests.Contains(idx);
            stop.SetState(hasPickup: isPickup, hasDropoff: isDropoff);
        }
    }

    /// <summary>
    /// Publica los eventos con los conteos exactos de paradas esperando recogida y paradas esperando entrega.
    /// </summary>
    void PublishCounts()
    {
        if (fareBoard == null) return;

        var waitingOriginStops = new HashSet<int>();
        int totalWaitingPassengers = 0;
        foreach (var f in fareBoard.WaitingFares)
        {
            waitingOriginStops.Add(f.Origin);
            totalWaitingPassengers += f.Passengers;
        }

        var pendingDestStops = new HashSet<int>();
        int totalOnboardPassengers = 0;
        foreach (var f in fareBoard.OnboardFares)
        {
            pendingDestStops.Add(f.Destination);
            totalOnboardPassengers += f.Passengers;
        }

        // Publicar eventos específicos
        EventBus.Publish(new PickupStopsCountChanged(waitingOriginStops.Count, totalWaitingPassengers));
        EventBus.Publish(new DropoffStopsCountChanged(pendingDestStops.Count, totalOnboardPassengers));
    }

    /// <summary>
    /// Actualiza el destino de navegación de la flecha brújula (WaypointArrow):
    /// 1. Prioridad: Si hay pasajeros a bordo, apunta a la parada de bajada (Drop-off).
    /// 2. Si el bus está vacío: apunta a la parada de recogida activa (Pickup).
    /// </summary>
    public void UpdateWaypointObjective()
    {
        if (fareBoard == null) return;

        // 1) Si llevamos pasajeros a bordo, el objetivo es su parada de bajada (Drop-off)
        if (fareBoard.OnboardFares.Count > 0)
        {
            var firstOnboard = fareBoard.OnboardFares[0];
            if (stopsByIndex.TryGetValue(firstOnboard.Destination, out var destStop))
            {
                EventBus.Publish(new TargetDestinationChanged(
                    destStop.Index,
                    destStop.StopName,
                    destStop.transform.position,
                    hasTarget: true,
                    isDropOff: true
                ));
                return;
            }
        }

        // 2) Si el bus está vacío: el objetivo es la parada de recogida activa
        if (fareBoard.WaitingFares.Count > 0)
        {
            var firstWait = fareBoard.WaitingFares[0];
            if (stopsByIndex.TryGetValue(firstWait.Origin, out var originStop))
            {
                EventBus.Publish(new TargetDestinationChanged(
                    originStop.Index,
                    originStop.StopName,
                    originStop.transform.position,
                    hasTarget: true,
                    isDropOff: false
                ));
                return;
            }
        }

        // Sin objetivo activo
        EventBus.Publish(new TargetDestinationChanged(0, "Sin Ruta", Vector3.zero, false, false));
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/Fare.cs`

```csharp
using System;

[Serializable]
public class Fare
{
    public int Origin;
    public int Destination;
    public int Passengers;
    public float Distance;        // metros entre paradas
    public float ParTime;         // segundos "justos" de viaje
    public float PickedAt = -1f;  // Time.time al subir
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/FareBoard.cs`

```csharp
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

public class FareBoard : MonoBehaviour
{
    [SerializeField] BusMotor bus;
    [SerializeField] ReputationService reputation;
    [SerializeField] int baseCapacity = 6;
    [SerializeField] float baseBonusTime = 4f;

    readonly List<Fare> waiting = new();
    readonly List<Fare> onboard = new();

    public IReadOnlyList<Fare> WaitingFares => waiting;
    public IReadOnlyList<Fare> OnboardFares => onboard;

    public int Capacity => bus != null && bus.Stats != null
        ? Mathf.RoundToInt(bus.Stats.Get(StatType.Capacity, baseCapacity))
        : baseCapacity;

    public int OnboardCount => Count(onboard);

    void Awake()
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
        if (reputation == null) reputation = FindFirstObjectByType<ReputationService>();
    }

    void OnEnable()  => EventBus.Subscribe<BusArrivedAtStop>(OnArrived);
    void OnDisable() => EventBus.Unsubscribe<BusArrivedAtStop>(OnArrived);

    public void AddWaiting(Fare f)
    {
        if (f != null) waiting.Add(f);
    }

    public void ClearAll()
    {
        waiting.Clear();
        onboard.Clear();
        Publish();
    }

    void OnArrived(BusArrivedAtStop e)
    {
        // 1) BAJADA: Pasajeros que llegaron a su destino en esta parada
        for (int i = onboard.Count - 1; i >= 0; i--)
        {
            Fare f = onboard[i];
            if (f.Destination != e.StopIndex) continue;

            // En este momento exacto se contabiliza el pago, la reputación y el tiempo
            float repMult = reputation != null ? reputation.GetReputationMultiplier(f.Origin) : 1f;
            float reward = FareCalculator.Reward(f, Time.time, bus != null ? bus.Stats : null, repMult);
            float timeBonusMod = bus != null && bus.Stats != null ? bus.Stats.Get(StatType.TimeBonus, 1f) : 1f;
            float bonus = baseBonusTime * timeBonusMod;
            float ratio = FareCalculator.CalculateTimeRatio(f, Time.time);

            onboard.RemoveAt(i);
            EventBus.Publish(new FareDelivered(f.Origin, f.Destination, f.Passengers, reward, bonus, ratio));
        }

        // 2) SUBIDA: Pasajeros que están esperando en esta parada de entrada
        int free = Capacity - Count(onboard);
        for (int i = 0; i < waiting.Count; i++)
        {
            Fare f = waiting[i];
            if (f.Origin != e.StopIndex || f.Passengers > free) continue;

            f.PickedAt = Time.time;
            onboard.Add(f);
            waiting.RemoveAt(i--);
            free -= f.Passengers;
        }

        Publish();
    }

    static int Count(List<Fare> list)
    {
        int n = 0;
        foreach (var f in list) n += f.Passengers;
        return n;
    }

    void Publish() => EventBus.Publish(new FaresChanged(Count(onboard), Capacity));
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/FareCalculator.cs`

```csharp
using UnityEngine;

public static class FareCalculator
{
    public const float RatePerMeterPerPassenger = 0.1f;

    public static float Reward(Fare f, float now, BusStats stats, float reputationMultiplier = 1f)
    {
        float elapsed = Mathf.Max(now - f.PickedAt, 0.01f);
        // ratio > 1 = llegaste antes del tiempo justo
        float timeRatio = f.ParTime / elapsed;
        float timeFactor = Mathf.Clamp(timeRatio, 0.4f, 1.6f);
        float basePay = f.Distance * f.Passengers * RatePerMeterPerPassenger;
        float statMult = stats != null ? stats.Get(StatType.FareMultiplier, 1f) : 1f;

        return basePay * timeFactor * statMult * reputationMultiplier;
    }

    public static float CalculateTimeRatio(Fare f, float now)
    {
        float elapsed = Mathf.Max(now - f.PickedAt, 0.01f);
        return f.ParTime / elapsed;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/ReputationService.cs`

```csharp
using System;
using System.Collections.Generic;
using Framework.Core;
using Framework.Save;
using UnityEngine;

/// <summary>
/// Servicio que gestiona la reputación en las diferentes paradas de autobús.
/// La reputación aumenta con entregas a tiempo y disminuye con retrasos, afectando los multiplicadores de ganancia.
/// </summary>
public class ReputationService : MonoBehaviour, ISaveable
{
    /// <summary>
    /// Estructura de datos para persistir el progreso de reputación en cada parada.
    /// </summary>
    [Serializable]
    class SaveData
    {
        public int[] stopIndices;
        public int[] levels;
        public float[] points;
    }

    [Header("Configuración")]
    [Tooltip("Puntos requeridos para subir al siguiente nivel de parada.")]
    [SerializeField] float pointsPerLevel = 100f;
    [Tooltip("Puntos base ganados al entregar pasajeros a tiempo.")]
    [SerializeField] float onTimeReputationGain = 25f;
    [Tooltip("Puntos base perdidos al entregar pasajeros con retraso.")]
    [SerializeField] float lateReputationLoss = 15f;

    readonly Dictionary<int, float> reputationPoints = new();
    readonly Dictionary<int, int> stopLevels = new();

    /// <summary>Identificador para el sistema de guardado.</summary>
    public string SaveId => "game.reputation";

    void OnEnable()
    {
        SaveRegistry.Register(this);
        EventBus.Subscribe<FareDelivered>(OnDelivered);
    }

    void OnDisable()
    {
        SaveRegistry.Unregister(this);
        EventBus.Unsubscribe<FareDelivered>(OnDelivered);
    }

    /// <summary>
    /// Obtiene el nivel actual de reputación de una parada específica.
    /// </summary>
    /// <param name="stopIndex">Índice o ID de la parada.</param>
    /// <returns>Nivel de la parada (mínimo 1).</returns>
    public int GetStopLevel(int stopIndex)
    {
        return stopLevels.TryGetValue(stopIndex, out int lvl) ? lvl : 1;
    }

    /// <summary>
    /// Calcula el multiplicador de dinero basado en el nivel de reputación de la parada.
    /// </summary>
    /// <param name="stopIndex">Índice de la parada.</param>
    /// <returns>Multiplicador (ej: Nivel 2 = 1.15x).</returns>
    public float GetReputationMultiplier(int stopIndex)
    {
        int lvl = GetStopLevel(stopIndex);
        // Nivel 1 = 1.0x, Nivel 2 = 1.15x, Nivel 3 = 1.30x...
        return 1f + (lvl - 1) * 0.15f;
    }

    /// <summary>
    /// Actualiza la reputación basándose en el desempeño de la entrega actual.
    /// </summary>
    /// <param name="e">Datos del evento de entrega.</param>
    void OnDelivered(FareDelivered e)
    {
        int stop = e.OriginStop;
        float current = reputationPoints.TryGetValue(stop, out float pts) ? pts : 0f;
        int lvl = GetStopLevel(stop);

        if (e.TimeRatio >= 1f)
        {
            // Entregado a tiempo o antes
            float bonus = onTimeReputationGain * Mathf.Clamp(e.TimeRatio, 1f, 1.5f);
            current += bonus;
        }
        else
        {
            // Entregado con retraso
            current -= lateReputationLoss * (1f - e.TimeRatio);
        }

        // Subir o bajar de nivel si cruza el umbral
        while (current >= pointsPerLevel)
        {
            current -= pointsPerLevel;
            lvl++;
        }
        while (current < 0f && lvl > 1)
        {
            lvl--;
            current += pointsPerLevel;
        }

        reputationPoints[stop] = current;
        stopLevels[stop] = lvl;

        EventBus.Publish(new StopReputationChanged(stop, lvl, current));
    }

    /// <summary>
    /// Reinicia los datos de reputación si fuera necesario para una nueva partida.
    /// </summary>
    public void ResetForNewRun()
    {
        // En una jam podemos optar por mantener los niveles o reiniciar según el diseño
    }

    /// <summary>
    /// Captura el estado de reputación de todas las paradas para su guardado.
    /// </summary>
    public string Capture()
    {
        var data = new SaveData
        {
            stopIndices = new int[stopLevels.Count],
            levels = new int[stopLevels.Count],
            points = new float[stopLevels.Count]
        };

        int i = 0;
        foreach (var kv in stopLevels)
        {
            data.stopIndices[i] = kv.Key;
            data.levels[i] = kv.Value;
            data.points[i] = reputationPoints.TryGetValue(kv.Key, out float p) ? p : 0f;
            i++;
        }
        return JsonUtility.ToJson(data);
    }

    /// <summary>
    /// Restaura los datos de reputación desde un JSON.
    /// </summary>
    public void Restore(string json)
    {
        if (string.IsNullOrEmpty(json)) return;
        var data = JsonUtility.FromJson<SaveData>(json);
        stopLevels.Clear();
        reputationPoints.Clear();

        if (data?.stopIndices != null)
        {
            for (int i = 0; i < data.stopIndices.Length; i++)
            {
                stopLevels[data.stopIndices[i]] = data.levels[i];
                reputationPoints[data.stopIndices[i]] = data.points[i];
            }
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Routes/RouteEvents.cs`

```csharp
using UnityEngine;

public readonly struct BusArrivedAtStop
{
    public readonly int StopIndex;
    public BusArrivedAtStop(int stopIndex) => StopIndex = stopIndex;
}

public readonly struct FareDelivered
{
    public readonly int OriginStop;
    public readonly int DestinationStop;
    public readonly int Passengers;
    public readonly float Reward;
    public readonly float BonusTime;
    public readonly float TimeRatio; // > 1 a tiempo / antes, < 1 con retraso

    public FareDelivered(int originStop, int destinationStop, int passengers, float reward, float bonusTime, float timeRatio)
    {
        OriginStop = originStop;
        DestinationStop = destinationStop;
        Passengers = passengers;
        Reward = reward;
        BonusTime = bonusTime;
        TimeRatio = timeRatio;
    }
}

public readonly struct FaresChanged
{
    public readonly int Onboard;
    public readonly int Capacity;
    public FaresChanged(int onboard, int capacity)
    {
        Onboard = onboard;
        Capacity = capacity;
    }
}

public readonly struct StopReputationChanged
{
    public readonly int StopIndex;
    public readonly int Level;
    public readonly float Reputation;

    public StopReputationChanged(int stopIndex, int level, float reputation)
    {
        StopIndex = stopIndex;
        Level = level;
        Reputation = reputation;
    }
}

public readonly struct TargetDestinationChanged
{
    public readonly int StopIndex;
    public readonly string StopName;
    public readonly Vector3 Position;
    public readonly bool HasTarget;
    public readonly bool IsDropOff; // true = destino de bajada, false = parada de recogida

    public TargetDestinationChanged(int stopIndex, string stopName, Vector3 position, bool hasTarget, bool isDropOff)
    {
        StopIndex = stopIndex;
        StopName = stopName;
        Position = position;
        HasTarget = hasTarget;
        IsDropOff = isDropOff;
    }
}

/// <summary>
/// Evento que notifica la cantidad de paradas de la ciudad que están esperando recogida.
/// </summary>
public readonly struct PickupStopsCountChanged
{
    public readonly int WaitingStopsCount;
    public readonly int TotalWaitingPassengers;

    public PickupStopsCountChanged(int waitingStopsCount, int totalWaitingPassengers)
    {
        WaitingStopsCount = waitingStopsCount;
        TotalWaitingPassengers = totalWaitingPassengers;
    }
}

/// <summary>
/// Evento que notifica la cantidad de paradas destino pendientes de entrega según los pasajeros a bordo.
/// </summary>
public readonly struct DropoffStopsCountChanged
{
    public readonly int PendingDropoffStopsCount;
    public readonly int TotalOnboardPassengers;

    public DropoffStopsCountChanged(int pendingDropoffStopsCount, int totalOnboardPassengers)
    {
        PendingDropoffStopsCount = pendingDropoffStopsCount;
        TotalOnboardPassengers = totalOnboardPassengers;
    }
}

/// <summary>
/// Evento de conveniencia que reporta el total de llamadas en espera.
/// </summary>
public readonly struct CityCallsUpdated
{
    public readonly int WaitingCalls;
    public CityCallsUpdated(int waitingCalls) => WaitingCalls = waitingCalls;
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Track/RoadStreamer.cs`

```csharp
using System.Collections.Generic;
using UnityEngine;

public class RoadStreamer : MonoBehaviour
{
    [Header("Bus Target")]
    [SerializeField] Transform bus;

    [Header("Carretera")]
    [SerializeField] GameObject roadSegmentPrefab;
    [SerializeField] int totalSegments = 6;
    [SerializeField] float segmentLength = 60f;

    [Header("Paradas")]
    [SerializeField] GameObject busStopPrefab;
    [SerializeField] FareBoard fareBoard;
    [SerializeField] float stopSpacing = 300f;
    [SerializeField] float parSpeed = 20f; // m/s base para calcular ParTime

    [Header("Tráfico")]
    [SerializeField] GameObject trafficCarPrefab;
    [SerializeField] int trafficPoolSize = 15;
    [SerializeField] float trafficSpawnInterval = 2.5f;
    [SerializeField] float trafficSpawnDistance = 150f;
    [SerializeField] float[] lanePositionsX = new float[] { -3.5f, 0f, 3.5f };

    readonly List<GameObject> activeSegments = new();
    readonly List<GameObject> trafficPool = new();
    readonly List<GameObject> activeTraffic = new();
    readonly List<BusStop> activeStops = new();

    float nextSpawnZ;
    float nextStopZ;
    int nextStopIndex;
    float trafficTimer;

    void Awake()
    {
        if (bus == null)
        {
            var motor = FindFirstObjectByType<BusMotor>();
            if (motor != null) bus = motor.transform;
        }
        if (fareBoard == null) fareBoard = FindFirstObjectByType<FareBoard>();

        InitTrafficPool();
    }

    void Start()
    {
        InitRoad();
    }

    void InitTrafficPool()
    {
        if (trafficCarPrefab == null) return;
        for (int i = 0; i < trafficPoolSize; i++)
        {
            GameObject car = Instantiate(trafficCarPrefab, transform);
            car.SetActive(false);
            trafficPool.Add(car);
        }
    }

    public void InitRoad()
    {
        // Limpiar segmentos previos si existen
        foreach (var seg in activeSegments)
        {
            if (seg != null) Destroy(seg);
        }
        activeSegments.Clear();

        foreach (var stop in activeStops)
        {
            if (stop != null) Destroy(stop.gameObject);
        }
        activeStops.Clear();

        // Limpiar tráfico activo
        foreach (var car in activeTraffic)
        {
            car.SetActive(false);
            trafficPool.Add(car);
        }
        activeTraffic.Clear();

        nextSpawnZ = 0f;
        nextStopZ = stopSpacing;
        nextStopIndex = 1;
        trafficTimer = 0f;

        if (roadSegmentPrefab == null) return;

        for (int i = 0; i < totalSegments; i++)
        {
            GameObject seg = Instantiate(roadSegmentPrefab, new Vector3(0f, 0f, nextSpawnZ), Quaternion.identity, transform);
            activeSegments.Add(seg);
            nextSpawnZ += segmentLength;
        }
    }

    void Update()
    {
        if (bus == null) return;

        float busZ = bus.position.z;

        // 1) Reciclar segmentos de carretera
        if (activeSegments.Count > 0)
        {
            GameObject first = activeSegments[0];
            if (busZ - first.transform.position.z > segmentLength * 1.5f)
            {
                activeSegments.RemoveAt(0);
                first.transform.position = new Vector3(0f, 0f, nextSpawnZ);
                activeSegments.Add(first);
                nextSpawnZ += segmentLength;
            }
        }

        // 2) Colocar paradas periódicas
        if (busZ + (totalSegments * segmentLength * 0.8f) >= nextStopZ)
        {
            PlaceBusStop(nextStopIndex, nextStopZ);
            nextStopIndex++;
            nextStopZ += stopSpacing;
        }

        // 3) Gestionar tráfico (spawning y retorno al pool)
        trafficTimer += Time.deltaTime;
        if (trafficTimer >= trafficSpawnInterval)
        {
            trafficTimer = 0f;
            TrySpawnTraffic(busZ);
        }

        RecyclePassedTraffic(busZ);
    }

    void PlaceBusStop(int index, float z)
    {
        if (busStopPrefab == null) return;

        // Colocar la parada junto a la vía (por ejemplo, carril derecho)
        Vector3 stopPos = new Vector3(lanePositionsX[lanePositionsX.Length - 1] + 1.5f, 0f, z);
        GameObject stopGo = Instantiate(busStopPrefab, stopPos, Quaternion.identity, transform);
        var stopComp = stopGo.GetComponent<BusStop>();
        if (stopComp != null)
        {
            stopComp.Index = index;
            activeStops.Add(stopComp);
        }

        // Generar pasajeros para esta parada
        if (fareBoard != null)
        {
            int groups = Random.Range(1, 4); // 1 a 3 grupos
            for (int g = 0; g < groups; g++)
            {
                int dest = index + Random.Range(1, 4);
                float dist = (dest - index) * stopSpacing;
                fareBoard.AddWaiting(new Fare
                {
                    Origin = index,
                    Destination = dest,
                    Passengers = Random.Range(1, 4),
                    Distance = dist,
                    ParTime = dist / Mathf.Max(parSpeed, 1f)
                });
            }
        }
    }

    void TrySpawnTraffic(float busZ)
    {
        if (trafficPool.Count == 0 || lanePositionsX == null || lanePositionsX.Length == 0) return;

        // Elegir 1 o 2 carriles al azar (NUNCA todos para dejar paso libre)
        int maxLanesToBlock = Mathf.Max(1, lanePositionsX.Length - 1);
        int lanesToBlock = Random.Range(1, maxLanesToBlock + 1);

        var availableLanes = new List<float>(lanePositionsX);
        for (int i = 0; i < lanesToBlock; i++)
        {
            if (availableLanes.Count == 0 || trafficPool.Count == 0) break;

            int laneIdx = Random.Range(0, availableLanes.Count);
            float laneX = availableLanes[laneIdx];
            availableLanes.RemoveAt(laneIdx);

            GameObject car = trafficPool[trafficPool.Count - 1];
            trafficPool.RemoveAt(trafficPool.Count - 1);

            float spawnZ = busZ + trafficSpawnDistance + Random.Range(-5f, 15f);
            car.transform.position = new Vector3(laneX, 0f, spawnZ);
            car.transform.rotation = Quaternion.identity;
            car.SetActive(true);
            activeTraffic.Add(car);
        }
    }

    void RecyclePassedTraffic(float busZ)
    {
        for (int i = activeTraffic.Count - 1; i >= 0; i--)
        {
            GameObject car = activeTraffic[i];
            if (car == null || busZ - car.transform.position.z > 30f)
            {
                activeTraffic.RemoveAt(i);
                if (car != null)
                {
                    car.SetActive(false);
                    trafficPool.Add(car);
                }
            }
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/CityStopsWidget.cs`

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;

/// <summary>
/// Widget del HUD que muestra en pantalla la cantidad de paradas esperando recogida
/// y la cantidad de paradas de entrega pendientes.
/// </summary>
public class CityStopsWidget : MonoBehaviour
{
    [Header("Etiquetas TMP")]
    [Tooltip("Texto para mostrar las paradas que tienen pasajeros esperando subir.")]
    [SerializeField] TMP_Text pickupStopsLabel;

    [Tooltip("Texto para mostrar las paradas de destino donde deben bajarse pasajeros.")]
    [SerializeField] TMP_Text dropoffStopsLabel;

    [Header("Formato de Texto")]
    [SerializeField] string pickupPrefix = "Paradas por recoger: ";
    [SerializeField] string dropoffPrefix = "Paradas por entregar: ";

    void OnEnable()
    {
        EventBus.Subscribe<PickupStopsCountChanged>(OnPickupStopsChanged);
        EventBus.Subscribe<DropoffStopsCountChanged>(OnDropoffStopsChanged);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<PickupStopsCountChanged>(OnPickupStopsChanged);
        EventBus.Unsubscribe<DropoffStopsCountChanged>(OnDropoffStopsChanged);
    }

    void OnPickupStopsChanged(PickupStopsCountChanged e)
    {
        if (pickupStopsLabel != null)
        {
            pickupStopsLabel.text = $"{pickupPrefix}{e.WaitingStopsCount}";
        }
    }

    void OnDropoffStopsChanged(DropoffStopsCountChanged e)
    {
        if (dropoffStopsLabel != null)
        {
            dropoffStopsLabel.text = $"{dropoffPrefix}{e.PendingDropoffStopsCount}";
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/GameOverScreen.cs`

```csharp
using Framework.UI;

public class GameOverScreen : UIScreen { }
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/MainManuScreen.cs`

```csharp
using Framework.UI;

public class MainMenuScreen : UIScreen { }
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/MoneyWidget.cs`

```csharp
using Framework.Core;
using Framework.UI;
using TMPro;
using UnityEngine;

/// <summary>
/// Widget de interfaz de usuario que muestra la cantidad actual de dinero del jugador.
/// Se actualiza automáticamente cuando se publica un evento <see cref="MoneyChanged"/>.
/// </summary>
public class MoneyWidget : EventWidget<MoneyChanged>
{
    [Tooltip("Etiqueta de texto donde se mostrará el dinero.")]
    [SerializeField] TMP_Text label;

    /// <summary>
    /// Se llama cuando se recibe un evento <see cref="MoneyChanged"/>.
    /// Actualiza el texto de la etiqueta con el nuevo valor de dinero formateado.
    /// </summary>
    /// <param name="e">Datos del evento que contienen la cantidad de dinero.</param>
    protected override void OnEvent(MoneyChanged e)
    {
        if (label != null) label.text = $"${e.Money:N0}";
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/PassengersWidget.cs`

```csharp
using Framework.UI;
using TMPro;
using UnityEngine;

/// <summary>
/// Widget de interfaz de usuario que muestra la ocupación de pasajeros en el autobús.
/// Se actualiza automáticamente cuando cambia la cantidad de pasajeros o la capacidad (<see cref="FaresChanged"/>).
/// </summary>
public class PassengersWidget : EventWidget<FaresChanged>
{
    [Tooltip("Etiqueta de texto donde se mostrará el conteo de pasajeros (ej: 5 / 20).")]
    [SerializeField] TMP_Text label;

    /// <summary>
    /// Se llama cuando se recibe un evento <see cref="FaresChanged"/>.
    /// Actualiza la etiqueta con la relación actual de pasajeros a bordo frente a la capacidad total.
    /// </summary>
    /// <param name="e">Datos del evento con la ocupación y capacidad actual.</param>
    protected override void OnEvent(FaresChanged e)
    {
        if (label != null) label.text = $"{e.Onboard} / {e.Capacity}";
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/PauseScreen.cs`

```csharp
using Framework.UI;

public class PauseScreen : UIScreen { }
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/ShopScreen.cs`

```csharp
using Framework.Core;
using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pantalla de la tienda donde el jugador puede comprar mejoras y comenzar una nueva partida.
/// </summary>
public class ShopScreen : UIScreen
{
    [Header("Servicios")]
    [SerializeField] UpgradeService upgradeService;
    [SerializeField] Wallet wallet;
    [SerializeField] GameFlow flow;

    [Header("Elementos de UI")]
    [SerializeField] TMP_Text moneyLabel;

    #region 
    [SerializeField] UpgradeContainer[] containers;
    [SerializeField] Button refreshButton;
    [SerializeField] int refreshCost = 3;
    public void RefreshContainers(int cost = 1)
    {
        if (!wallet.TrySpend(refreshCost * cost))
        {
            return;
        }

        UpgradeData[] datas = upgradeService.ReturnRandomUpgradeDataArray();
        Debug.Log(datas.Length);

        for (int i = 0; i < datas.Length; i++)
        {
            containers[i].SetContainer(datas[i], upgradeService.Level(datas[i]));
        }
    }
    public void ChangeContainersFirstTime()
    {
        RefreshContainers(0);
    }
    void ChangeContainers()
    {
        RefreshContainers();
    }
    #endregion

    /// <summary>
    /// Inicializa las dependencias buscando los servicios necesarios en la escena si no están asignados.
    /// Importante: Llama a base.Awake() para registrar el CanvasGroup y arrancar con alpha = 0.
    /// </summary>
    protected override void Awake()
    {
        base.Awake();

        if (upgradeService == null) upgradeService = FindFirstObjectByType<UpgradeService>();
        if (wallet == null) wallet = FindFirstObjectByType<Wallet>();
        if (flow == null) flow = FindFirstObjectByType<GameFlow>();

        refreshButton.onClick.AddListener(ChangeContainers);
    }

    /// <summary>
    /// Muestra la pantalla de la tienda, refresca la UI y se suscribe a eventos relevantes.
    /// Se invoca automáticamente cuando la pantalla pasa a ser visible (Show).
    /// </summary>
    protected override void OnShown()
    {
        base.OnShown();
        RefreshUI();
        EventBus.Subscribe<MoneyChanged>(OnMoneyChanged);
        EventBus.Subscribe<UpgradeBought>(OnUpgradeBought);
    }

    /// <summary>
    /// Oculta la pantalla de la tienda y se desuscribe de los eventos.
    /// Se invoca automáticamente cuando la pantalla se oculta (Hide).
    /// </summary>
    protected override void OnHidden()
    {
        base.OnHidden();
        EventBus.Unsubscribe<MoneyChanged>(OnMoneyChanged);
        EventBus.Unsubscribe<UpgradeBought>(OnUpgradeBought);
    }

    /// <summary>
    /// Maneja el cambio de dinero del jugador.
    /// </summary>
    /// <param name="e">Datos del evento de cambio de dinero.</param>
    void OnMoneyChanged(MoneyChanged e) => RefreshMoney(e.Money);

    /// <summary>
    /// Maneja el evento de compra de una mejora para refrescar la interfaz.
    /// </summary>
    /// <param name="_">Datos del evento de mejora comprada.</param>
    void OnUpgradeBought(UpgradeBought _) => RefreshUI();

    /// <summary>
    /// Refresca los elementos visuales de la tienda (como el dinero actual).
    /// </summary>
    void RefreshUI()
    {
        if (wallet != null) RefreshMoney(wallet.Money);
    }

    /// <summary>
    /// Actualiza el texto que muestra el dinero disponible.
    /// </summary>
    /// <param name="amount">Cantidad de dinero a mostrar.</param>
    void RefreshMoney(int amount)
    {
        if (moneyLabel != null) moneyLabel.text = $"${amount:N0}";
    }

    /// <summary>
    /// Intenta comprar una mejora específica a través del servicio de mejoras.
    /// </summary>
    /// <param name="upgrade">Datos de la mejora a comprar.</param>
    public bool BuyUpgrade(UpgradeData upgrade)
    {
        bool b = false;
        if (upgradeService != null && upgrade != null)
        {
            b = upgradeService.TryBuy(upgrade);
        }
        return b;
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/SpeedWidget.cs`

```csharp
using Framework.UI;
using TMPro;
using UnityEngine;

/// <summary>
/// Widget de interfaz de usuario que muestra la velocidad actual del autobús.
/// Se actualiza automáticamente mediante el evento <see cref="BusSpeedChanged"/>.
/// </summary>
public class SpeedWidget : EventWidget<BusSpeedChanged>
{
    [Tooltip("Etiqueta de texto donde se mostrará la velocidad.")]
    [SerializeField] TMP_Text label;

    /// <summary>
    /// Se llama cuando se recibe un evento <see cref="BusSpeedChanged"/>.
    /// Convierte la velocidad de m/s a km/h y actualiza la etiqueta de texto.
    /// </summary>
    /// <param name="e">Datos del evento con la velocidad actual.</param>
    protected override void OnEvent(BusSpeedChanged e)
    {
        if (label != null) label.text = $"{e.Speed * 3.6f:F0} km/h";
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/TimerWidget.cs`

```csharp
using Framework.Core;
using Framework.UI;
using TMPro;
using UnityEngine;

/// <summary>
/// Widget de interfaz de usuario que muestra el tiempo restante de la partida.
/// Se actualiza automáticamente cuando cambia el tiempo del juego (<see cref="TimeChanged"/>).
/// </summary>
public class TimerWidget : EventWidget<TimeChanged>
{
    [Tooltip("Etiqueta de texto donde se mostrará el cronómetro formateado (MM:SS).")]
    [SerializeField] TMP_Text label;

    /// <summary>
    /// Se llama cuando se recibe un evento <see cref="TimeChanged"/>.
    /// Formatea el tiempo restante en minutos y segundos y lo muestra en la etiqueta.
    /// </summary>
    /// <param name="e">Datos del evento con el tiempo restante en segundos.</param>
    protected override void OnEvent(TimeChanged e)
    {
        if (label == null) return;
        int totalSec = Mathf.CeilToInt(e.Remaining);
        int min = totalSec / 60;
        int sec = totalSec % 60;
        label.text = $"{min:D2}:{sec:D2}";
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/UIFlowController.cs`

```csharp
using Framework.Core;
using Framework.UI;
using UnityEngine;

/// <summary>
/// Controla el flujo de la interfaz de usuario basándose en el estado global del juego.
/// Utiliza ScreenManager para apilar y desapilar pantallas ordenadamente.
/// </summary>
public class UIFlowController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] ScreenManager screens;

    [Header("Pantallas")]
    [SerializeField] UIScreen hudScreen;
    [SerializeField] UIScreen menuScreen;
    [SerializeField] UIScreen pauseScreen;
    [SerializeField] UIScreen gameOverScreen;
    [SerializeField] UIScreen shopScreen;

    void Awake()
    {
        if (screens == null) screens = GetComponent<ScreenManager>();

    }

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnGameStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnGameStateChanged);

    void Start()
    {
        // Garantiza que al iniciar el juego se muestre la pantalla correcta según GameFlow,
        // incluso si el evento inicial se disparó antes de OnEnable.
        var flow = FindFirstObjectByType<GameFlow>();
        GameState initial = flow != null ? flow.CurrentState : GameState.Menu;
        ApplyState(initial, GameState.Menu);
    }

    void OnGameStateChanged(GameStateChanged e)
    {
        ApplyState(e.Current, e.Previous);
    }

    void ApplyState(GameState current, GameState previous)
    {
        if (screens == null) return;

        switch (current)
        {
            case GameState.Menu:
                screens.Clear();
                if (menuScreen != null) screens.Push(menuScreen);
                break;

            case GameState.Playing:
                // Si venimos de Pausa, basta con hacer Pop() de la pantalla de pausa
                if (previous == GameState.Paused && screens.ActiveScreensCount > 1)
                {
                    screens.Pop();
                }
                else
                {
                    screens.Clear();
                    if (hudScreen != null) screens.Push(hudScreen);
                }
                break;

            case GameState.Paused:
                // Apilar la pausa encima del HUD sin destruirlo
                if (pauseScreen != null)
                {
                    screens.Push(pauseScreen, hidePrevious: false);
                }
                break;

            case GameState.GameOver:
                screens.Clear();
                if (gameOverScreen != null) screens.Push(gameOverScreen);
                break;

            case GameState.Shop:
                screens.Clear();
                if (shopScreen != null) screens.Push(shopScreen);
                break;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/UITestPublisher.cs`

```csharp
using Framework.Core;
using UnityEngine;

public class UITestPublisher : MonoBehaviour
{
    int score;

    [ContextMenu("Test: +10 puntos")]
    void AddScore()
    {
        score += 10;
        EventBus.Publish(new ScoreChanged(score));
    }
    
    [ContextMenu("Test: mostrar promt")]
    void ShowPromt() => EventBus.Publish(new InteractPromptChanged("Abrir puerta"));

    [ContextMenu("Test: ocultar promt")]
    void HidePromt() => EventBus.Publish(new InteractPromptChanged(null));
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/UI/WaypointArrow.cs`

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;

public class WaypointArrow : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform busTransform;
    [SerializeField] Transform arrowVisual;
    [SerializeField] TMP_Text labelDistance;
    [SerializeField] TMP_Text labelStopName;

    [Header("Ajustes")]
    [SerializeField] float heightOffset = 3.5f;
    [SerializeField] Color pickupColor = Color.green;
    [SerializeField] Color dropoffColor = Color.yellow;
    [SerializeField] MeshRenderer arrowRenderer;

    Vector3 targetPosition;
    bool hasTarget;
    bool isDropOff;

    void Awake()
    {
        if (busTransform == null)
        {
            var motor = FindFirstObjectByType<BusMotor>();
            if (motor != null) busTransform = motor.transform;
        }
    }

    void OnEnable()  => EventBus.Subscribe<TargetDestinationChanged>(OnTargetChanged);
    void OnDisable() => EventBus.Unsubscribe<TargetDestinationChanged>(OnTargetChanged);

    void OnTargetChanged(TargetDestinationChanged e)
    {
        hasTarget = e.HasTarget;
        targetPosition = e.Position;
        isDropOff = e.IsDropOff;

        if (arrowVisual != null) arrowVisual.gameObject.SetActive(hasTarget);
        if (labelStopName != null)
        {
            labelStopName.text = hasTarget
                ? (isDropOff ? $"DESTINO: {e.StopName}" : $"PASAJEROS EN: {e.StopName}")
                : "";
        }

        if (arrowRenderer != null)
        {
            arrowRenderer.material.color = isDropOff ? dropoffColor : pickupColor;
        }
    }

    void LateUpdate()
    {
        if (busTransform == null || !hasTarget)
        {
            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
            return;
        }

        // Posicionar sobre el techo del autobús
        transform.position = busTransform.position + Vector3.up * heightOffset;

        // Apuntar horizontalmente hacia la parada objetivo en la ciudad
        Vector3 dir = targetPosition - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(dir);
        }

        // Mostrar distancia en metros
        if (labelDistance != null)
        {
            float dist = Vector3.Distance(busTransform.position, targetPosition);
            labelDistance.text = $"{dist:F0} m";
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_GameEncava/Visual25D/Billboard.cs`

```csharp
using UnityEngine;

public class Billboard : MonoBehaviour
{
    [SerializeField] bool lockY = true;   // true: solo gira en horizontal (no se acuesta)
    Transform cam;

    void Start()
    {
        if (Camera.main != null)
        {
            cam = Camera.main.transform;
        }
    }

    void LateUpdate()
    {
        if (cam == null)
        {
            if (Camera.main != null) cam = Camera.main.transform;
            else return;
        }

        Vector3 f = cam.forward;
        if (lockY) f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(f);
    }
}
```

### 18.3 Scripts del Framework (Assets/_Frameworks)

#### `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/CameraRigSwitcher.cs`

```csharp
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    public enum CameraMode
    {
        FirstPerson,
        ThirdPerson,
        Follow2D
    }

    public class CameraRigSwitcher : MonoBehaviour
    {
        [Header("Cámaras virtuales")]
        [SerializeField] CinemachineCamera firstPerson;
        [SerializeField] CinemachineCamera thirdPerson;
        [SerializeField] CinemachineCamera follow2D;

        [Header("Opcional")]
        [SerializeField] LookRotator firstPersonLook;
        [SerializeField] LookRotator thirdPersonLook;
        [SerializeField] GameObject playerVisual;   // se oculta en 1ª persona

        [SerializeField] CameraMode startMode = CameraMode.ThirdPerson;

        const int ActivePriority = 20;
        const int InactivePriority = 0;

        public CameraMode Current { get; private set; }

        void Start() => Switch(startMode);

        public void Switch(CameraMode mode)
        {
            SetPriority(firstPerson, mode == CameraMode.FirstPerson);
            SetPriority(thirdPerson, mode == CameraMode.ThirdPerson);
            SetPriority(follow2D,    mode == CameraMode.Follow2D);

            if (firstPersonLook != null && startMode.Equals(firstPerson)) firstPersonLook.enabled = mode == CameraMode.FirstPerson;
            if (thirdPersonLook != null && startMode.Equals(thirdPerson)) thirdPersonLook.enabled = mode == CameraMode.ThirdPerson;
            // if (playerVisual != null)    playerVisual.SetActive(mode != CameraMode.FirstPerson);

            Current = mode;
        }

        static void SetPriority(CinemachineCamera cam, bool active)
        {
            if (cam == null) return;
            cam.Priority = new PrioritySettings
            {
                Enabled = true,
                Value = active ? ActivePriority : InactivePriority
            };
        }

        [ContextMenu("Test: 1ª persona")] void TestFirst() => Switch(CameraMode.FirstPerson);
        [ContextMenu("Test: 3ª persona")] void TestThird() => Switch(CameraMode.ThirdPerson);
        [ContextMenu("Test: 2D")]         void TestTwoD()  => Switch(CameraMode.Follow2D);
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/CursorStateSwitcher.cs`

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Camerarig
{
    /// <summary>
    /// Cursor se libera cuando el GameFlow pausa, o cuando el dialogo desactiva el gameplay
    /// </summary>
    public class CursorStateSwitcher : MonoBehaviour
    {
        void OnEnable() => EventBus.Subscribe<GameplayInputChanged>(OnChanged);
        void OnDisable() => EventBus.Unsubscribe<GameplayInputChanged>(OnChanged);

        void OnChanged(GameplayInputChanged e)
        {
            Cursor.lockState = e.Enable ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !e.Enable;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/CameraRig/LookRotator.cs`

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.CameraRig
{
    public class LookRotator : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] Transform yawTarget; // gira en horizontal
        [SerializeField] Transform pitchTarget; // gira en vertical
        [SerializeField] float mouseSensitivity = 0.12f; // grados por unidad de delta
        [SerializeField] float stickSensitivity = 150f; // grados por segundo
        [SerializeField] float minPitch = -80f;
        [SerializeField] float maxPitch = 80f;

        float yaw;
        float pitch;

        void Start()
        {
            yaw = yawTarget.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, pitchTarget.eulerAngles.x);
        }

        void LateUpdate()
        {
            Vector2 look = input.Look;
            float scale = input.LookFromGamepad ? stickSensitivity * Time.deltaTime : mouseSensitivity;

            yaw += look.x * scale;
            pitch = Mathf.Clamp(pitch - look.y * scale, minPitch, maxPitch);

            if (yawTarget == pitchTarget)
            {
                // 3ra persona: un solo objeto orbita en los dos ejes
                yawTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            else
            {
                // 1ra persona: el cuerpo gira en horizontal, la cabeza en vertical
                yawTarget.rotation = Quaternion.Euler(0f, yaw, 0f);
                pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/EventBus.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Core
{
    /// <summary>
    /// Centraliza la comunicación entre sistemas mediante publicación y suscripción de eventos.
    /// </summary>
    public static class EventBus
    {
        // Diccionario que almacena callbacks por tipo de evento.
        static readonly Dictionary<Type, Delegate> handlers = new();

        /// <summary>
        /// Suscribe un listener para un tipo de evento estructurado.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="handler">Action o funcion que se suscribe</param>
        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            var type = typeof(T);
            handlers.TryGetValue(type, out var existing);
            handlers[type] = Delegate.Combine(existing, handler);
        }

        /// <summary>
        /// Desuscribe un listener.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="handler">Action o función que se desuscribe</param>
        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            var type = typeof(T);
            if (!handlers.TryGetValue(type, out var existing)) return;

            var result = Delegate.Remove(existing, handler);
            if (result == null) handlers.Remove(type);
            else handlers[type] = result;
        }

        /// <summary>
        /// Publica un evento estructurado.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="evt">Evento a publicar</param>
        public static void Publish<T>(T evt) where T : struct
        {
            if (handlers.TryGetValue(typeof(T), out var d)) (d as Action<T>)?.Invoke(evt);
        }

        /* 
        indica a Unity que debe ejecutar el método Reset() durante la 
        inicialización de los subsistemas, antes de que comience la ejecución normal del juego.
        */
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => handlers.Clear();
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/CityCallsUpdated.cs`

```csharp
/// <summary>
/// Evento publicado para notificar los cambios en el número de paradas con pasajeros esperando.
/// </summary>
public struct CityCallsUpdated
{
    /// <summary>Cantidad actual de llamadas o paradas con pasajeros esperando.</summary>
    public int ActiveCalls;

    public CityCallsUpdated(int activeCalls)
    {
        ActiveCalls = activeCalls;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/GameplayInputChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Se publica cuando el input de gameplay se activa o desactiva
    /// </summary>
    public readonly struct GameplayInputChanged
    {
        public readonly bool Enable;
        public GameplayInputChanged(bool enable) => Enable = enable;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/GameStateChanged.cs`

```csharp
namespace Framework.Core
{
    public enum GameState
    {
        Menu,
        Playing,
        Paused,
        GameOver,
        Shop
    }

    /// <summary>
    /// Contiene Previous y Current estado. Publicado por HealthChanged y GameFlow.
    /// </summary>
    public readonly struct GameStateChanged
    {
        public readonly GameState Previous;
        public readonly GameState Current;

        public GameStateChanged(GameState previus, GameState current)
        {
            Previous = previus;
            Current = current;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/HealthChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Evento que contiene Current (salud actual) y Max (salud máxima). 
    /// Publicado por Health y HealthChanged interfaces.
    /// </summary>
    public readonly struct HealthChanged
    {
        public readonly int Current;
        public readonly int Max;

        public HealthChanged(int current, int max)
        {
            Current = current;
            Max = max;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/InteractPromptChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Promt = null o vacio significa " no hay nada interactuable cerca"
    /// </summary>
    public readonly struct InteractPromptChanged
    {
        public readonly string Prompt;
        public InteractPromptChanged(string prompt) => Prompt = prompt;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/MoneyChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Evento publicado cuando cambia la cantidad de dinero del jugador.
    /// </summary>
    public readonly struct MoneyChanged
    {
        public readonly int Money;
        public MoneyChanged(int money) => Money = money;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/SaveEvents.cs`

```csharp
using System;

namespace Framework.Core
{
    public readonly struct GameSaved
    {
        public readonly int Slot;
        public GameSaved(int slot) => Slot = slot;
    }
    public readonly struct GameLoaded
    {
        public readonly int Slot;
        public GameLoaded(int slot) => Slot = slot;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/ScoreChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Evento que contiene Score (puntuación). Publicado por ScoreChanged interface.
    /// </summary>
    public readonly struct ScoreChanged
    {
        public readonly int Score;
        public ScoreChanged(int score) => Score = score;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/Events/TimeChanged.cs`

```csharp
namespace Framework.Core
{
    /// <summary>
    /// Evento publicado cada segundo/frame con el tiempo restante de la run.
    /// </summary>
    public readonly struct TimeChanged
    {
        public readonly float Remaining;
        public TimeChanged(float remaining) => Remaining = remaining;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/IDamageable.cs`

```csharp
namespace Framework.Core
{
    public interface IDamageable
    {
        // cualquier cosa que se pueda dañar tiene un método TakeDamage que recibe un número
        void TakeDamage(int amout);
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/IHealable.cs`

```csharp
namespace Framework.Core
{
    public interface IHealable
    {
    void Heal(int amount);
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Core/IInteractable.cs`

```csharp
using UnityEngine;

namespace Framework.Core
{
    public interface IInteractable
    {
    string Prompt { get; } // Texto: "Abrir puerta"
    void Interact(GameObject who); // quien interactua
    }

}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueData.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Dialogue
{
    /// <summary>
    /// Nodo 0: "Guardia": "¡Alto! ¿Qué buscas?"
    ///   Opciones:
    ///     "Busco la salida"   → nodo 1
    ///     "Nada, ya me voy"   → nodo 2
    /// Nodo 1: "Guardia": "Sigue el pasillo."          next = -1  (fin)
    /// Nodo 2: "Guardia": "Más te vale."               next = -1  (fin)
    /// </summary>
    [CreateAssetMenu(fileName = "NewDialog", menuName = "Framework/Dialogue")]
    public class DialogueData : ScriptableObject
    {
        public List<DialogueNode> nodes = new(); // el nodo 0 es el inicio
    }
    
    [Serializable] // Hace que Unity la muestre y guarde en el inspector dentro del SO
    public class DialogueNode
    {
        public string speaker;
        [TextArea(2, 5)] public string text;
        public int next = -1; // índice del siguiente nodo. -1 = fin. Se ignora si hay opciones
        public List<DialogueChoice> choices = new();
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text;
        public int next = -1; // nodo al que lleva esta opción. -1 = fin
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueEvents.cs`

```csharp
namespace Framework.Dialogue
{
    // Alguien (un NPC) pide iniciar un dialogo
    public readonly struct DialogueRequested
    {
        public readonly DialogueData Data;
        public DialogueRequested(DialogueData data) => Data = data;
    }

    public readonly struct DialogueStarted { }
    public readonly struct DialogueLineShown
    {
        public readonly string Speaker;
        public readonly string Text;
        public readonly string[] Choices; // vacio si no hay opciones

        public DialogueLineShown(string speaker, string text, string[] choices)
        {
            Speaker = speaker;
            Text = text;
            Choices = choices;
        }
    }

    public readonly struct DialogueEnded { }

    // La UI avisa al runner
    public readonly struct DialogueAdvanceRequested { }
    public readonly struct DialogueChoiceSelected
    {
        public readonly int Index;
        public DialogueChoiceSelected(int index) => Index = index;
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueRunner.cs`

```csharp
using System.Linq;
using Framework.Core;
using Framework.Input;
using UnityEngine;

namespace Framework.Dialogue
{
    public class DialogueRunner : MonoBehaviour
    {
        [SerializeField] InputReader input;

        DialogueData data;
        int index;

        public bool IsRunning { get; private set; }

        void OnEnable()
        {
            EventBus.Subscribe<DialogueRequested>(OnRequested);
            EventBus.Subscribe<DialogueAdvanceRequested>(OnAdvance);
            EventBus.Subscribe<DialogueChoiceSelected>(OnChoice);
        }
        void OnDisable()
        {
            EventBus.Unsubscribe<DialogueRequested>(OnRequested);
            EventBus.Unsubscribe<DialogueAdvanceRequested>(OnAdvance);
            EventBus.Unsubscribe<DialogueChoiceSelected>(OnChoice);
        }

        void OnRequested(DialogueRequested e) => StartDialogue(e.Data);

        void OnAdvance(DialogueAdvanceRequested _)
        {
            if (!IsRunning) return;
            var node = data.nodes[index];
            if (node.choices.Count > 0) return; // con opciones, hay que elegir
            Go(node.next);
        }

        void OnChoice(DialogueChoiceSelected e)
        {
            if (!IsRunning) return;
            var node = data.nodes[index];
            if (e.Index < 0 || e.Index >= node.choices.Count) return;
            Go(node.choices[e.Index].next);
        }

        void StartDialogue(DialogueData d)
        {
            if (IsRunning || d == null || d.nodes.Count == 0) return;

            data = d;
            IsRunning = true;
            input.DisableGameplay(); // congela movimiento y libera el cursor
            EventBus.Publish(new DialogueStarted());
            Show(0);
        }

        void Go(int next)
        {
            if (next < 0 || next >= data.nodes.Count) End();
            else Show(next);
        }

        void Show(int i)
        {
            index = i;
            var node = data.nodes[i];
            string[] choices = node.choices.Select(c => c.text).ToArray();
            EventBus.Publish(new DialogueLineShown(node.speaker, node.text, choices));
        }

        void End()
        {
            IsRunning = false;
            input.EnableGameplay();
            EventBus.Publish(new DialogueEnded());
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/DialogueUI.cs`

```csharp
using System.Collections;
using System.Collections.Generic;
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Framework.Dialogue
{
    [RequireComponent(typeof(CanvasGroup))]
    public class DialogueUI : MonoBehaviour
    {
        [SerializeField] TMP_Text speakerLabel;
        [SerializeField] TMP_Text bodyLabel;
        [SerializeField] Button continueButton;
        [SerializeField] Transform choicesContainer;
        [SerializeField] Button choiceButtonPrefab;
        [SerializeField] float secondsPerCharacter = 0.4f;

        CanvasGroup group;
        Coroutine typing;
        readonly List<Button> choiceButtons = new();

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
            continueButton.onClick.AddListener(OnContinueClicked);
        }
        void OnEnable()
        {
            EventBus.Subscribe<DialogueStarted>(OnStarted);
            EventBus.Subscribe<DialogueLineShown>(OnLine);
            EventBus.Subscribe<DialogueEnded>(OnEnded);
        }

        void OnDisable()
        {
            EventBus.Unsubscribe<DialogueStarted>(OnStarted);
            EventBus.Unsubscribe<DialogueLineShown>(OnLine);
            EventBus.Unsubscribe<DialogueEnded>(OnEnded);
        }

        void OnStarted(DialogueStarted _) => SetVisible(true);
        void OnEnded(DialogueEnded _) => SetVisible(false);

        void OnLine(DialogueLineShown e)
        {
            speakerLabel.text = e.Speaker;
            ClearChoices();

            if (typing != null) StopCoroutine(typing);
            typing = StartCoroutine(Typewriter(e.Text, e.Choices));
        }

        /// <summary>
        /// Una función que se puede "pausar" y continuar más tarde.
        /// </summary>
        /// <param name="text"></param>
        /// <param name="choices"></param>
        /// <returns></returns>
        IEnumerator Typewriter(string text, string[] choices)
        {
            continueButton.gameObject.SetActive(false);

            bodyLabel.text = text;
            bodyLabel.ForceMeshUpdate();
            int total = bodyLabel.textInfo.characterCount;

            for (int i = 0; i <= total; i++)
            {
                bodyLabel.maxVisibleCharacters = i;
                yield return new WaitForSecondsRealtime(secondsPerCharacter);
            }

            typing = null;
            ShowOptions(choices);
        }

        void ShowOptions(string[] choices)
        {
            if (choices.Length == 0)
            {
                continueButton.gameObject.SetActive(true);
                EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
                return;
            }

            for (int i = 0; i < choices.Length; i++)
            {
                int captured = i; // copia local para el click
                Button b = Instantiate(choiceButtonPrefab, choicesContainer);
                b.GetComponentInChildren<TMP_Text>().text = choices[i];
                b.onClick.AddListener(() => EventBus.Publish(new DialogueChoiceSelected(captured)));
                choiceButtons.Add(b);
            }
            EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
        }

        void OnContinueClicked()
        {
            EventBus.Publish(new DialogueAdvanceRequested());
        }

        void ClearChoices()
        {
            foreach (var b in choiceButtons) Destroy(b.gameObject);
            choiceButtons.Clear();
        }

        void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Dialoge/NpcDialogue.cs`

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Dialogue
{
    public class NpcDialogue : MonoBehaviour, IInteractable
    {
        [SerializeField] DialogueData dialogue;
        [SerializeField] string prompt = "Hablar";

        public string Prompt => prompt;

        public void Interact(GameObject who) => EventBus.Publish(new DialogueRequested(dialogue));
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Input/InputDebug.cs`

```csharp
using Framework.Input;
using UnityEngine;

public class InputDebug : MonoBehaviour
{
    [SerializeField] InputReader input;
    void OnEnable()
    {
        input.JumpPressed += OnJump;
        input.InteractPressed += OnInteract;
        input.PausePressed += OnPause;
    }

    void OnDisable()
    {
        input.JumpPressed -= OnJump;
        input.InteractPressed -= OnInteract;
        input.PausePressed -= OnPause;
    }
    void OnJump()       => Debug.Log("Salto");
    void OnInteract()   => Debug.Log("Interactuar");
    void OnPause()      => Debug.Log("Pausa");
    void Update()
    {
        // Debug de Move
        if (input.Move != Vector2.zero)
        {
            //Debug.Log($"Move: {input.Move}");
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Input/InputReader.cs`

```csharp
using System;
using Framework.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Framework.Input
{
    /// <summary>
    /// Wrapper que encapsula el sistema de entrada personalizado (sin usar Unity Input System).
    /// </summary>
    [CreateAssetMenu(fileName = "InputReader", menuName = "Framework/Input Reader")]
    public class InputReader : ScriptableObject, GameInput.IGameplayActions, GameInput.ICommonActions
    {
        // Clase generada que implementa IGameplayActions y ICommonActions.
        [SerializeField] GameInput controls;

        // Valores que se pueden consultar en cualquier momento (polling)
        public Vector2 Move {get; private set; }
        public Vector2 Look {get; private set; }
        public bool LookFromGamepad {get; private set; }
        public bool JumpHeld {get; private set; }
        public bool CrouchHeld {get; private set; }

        // Eventos de "acabo de pasar" (pusar/saltar)
        public event Action JumpPressed;
        public event Action JumpReleased;
        public event Action DashPressed;
        public event Action InteractPressed;
        public event Action PausePressed;

        // Eventos NO Implementados
        public event Action AttackPressed;
        public event Action CrouchPresed;
        public event Action PreviousPressed;
        public event Action NextPressed;
        public bool GameplayEnable => controls != null && controls.Gameplay.enabled;

        void OnEnable()
        {
            if (controls == null)
            {
                controls = new GameInput();
                controls.Gameplay.SetCallbacks(this);
                controls.Common.SetCallbacks(this);
            }
            controls.Common.Enable();
            controls.Gameplay.Enable();
        }

        void OnDisable()
        {
            controls?.Gameplay.Disable();
            controls?.Common.Disable();
        }

        // ----- Control del modo de input ------
        /// <summary>
        /// Habilita el sistema de entrada.
        /// </summary>
        public void EnableGameplay()
        {
            controls.Gameplay.Enable();
            EventBus.Publish(new GameplayInputChanged(true));
        }
        /// <summary>
        /// Deshabilita el sistema
        /// </summary>
        public void DisableGameplay()
        {
            controls.Gameplay.Disable();
            Move = Vector2.zero;
            Look = Vector2.zero;
            EventBus.Publish(new GameplayInputChanged(false));
        }

// ----- Callbacks de GameInput.IGameplayActions -----
        /// <summary>
        /// Procesa movimiento
        /// </summary>
        /// <param name="ctx"></param>
        public void OnMove(InputAction.CallbackContext ctx) => Move = ctx.ReadValue<Vector2>();

        /// <summary>
        /// Procesa mirada
        /// </summary>
        /// <param name="ctx"></param>
        public void OnLook(InputAction.CallbackContext ctx)
        {
            Look = ctx.ReadValue<Vector2>();
            if (ctx.control != null) LookFromGamepad = ctx.control.device is Gamepad;
        }

        /// <summary>
        /// Procesa salto
        /// </summary>
        /// <param name="ctx"></param>
        public void OnJump(InputAction.CallbackContext ctx)
        {
            if (ctx.started)
            {
                JumpHeld = true;
                JumpPressed?.Invoke();
            }
            else if (ctx.canceled)
            {
                JumpHeld = false;
                JumpReleased?.Invoke();
            }
        }

        /// <summary>
        /// Procesa Dash (Boost)
        /// </summary>
        /// <param name="ctx"></param>
        public void OnDash(InputAction.CallbackContext ctx)
        {
            if (ctx.started) DashPressed?.Invoke();
        }

        /// <summary>
        /// Procesa Agachado (Freno de mano)
        /// </summary>
        /// <param name="ctx"></param>
        public void OnCrouch(InputAction.CallbackContext ctx)
        {
            if (ctx.started) { CrouchHeld = true; CrouchPresed?.Invoke(); }
            else if (ctx.canceled) { CrouchHeld = false; }
        }

        /// <summary>
        /// Procesa interaccion
        /// </summary>
        /// <param name="ctx"></param>
        public void OnInteract(InputAction.CallbackContext ctx)
        {
            if (ctx.started) InteractPressed?.Invoke();
        }

        /// <summary>
        /// Procesa Ataque
        /// </summary>
        /// <param name="ctx"></param>
        public void OnAttack(InputAction.CallbackContext ctx)
        {
            if (ctx.started) AttackPressed?.Invoke();
        }
        public void OnPrevious(InputAction.CallbackContext ctx)
        {
            if (ctx.started) PreviousPressed?.Invoke();
        }
        public void OnNext(InputAction.CallbackContext ctx)
        {
            if (ctx.started) NextPressed?.Invoke();
        }

        // ----- Callback de GameInput.ICommonActions -----
        /// <summary>
        /// Procesa pausa en mapa de acciones diferente
        /// </summary>
        /// <param name="ctx"></param>
        public void OnPause(InputAction.CallbackContext ctx)
        {
            if (ctx.started) PausePressed?.Invoke();
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Interaction/Interactor.cs`

```csharp
using Framework.Core;
using Framework.Input;
using UnityEngine;

namespace Framework.Interaction
{
    /// <summary>
    /// Montaje: añade Interactor al Player, arrastra el InputReader. 
    /// Los objetos interactuables (pickups, NPCs, puertas) necesitan un Collider. 
    /// Y el InteractPromptWidget del módulo 5 mostrará el texto.
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] float radius = 2f;
        [SerializeField] LayerMask mask = ~0;

        [Tooltip("si es null usa este mismo transform")]
        [SerializeField] Transform origin;

        readonly Collider[] hits = new Collider[8]; // maximo almacenado
        IInteractable current;
        void OnEnable() => input.InteractPressed += OnInteract;
        void OnDisable() => input.InteractPressed -= OnInteract;

        string currentPrompt;

        void Update()
        {
            // Sin gameplay (diálogo, pausa, menú) no hay prompt
            if (!input.GameplayEnable)
            {
                if (current != null)
                {
                    current = null;
                    currentPrompt = null;
                    EventBus.Publish(new InteractPromptChanged(null));
                }
                return;
            }

            IInteractable best = FindBest();
            string prompt = best != null ? best.Prompt : null;

            // Republica si cambió el objeto O su texto
            if (best == current && prompt == currentPrompt) return;

            current = best;
            currentPrompt = prompt;
            EventBus.Publish(new InteractPromptChanged(prompt));
        }
        void OnInteract()
        {
            // Volvemos a buscar: el objeto en caché pudo destruirse
            IInteractable target = FindBest();

            target?.Interact(gameObject);
        }

        IInteractable FindBest()
        {
            Vector3 center = (origin != null ? origin : transform).position;
            
            // Busca colliders dentro de una esfera. "NonAlloc" rellena un array que ya tienes
            // y devuelve cuantos encotró sin generar basura de memoria.
            int count = Physics.OverlapSphereNonAlloc(center, radius, hits, mask, QueryTriggerInteraction.Collide);

            IInteractable best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                // out IInteractable pide explicitamente que el componente sea la interfaz
                if (!hits[i].TryGetComponent(out IInteractable candidate)) continue;

                float d = (hits[i].transform.position - center).sqrMagnitude;

                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = candidate;
                }
            }
            Debug.Log($"Interactuar con: {best}");
            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere( (origin != null ? origin : transform).position, radius);
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Save/ISaveable.cs`

```csharp
namespace Framework.Save
{
    public interface ISaveable
    {
        string SaveId { get; }
        string Capture();
        void Restore(string json);
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Save/SaveManager.cs`

```csharp
using System;
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

namespace Framework.Save
{
    /// <summary>
    /// Contenedor serializable que almacena los pares de identificadores y datos serializados (payloads) de guardado.
    /// </summary>
    [Serializable]
    public class SaveContainer
    {
        /// <summary>
        /// Lista de identificadores únicos correspondientes a los objetos guardados.
        /// </summary>
        public List<string> keys = new();

        /// <summary>
        /// Lista de datos serializados (payloads) en formato JSON u otro string asociados a cada clave.
        /// </summary>
        public List<string> payloads = new();
    }

    /// <summary>
    /// Administrador del sistema de guardado y carga persistente del juego mediante PlayerPrefs.
    /// Funciona como un singleton persistente entre escenas.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        /// <summary>
        /// Instancia única del <see cref="SaveManager"/>.
        /// </summary>
        public static SaveManager Instance { get; private set; }

        [Tooltip("Prefijo utilizado para generar la clave de guardado en PlayerPrefs.")]
        [SerializeField] string saveKeyPrefix = "SuperBusRacing_SaveSlot_";

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Captura el estado actual de todos los objetos registrados en <see cref="SaveRegistry"/> y los guarda en el slot especificado.
        /// </summary>
        /// <param name="slot">Número de ranura de guardado (por defecto 0).</param>
        public void Save(int slot = 0)
        {
            var container = new SaveContainer();
            foreach (var saveable in SaveRegistry.All)
            {
                if (saveable == null || string.IsNullOrEmpty(saveable.SaveId)) continue;
                container.keys.Add(saveable.SaveId);
                container.payloads.Add(saveable.Capture());
            }

            string json = JsonUtility.ToJson(container);
            PlayerPrefs.SetString(saveKeyPrefix + slot, json);
            PlayerPrefs.Save();

            EventBus.Publish(new GameSaved(slot));
        }

        /// <summary>
        /// Carga los datos del slot especificado y restaura el estado de todos los objetos registrados en <see cref="SaveRegistry"/>.
        /// </summary>
        /// <param name="slot">Número de ranura de guardado a cargar (por defecto 0).</param>
        /// <returns><c>true</c> si la carga fue exitosa; en caso contrario, <c>false</c>.</returns>
        public bool Load(int slot = 0)
        {
            string key = saveKeyPrefix + slot;
            if (!PlayerPrefs.HasKey(key)) return false;

            string json = PlayerPrefs.GetString(key);
            if (string.IsNullOrEmpty(json)) return false;

            var container = JsonUtility.FromJson<SaveContainer>(json);
            if (container == null) return false;

            var map = new Dictionary<string, string>();
            for (int i = 0; i < container.keys.Count; i++)
            {
                if (i < container.payloads.Count)
                    map[container.keys[i]] = container.payloads[i];
            }

            foreach (var saveable in SaveRegistry.All)
            {
                if (saveable != null && map.TryGetValue(saveable.SaveId, out var payload))
                {
                    saveable.Restore(payload);
                }
            }

            EventBus.Publish(new GameLoaded(slot));
            return true;
        }

        /// <summary>
        /// Elimina los datos de guardado asociados al slot especificado en PlayerPrefs.
        /// </summary>
        /// <param name="slot">Número de ranura de guardado a eliminar (por defecto 0).</param>
        public void ClearSave(int slot = 0)
        {
            PlayerPrefs.DeleteKey(saveKeyPrefix + slot);
            PlayerPrefs.Save();
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/Save/SaveRegistry.cs`

```csharp
using System.Collections.Generic;

namespace Framework.Save
{
    /// <summary>
    /// Gestiona el registro y anulación del registro de objetos que implementan la interfaz <see cref="ISaveable"/>.
    /// </summary>
    public static class SaveRegistry
    {
        static readonly HashSet<ISaveable> saveables = new();

        /// <summary>
        /// Obtiene todos los objetos <see cref="ISaveable"/> registrados.
        /// </summary>
        public static IEnumerable<ISaveable> All => saveables;

        /// <summary>
        /// Registra un objeto <see cref="ISaveable"/>.
        /// </summary>
        /// <param name="saveable">El objeto a registrar.</param>
        public static void Register(ISaveable saveable)
        {
            if (saveable != null) saveables.Add(saveable);
        }

        /// <summary>
        /// Anula el registro de un objeto <see cref="ISaveable"/>.
        /// </summary>
        /// <param name="saveable">El objeto a anular el registro.</param>
        public static void Unregister(ISaveable saveable)
        {
            if (saveable != null) saveables.Remove(saveable);
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/DelegateState.cs`

```csharp
using System;
namespace Framework.States
{
    public class DelegateState : IState
    {
        readonly Action onEnter;
        readonly Action<float> onTick;
        readonly Action onExit;

        public DelegateState(Action enter = null, Action<float> tick = null, 
        Action exit = null)
        {
            onEnter = enter;
            onTick = tick;
            onExit = exit;
        }
        public void Enter() => onEnter?.Invoke();
        public void Tick(float deltaTime) => onTick?.Invoke(deltaTime);
        public void Exit() => onExit?.Invoke();
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/IState.cs`

```csharp
namespace Framework.States
{
    public interface IState
    {
        void Enter(); // al entrar al estado
        void Tick(float deltaTime); // cada frame mientras está activo
        void Exit(); // al salir del estado
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/StateMachine/StateMachine.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Framework.States
{
    /// <summary>
    /// Gestiona transiciones entre estados (Menú, Jugando, Pausa, Game Over).
    /// </summary>
    public class StateMachine
    {
        class Transition
        {
            public readonly IState To;
            // funcion que no recibe nada y devuelve bool. Es la "condicion de la transicion"
            public readonly Func<bool> Condition; 
            public Transition(IState to, Func<bool> condition)
            {
                To = to;
                Condition = condition;
            }
        }

        readonly Dictionary<IState, List<Transition>> transitions = new();
        readonly List<Transition> anyTransition = new();

        public IState Current { get; private set; }

        // (estado anterior, estado nuevo) 
        public event Action<IState, IState> StateChanged;

        /// <summary>
        /// Agrega una transición condicional.
        /// </summary>
        /// <param name="from">Estado base</param>
        /// <param name="to">Estado objetivo</param>
        /// <param name="condition">condicion de transicion</param>
        public void AddTransition(IState from, IState to, Func<bool> condition)
        {
            if (!transitions.TryGetValue(from, out var list))
                transitions[from] = list = new List<Transition>();
                list.Add(new Transition(to, condition));
        }

        /// <summary>
        /// Transición que se evalúa desde CUALQUIER estado (ej: morir)
        /// </summary>
        /// <param name="to">estado objetivo</param>
        /// <param name="condition">condicion de transición</param>
        public void AddAnyTransition(IState to, Func<bool> condition) 
            => anyTransition.Add(new Transition(to, condition));
        
        /// <summary>
        /// Cambia de estado
        /// </summary>
        /// <param name="next"></param>
        public void SetState(IState next)
        {
            if (next == null || next == Current) return;
            
            var previous = Current;
            previous?.Exit();
            Current = next;
            Current.Enter();
            StateChanged?.Invoke(previous, next);
        }
        public void Tick(float deltaTime)
        {
            var transition = FindTransition();
            if (transition != null) SetState(transition.To);
            Current?.Tick(deltaTime);
        }
        
        Transition FindTransition()
        {
            // Las transiciones "desde cualquiera" tienen prioridad
            foreach (var t in anyTransition) if (t.Condition()) return t;

            if (Current != null && transitions.TryGetValue(Current, out var list))
                foreach (var t in list) if (t.Condition()) return t;
                
            return null;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/EventWidget.cs`

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.UI
{
    /// <summary>
    /// Como todos los widgets hacen lo mismo (suscribirse al activarse y 
    /// desuscribirse al desactivarse), lo escribimos una sola vez.
    /// 
    /// Los eventos son structs.
    /// 
    /// Trampa: el widget nunca debe desactivar el GameObject donde vive su propio script.
    /// al hacerlo se desuscribe (OnDisable).
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public abstract class EventWidget<T> : MonoBehaviour where T : struct
    {
        protected virtual void OnEnable() => EventBus.Subscribe<T>(OnEvent);
        protected virtual void OnDisable() => EventBus.Unsubscribe<T>(OnEvent);

        protected abstract void OnEvent(T evt);
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/ScreenManager.cs`

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.UI
{
    /// <summary>
    /// Gestiona la pila (Stack) de pantallas activas en la interfaz.
    /// Permite navegación estructurada (Push / Pop / Clear) manteniendo historial de navegación.
    /// </summary> 
    public class ScreenManager : MonoBehaviour
    {
        [SerializeField] List<UIScreen> screens = new();

        readonly Dictionary<Type, UIScreen> byType = new();
        readonly Stack<UIScreen> stack = new();

        public UIScreen Current => stack.Count > 0 ? stack.Peek() : null;
        public int ActiveScreensCount => stack.Count;

        void Awake()
        {
            foreach (var screen in screens)
            {
                if (screen == null) continue;
                
                // Si estaba desactivada en el editor, esto dispara su Awake,
                // que la deja invisible con el CanvasGroup
                screen.gameObject.SetActive(true);
                screen.Hide();

                Type type = screen.GetType();
                if (!byType.ContainsKey(type))
                {
                    byType[type] = screen;
                }
            }
        }

        /// <summary>
        /// Muestra una pantalla por tipo genérico y la apila en el historial.
        /// </summary>
        public T Push<T>(bool hidePrevious = true) where T : UIScreen
        {
            if (!byType.TryGetValue(typeof(T), out var screen))
            {
                Debug.LogError($"ScreenManager: no hay una pantalla registrada de tipo {typeof(T).Name}");
                return null;
            }

            return (T)Push(screen, hidePrevious);
        }

        /// <summary>
        /// Muestra una pantalla por referencia directa y la apila en el historial.
        /// </summary>
        public UIScreen Push(UIScreen screen, bool hidePrevious = true)
        {
            if (screen == null) return null;

            if (stack.Count > 0 && hidePrevious)
            {
                stack.Peek().Hide(); // Oculta la pantalla anterior si no es un modal superpuesto
            }

            stack.Push(screen);
            screen.Show();
            return screen;
        }

        /// <summary>
        /// Cierra la pantalla superior y restaura la pantalla previa en la pila.
        /// </summary>
        public void Pop()
        {
            if (stack.Count == 0) return;
            var top = stack.Pop();
            top.Hide();

            if (stack.Count > 0)
            {
                stack.Peek().Show();
            }
        }

        /// <summary>
        /// Oculta y desapila todas las pantallas activas.
        /// </summary>
        public void Clear()
        {
            while (stack.Count > 0)
            {
                stack.Pop().Hide();
            }
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/UIScreen.cs`

```csharp
using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Framework.UI
{
    /// <summary>
    /// Por que ocultamos con `CanvasGroup` y no con `SetActive(false)`:
    /// un objeto desactivado no recibe eventos del `EventBus`. Con CanvasGroup
    /// la pantalla sigue "viva" (activa), solo invisible y sin interaccion.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UIScreen : MonoBehaviour
    {
        // boton que se selecciona al mostrar (mando/teclado)
        [Tooltip("Objeto o botón que se seleccionará automáticamente al abrir esta pantalla (ideal para teclado/mando).")]
        [SerializeField] GameObject firstSelected;
        
        CanvasGroup group;

        public bool IsVisible { get; private set; }
        protected virtual void Awake()
        {
            group = GetComponent<CanvasGroup>();
            SetVisible(false);
        }

        public void Show()
        {
            SetVisible(true);
            if (firstSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(firstSelected);
            OnShown();
        }

        public void Hide()
        {
            SetVisible(false);
            OnHidden();
        }

        void SetVisible(bool visible)
        {
            IsVisible = visible;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = visible ? 1f : 0f;
                group.interactable = visible;
                group.blocksRaycasts = visible;
            }
        }

        protected virtual void OnShown() { }
        protected virtual void OnHidden() { }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/HealthWidget.cs`

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.UI
{
    public class HealthWidget : EventWidget<HealthChanged>
    {
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text label;

        protected override void OnEvent(HealthChanged evt)
        {
            if (slider) slider.value = (float)evt.Current / evt.Max;
            if (label) label.text = $"{evt.Current} / {evt.Max}";
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/InteractPromptWidget.cs`

```csharp
using System;
using Framework.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Framework.UI
{
    public class InteractPromtWidget : EventWidget<InteractPromptChanged>
    {
        [SerializeField] TMP_Text label;
        [SerializeField] Image background;

        protected override void OnEvent(InteractPromptChanged evt)
        {
            bool hasPromt = !string.IsNullOrEmpty(evt.Prompt);
            label.enabled = hasPromt;
            background.enabled = hasPromt;
            if (hasPromt) label.text = $"[E] {evt.Prompt}";
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/_Frameworks/UI/Widget/ScoreWidget.cs`

```csharp
using Framework.Core;
using TMPro;
using UnityEngine;

namespace Framework.UI
{
    public class ScoreWidget : EventWidget<ScoreChanged>
    {
        [SerializeField] TMP_Text label;
        protected override void OnEvent(ScoreChanged evt)
        {
            label.text = $"Puntos: {evt.Score}";
        }
    }
}
```

### 18.4 Scripts de soporte y legacy (Assets/Scripts)

#### `EncavaRacingGJ+/Assets/Scripts/Car/CarController.cs`

```csharp
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class CarController : MonoBehaviour
{

    // Settings
    public float MoveSpeed = 50;
    public float MaxSpeed = 15;
    public float Drag = 0.98f;
    public float SteerAngle = 20;
    public float Traction = 1;

    // Variables
    private Vector3 MoveForce;

    // Update is called once per frame
    void Update()
    {

        // Moving
        MoveForce += transform.forward * MoveSpeed * (gasInput - brakeInput) * Time.deltaTime;
        transform.position += MoveForce * Time.deltaTime;

        // Steering
        transform.Rotate(Vector3.up * steerInput * MoveForce.magnitude * SteerAngle * Time.deltaTime);

        // Drag and max speed limit
        MoveForce *= Drag;
        MoveForce = Vector3.ClampMagnitude(MoveForce, MaxSpeed);

        // Traction
        Debug.DrawRay(transform.position, MoveForce.normalized * 3);
        Debug.DrawRay(transform.position, transform.forward * 3, Color.blue);
        MoveForce = Vector3.Lerp(MoveForce.normalized, transform.forward, Traction * Time.deltaTime) * MoveForce.magnitude;
    }

    #region INPUT METHODS

    float gasInput;
    float steerInput;
    float brakeInput;

    public void SetGasInput(float value)
    {
        gasInput = value;
    }
    public void SetBrakeInput(float value)
    {
        brakeInput = value;
    }
    public void SetSteerInput(float value)
    {
        steerInput = value;
    }

    #endregion
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Data/Data.cs`

```csharp
using UnityEngine;

public static class Data
{
    public static float MaxOfThree(float a, float b, float c)
    {
        return Mathf.Max(a, Mathf.Max(b, c));
    }

    public static float Map(float value, float inMin, float inMax, float outMin, float outMax)
    {
        return (value - inMin) * (outMax - outMin) / (inMax - inMin) + outMin;
    }
}

/// <summary>
/// Renombrado a LegacyGameState para evitar colisión de nombres con Framework.Core.GameState.
/// El gameloop principal del juego utiliza Framework.Core.GameState (Menu, Playing, Paused, GameOver, Shop).
/// </summary>
public enum LegacyGameState
{
    Gameplay, UpgradeTree, Pause
}

public enum BusStatsLegacy
{
    TopSpeed, Acceleration, BrakeForce, TractionForce, SuspensionForce,
    SteeringForce, NitroCooldownReduction, TotalCapacity, Tips,
    Armor, JumpCooldownReduction, ScoreMultiplier, ScoreBonus, GasolineTime
}

public static class BusStatsLegacyExtensions
{
    /// <summary>
    /// Convierte y mapea un stat propuesto por el compañero al sistema unificado StatType de BusStats.
    /// </summary>
    public static bool TryConvertToStatType(this BusStatsLegacy legacy, out StatType statType)
    {
        switch (legacy)
        {
            case BusStatsLegacy.TopSpeed:
                statType = StatType.MaxSpeed;
                return true;
            case BusStatsLegacy.Acceleration:
                statType = StatType.Acceleration;
                return true;
            case BusStatsLegacy.BrakeForce:
                statType = StatType.BrakeForce;
                return true;
            case BusStatsLegacy.TractionForce:
            case BusStatsLegacy.SteeringForce:
            case BusStatsLegacy.SuspensionForce:
                statType = StatType.Handling;
                return true;
            case BusStatsLegacy.NitroCooldownReduction:
                statType = StatType.BoostCooldown;
                return true;
            case BusStatsLegacy.TotalCapacity:
                statType = StatType.Capacity;
                return true;
            case BusStatsLegacy.Tips:
            case BusStatsLegacy.ScoreMultiplier:
            case BusStatsLegacy.ScoreBonus:
                statType = StatType.FareMultiplier;
                return true;
            case BusStatsLegacy.GasolineTime:
                statType = StatType.TimeBonus;
                return true;
            case BusStatsLegacy.Armor:
                statType = StatType.Armor;
                return true;
            case BusStatsLegacy.JumpCooldownReduction:
            default:
                statType = default;
                return false;
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Input/InputActions.cs`

```csharp
//------------------------------------------------------------------------------
// <auto-generated>
//     This code was auto-generated by com.unity.inputsystem:InputActionCodeGenerator
//     version 1.19.0
//     from Assets/Scripts/Input/InputActions.inputactions
//
//     Changes to this file may cause incorrect behavior and will be lost if
//     the code is regenerated.
// </auto-generated>
//------------------------------------------------------------------------------

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace InputMap
{
    /// <summary>
    /// Provides programmatic access to <see cref="InputActionAsset" />, <see cref="InputActionMap" />, <see cref="InputAction" /> and <see cref="InputControlScheme" /> instances defined in asset "Assets/Scripts/Input/InputActions.inputactions".
    /// </summary>
    /// <remarks>
    /// This class is source generated and any manual edits will be discarded if the associated asset is reimported or modified.
    /// </remarks>
    /// <example>
    /// <code>
    /// using namespace UnityEngine;
    /// using UnityEngine.InputSystem;
    ///
    /// // Example of using an InputActionMap named "Player" from a UnityEngine.MonoBehaviour implementing callback interface.
    /// public class Example : MonoBehaviour, MyActions.IPlayerActions
    /// {
    ///     private MyActions_Actions m_Actions;                  // Source code representation of asset.
    ///     private MyActions_Actions.PlayerActions m_Player;     // Source code representation of action map.
    ///
    ///     void Awake()
    ///     {
    ///         m_Actions = new MyActions_Actions();              // Create asset object.
    ///         m_Player = m_Actions.Player;                      // Extract action map object.
    ///         m_Player.AddCallbacks(this);                      // Register callback interface IPlayerActions.
    ///     }
    ///
    ///     void OnDestroy()
    ///     {
    ///         m_Actions.Dispose();                              // Destroy asset object.
    ///     }
    ///
    ///     void OnEnable()
    ///     {
    ///         m_Player.Enable();                                // Enable all actions within map.
    ///     }
    ///
    ///     void OnDisable()
    ///     {
    ///         m_Player.Disable();                               // Disable all actions within map.
    ///     }
    ///
    ///     #region Interface implementation of MyActions.IPlayerActions
    ///
    ///     // Invoked when "Move" action is either started, performed or canceled.
    ///     public void OnMove(InputAction.CallbackContext context)
    ///     {
    ///         Debug.Log($"OnMove: {context.ReadValue&lt;Vector2&gt;()}");
    ///     }
    ///
    ///     // Invoked when "Attack" action is either started, performed or canceled.
    ///     public void OnAttack(InputAction.CallbackContext context)
    ///     {
    ///         Debug.Log($"OnAttack: {context.ReadValue&lt;float&gt;()}");
    ///     }
    ///
    ///     #endregion
    /// }
    /// </code>
    /// </example>
    public partial class @PlayerInput: IInputActionCollection2, IDisposable
    {
        /// <summary>
        /// Provides access to the underlying asset instance.
        /// </summary>
        public InputActionAsset asset { get; }

        /// <summary>
        /// Constructs a new instance.
        /// </summary>
        public @PlayerInput()
        {
            asset = InputActionAsset.FromJson(@"{
    ""version"": 1,
    ""name"": ""InputActions"",
    ""maps"": [
        {
            ""name"": ""Gameplay"",
            ""id"": ""4a31bc20-34be-494c-8fb3-79447bdbb09e"",
            ""actions"": [
                {
                    ""name"": ""Steer"",
                    ""type"": ""Value"",
                    ""id"": ""b5532a37-0d65-4f49-a98d-0e4f876691c0"",
                    ""expectedControlType"": ""Axis"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""Gas"",
                    ""type"": ""Value"",
                    ""id"": ""c4a7bb26-2005-47af-81c6-03f3026b981b"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""Break"",
                    ""type"": ""Value"",
                    ""id"": ""e8adf781-acb3-40bc-a72e-9b6fa1f43324"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                }
            ],
            ""bindings"": [
                {
                    ""name"": ""A / D"",
                    ""id"": ""39969fd1-df33-4082-8f0c-fbe4dac88fce"",
                    ""path"": ""1DAxis"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Steer"",
                    ""isComposite"": true,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""negative"",
                    ""id"": ""39d11e4e-2056-487c-87b1-dbc711bfe6eb"",
                    ""path"": ""<Keyboard>/a"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Steer"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""positive"",
                    ""id"": ""ee1a038a-3952-4be7-a4c9-c21cc12487c4"",
                    ""path"": ""<Keyboard>/d"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Steer"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": """",
                    ""id"": ""ad746442-5a9b-4681-844a-d91ae5f232c6"",
                    ""path"": ""<Gamepad>/leftStick/x"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Steer"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""ddc28877-36cf-4b80-870d-a04a02191493"",
                    ""path"": ""<Gamepad>/rightTrigger"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Gas"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""7e656724-76d6-4a8e-9daf-ea2258aa869a"",
                    ""path"": ""<Gamepad>/buttonSouth"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Gas"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""52c50a5a-5fdb-431a-b7d4-d909fadbef85"",
                    ""path"": ""<Keyboard>/#(W)"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Gas"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""db09f6a8-43d4-471f-beae-0e35cb9bf94c"",
                    ""path"": ""<Gamepad>/leftTrigger"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Break"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""c62274d0-cb56-42e0-8335-1948d798ce8a"",
                    ""path"": ""<Gamepad>/buttonWest"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Break"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""8588e1b3-2b45-478d-b205-c816d1622b3c"",
                    ""path"": ""<Keyboard>/s"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Break"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                }
            ]
        }
    ],
    ""controlSchemes"": []
}");
            // Gameplay
            m_Gameplay = asset.FindActionMap("Gameplay", throwIfNotFound: true);
            m_Gameplay_Steer = m_Gameplay.FindAction("Steer", throwIfNotFound: true);
            m_Gameplay_Gas = m_Gameplay.FindAction("Gas", throwIfNotFound: true);
            m_Gameplay_Break = m_Gameplay.FindAction("Break", throwIfNotFound: true);
        }

        ~@PlayerInput()
        {
            UnityEngine.Debug.Assert(!m_Gameplay.enabled, "This will cause a leak and performance issues, PlayerInput.Gameplay.Disable() has not been called.");
        }

        /// <summary>
        /// Destroys this asset and all associated <see cref="InputAction"/> instances.
        /// </summary>
        public void Dispose()
        {
            UnityEngine.Object.Destroy(asset);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.bindingMask" />
        public InputBinding? bindingMask
        {
            get => asset.bindingMask;
            set => asset.bindingMask = value;
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.devices" />
        public ReadOnlyArray<InputDevice>? devices
        {
            get => asset.devices;
            set => asset.devices = value;
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.controlSchemes" />
        public ReadOnlyArray<InputControlScheme> controlSchemes => asset.controlSchemes;

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Contains(InputAction)" />
        public bool Contains(InputAction action)
        {
            return asset.Contains(action);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.GetEnumerator()" />
        public IEnumerator<InputAction> GetEnumerator()
        {
            return asset.GetEnumerator();
        }

        /// <inheritdoc cref="IEnumerable.GetEnumerator()" />
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Enable()" />
        public void Enable()
        {
            asset.Enable();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Disable()" />
        public void Disable()
        {
            asset.Disable();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.bindings" />
        public IEnumerable<InputBinding> bindings => asset.bindings;

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.FindAction(string, bool)" />
        public InputAction FindAction(string actionNameOrId, bool throwIfNotFound = false)
        {
            return asset.FindAction(actionNameOrId, throwIfNotFound);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.FindBinding(InputBinding, out InputAction)" />
        public int FindBinding(InputBinding bindingMask, out InputAction action)
        {
            return asset.FindBinding(bindingMask, out action);
        }

        // Gameplay
        private readonly InputActionMap m_Gameplay;
        private List<IGameplayActions> m_GameplayActionsCallbackInterfaces = new List<IGameplayActions>();
        private readonly InputAction m_Gameplay_Steer;
        private readonly InputAction m_Gameplay_Gas;
        private readonly InputAction m_Gameplay_Break;
        /// <summary>
        /// Provides access to input actions defined in input action map "Gameplay".
        /// </summary>
        public struct GameplayActions
        {
            private @PlayerInput m_Wrapper;

            /// <summary>
            /// Construct a new instance of the input action map wrapper class.
            /// </summary>
            public GameplayActions(@PlayerInput wrapper) { m_Wrapper = wrapper; }
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Steer".
            /// </summary>
            public InputAction @Steer => m_Wrapper.m_Gameplay_Steer;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Gas".
            /// </summary>
            public InputAction @Gas => m_Wrapper.m_Gameplay_Gas;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Break".
            /// </summary>
            public InputAction @Break => m_Wrapper.m_Gameplay_Break;
            /// <summary>
            /// Provides access to the underlying input action map instance.
            /// </summary>
            public InputActionMap Get() { return m_Wrapper.m_Gameplay; }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Enable()" />
            public void Enable() { Get().Enable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Disable()" />
            public void Disable() { Get().Disable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.enabled" />
            public bool enabled => Get().enabled;
            /// <summary>
            /// Implicitly converts an <see ref="GameplayActions" /> to an <see ref="InputActionMap" /> instance.
            /// </summary>
            public static implicit operator InputActionMap(GameplayActions set) { return set.Get(); }
            /// <summary>
            /// Adds <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <param name="instance">Callback instance.</param>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c> or <paramref name="instance"/> have already been added this method does nothing.
            /// </remarks>
            /// <seealso cref="GameplayActions" />
            public void AddCallbacks(IGameplayActions instance)
            {
                if (instance == null || m_Wrapper.m_GameplayActionsCallbackInterfaces.Contains(instance)) return;
                m_Wrapper.m_GameplayActionsCallbackInterfaces.Add(instance);
                @Steer.started += instance.OnSteer;
                @Steer.performed += instance.OnSteer;
                @Steer.canceled += instance.OnSteer;
                @Gas.started += instance.OnGas;
                @Gas.performed += instance.OnGas;
                @Gas.canceled += instance.OnGas;
                @Break.started += instance.OnBreak;
                @Break.performed += instance.OnBreak;
                @Break.canceled += instance.OnBreak;
            }

            /// <summary>
            /// Removes <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <remarks>
            /// Calling this method when <paramref name="instance" /> have not previously been registered has no side-effects.
            /// </remarks>
            /// <seealso cref="GameplayActions" />
            private void UnregisterCallbacks(IGameplayActions instance)
            {
                @Steer.started -= instance.OnSteer;
                @Steer.performed -= instance.OnSteer;
                @Steer.canceled -= instance.OnSteer;
                @Gas.started -= instance.OnGas;
                @Gas.performed -= instance.OnGas;
                @Gas.canceled -= instance.OnGas;
                @Break.started -= instance.OnBreak;
                @Break.performed -= instance.OnBreak;
                @Break.canceled -= instance.OnBreak;
            }

            /// <summary>
            /// Unregisters <param cref="instance" /> and unregisters all input action callbacks via <see cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />.
            /// </summary>
            /// <seealso cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />
            public void RemoveCallbacks(IGameplayActions instance)
            {
                if (m_Wrapper.m_GameplayActionsCallbackInterfaces.Remove(instance))
                    UnregisterCallbacks(instance);
            }

            /// <summary>
            /// Replaces all existing callback instances and previously registered input action callbacks associated with them with callbacks provided via <param cref="instance" />.
            /// </summary>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c>, calling this method will only unregister all existing callbacks but not register any new callbacks.
            /// </remarks>
            /// <seealso cref="GameplayActions.AddCallbacks(IGameplayActions)" />
            /// <seealso cref="GameplayActions.RemoveCallbacks(IGameplayActions)" />
            /// <seealso cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />
            public void SetCallbacks(IGameplayActions instance)
            {
                foreach (var item in m_Wrapper.m_GameplayActionsCallbackInterfaces)
                    UnregisterCallbacks(item);
                m_Wrapper.m_GameplayActionsCallbackInterfaces.Clear();
                AddCallbacks(instance);
            }
        }
        /// <summary>
        /// Provides a new <see cref="GameplayActions" /> instance referencing this action map.
        /// </summary>
        public GameplayActions @Gameplay => new GameplayActions(this);
        /// <summary>
        /// Interface to implement callback methods for all input action callbacks associated with input actions defined by "Gameplay" which allows adding and removing callbacks.
        /// </summary>
        /// <seealso cref="GameplayActions.AddCallbacks(IGameplayActions)" />
        /// <seealso cref="GameplayActions.RemoveCallbacks(IGameplayActions)" />
        public interface IGameplayActions
        {
            /// <summary>
            /// Method invoked when associated input action "Steer" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnSteer(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Gas" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnGas(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Break" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnBreak(InputAction.CallbackContext context);
        }
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Input/InputController.cs`

```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using InputMap;
public class InputController : MonoBehaviour, InputMap.PlayerInput.IGameplayActions
{
    InputMap.PlayerInput input;
    CarController carController;
    private void Awake()
    {
        input = new InputMap.PlayerInput();
        input.Gameplay.AddCallbacks(this);
        carController = FindAnyObjectByType<CarController>();
    }
    private void OnEnable()
    {
        input.Enable();
    }
    private void OnDisable()
    {
        input.Disable();
    }
    private void OnDestroy()
    {
        input.Gameplay.RemoveCallbacks(this);
        input.Dispose();
    }

    public void OnBreak(InputAction.CallbackContext context)
    {
        carController.SetBrakeInput(context.ReadValue<float>());
    }

    public void OnGas(InputAction.CallbackContext context)
    {
        carController.SetGasInput(context.ReadValue<float>());
    }

    public void OnSteer(InputAction.CallbackContext context)
    {
        carController.SetSteerInput(context.ReadValue<float>());
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Passenger/Passenger.cs`

```csharp
using System;
using System.Collections;
using UnityEngine;

public class Passenger : MonoBehaviour
{
    public Collider sphereCollider;

    void Awake()
    {
        if (sphereCollider == null) sphereCollider = GetComponent<Collider>();
    }

    public void MoveTowardsBus(Vector3 busPosition, float speed = 4f, Action onArrived = null)
    {
        StopAllCoroutines();
        StartCoroutine(MoveRoutine(busPosition, speed, onArrived));
    }

    IEnumerator MoveRoutine(Vector3 target, float speed, Action onArrived)
    {
        while (Vector3.Distance(transform.position, target) > 0.5f)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            yield return null;
        }
        onArrived?.Invoke();
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Passenger/PassengerHandler.cs`

```csharp
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

public class PassengerHandler : MonoBehaviour
{
    [SerializeField] private GameObject pass_prefab;
    [SerializeField] private int initialPoolSize = 30;

    public PoolFactory passengerPool;
    public List<Passenger> activePassengers = new();

    BusMotor bus;

    void Awake()
    {
        bus = FindFirstObjectByType<BusMotor>();
        if (pass_prefab != null)
        {
            passengerPool = new PoolFactory(pass_prefab, initialPoolSize, transform);
        }
    }

    void OnEnable()
    {
        EventBus.Subscribe<BusArrivedAtStop>(OnBusArrived);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<BusArrivedAtStop>(OnBusArrived);
    }

    /// <summary>
    /// Genera peatones visuales en la posición de una parada.
    /// </summary>
    public void SpawnVisualPassengersAtStop(Vector3 stopPosition, int count)
    {
        if (passengerPool == null) return;

        for (int i = 0; i < count; i++)
        {
            GameObject go = passengerPool.GetObject();
            Vector3 offset = new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
            go.transform.position = stopPosition + offset;
            go.transform.rotation = Quaternion.identity;

            if (go.TryGetComponent(out Passenger pas))
            {
                activePassengers.Add(pas);
            }
        }
    }

    void OnBusArrived(BusArrivedAtStop e)
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
        Vector3 busPos = bus != null ? bus.transform.position : transform.position;

        // Animar pasajeros cercanos para que suban al autobús
        for (int i = activePassengers.Count - 1; i >= 0; i--)
        {
            Passenger pas = activePassengers[i];
            if (pas == null) continue;

            if (Vector3.Distance(pas.transform.position, busPos) < 25f)
            {
                activePassengers.RemoveAt(i);
                pas.MoveTowardsBus(busPos, 5f, () =>
                {
                    if (passengerPool != null && pas != null)
                    {
                        passengerPool.ReturnObject(pas.gameObject);
                    }
                });
            }
        }
    }

    public void ClearAll()
    {
        if (passengerPool == null) return;
        foreach (var pas in activePassengers)
        {
            if (pas != null) passengerPool.ReturnObject(pas.gameObject);
        }
        activePassengers.Clear();
    }
}

public class PoolFactory
{
    public GameObject go;
    public int poolSize;
    public Transform parent;
    public List<GameObject> pool = new();

    public PoolFactory(GameObject prefab, int size, Transform parentTransform = null)
    {
        go = prefab;
        poolSize = size;
        parent = parentTransform;
        CreatePool();
    }

    public void CreatePool()
    {
        if (go == null) return;
        for (int i = 0; i < poolSize; i++)
        {
            GameObject obj = Object.Instantiate(go);
            obj.name = $"{go.name}_{i}";
            obj.transform.SetParent(parent, false);
            pool.Add(obj);
            obj.SetActive(false);
        }
    }

    public GameObject GetObject()
    {
        foreach (GameObject obj in pool)
        {
            if (obj != null && !obj.activeInHierarchy)
            {
                obj.SetActive(true);
                return obj;
            }
        }

        // Si no hay objetos inactivos disponibles, expandir pool
        if (go != null)
        {
            GameObject newObj = Object.Instantiate(go);
            newObj.transform.SetParent(parent, false);
            newObj.SetActive(true);
            pool.Add(newObj);
            return newObj;
        }

        return null;
    }

    public void ReturnObject(GameObject obj)
    {
        if (obj == null) return;
        obj.SetActive(false);
        if (parent != null) obj.transform.SetParent(parent, false);
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Upgrades/BusStatSO.cs`

```csharp
using System;
using UnityEngine;

[CreateAssetMenu(fileName = "BusStat", menuName = "BusStat")]
public class BusStatSO : ScriptableObject
{
    public Stat[] stats = new Stat[Enum.GetValues(typeof(BusStatsLegacy)).Length];

    private void OnValidate()
    {
        if (stats == null || stats.Length != Enum.GetValues(typeof(BusStatsLegacy)).Length)
        {
            stats = new Stat[Enum.GetValues(typeof(BusStatsLegacy)).Length];
        }

        for (int i = 0; i < stats.Length; i++)
        {
            stats[i].stat = (BusStatsLegacy)i;
            stats[i].statName = stats[i].stat.ToString();
        }
    }

    public float GetValue(BusStatsLegacy type)
    {
        if (stats == null) return 0f;
        for (int i = 0; i < stats.Length; i++)
        {
            if (stats[i].stat == type) return stats[i].value;
        }
        return 0f;
    }

    public void SetValue(BusStatsLegacy type, float value)
    {
        if (stats == null) return;
        for (int i = 0; i < stats.Length; i++)
        {
            if (stats[i].stat == type)
            {
                stats[i].value = value;
                return;
            }
        }
    }

    /// <summary>
    /// Aplica los valores de este ScriptableObject al sistema unificado de modificadores BusStats.
    /// </summary>
    public void ApplyToBusStats(BusStats targetStats, object source = null)
    {
        if (targetStats == null || stats == null) return;
        source ??= this;

        for (int i = 0; i < stats.Length; i++)
        {
            if (stats[i].stat.TryConvertToStatType(out StatType statType))
            {
                if (stats[i].value > 0f)
                {
                    targetStats.Set(source, statType, stats[i].value);
                }
            }
        }
    }
}

[Serializable]
public struct Stat
{
    public string statName;
    public float value;
    public BusStatsLegacy stat;

    public void AddValue(float add)
    {
        value += add;
    }
}
```

#### `EncavaRacingGJ+/Assets/Scripts/Upgrades/UpgradeHandler.cs`

```csharp
using UnityEngine;

public class UpgradeHandler : MonoBehaviour
{
    public static UpgradeHandler instance;

    public BusStatSO busStats;

    #region UPGRADE STAT

    public Stat GetStat(BusStatsLegacy type)
    {
        if (busStats == null || busStats.stats == null) return new Stat();

        foreach (var item in busStats.stats)
        {
            if (item.stat == type)
            {
                return item;
            }
        }
        return new Stat();
    }

    public void UpgradeBusStat(BusStatsLegacy type, float value, bool isMulti = false)
    {
        if (busStats == null || busStats.stats == null) return;

        for (int i = 0; i < busStats.stats.Length; i++)
        {
            if (busStats.stats[i].stat == type)
            {
                float valueToAdd = value;
                if (isMulti)
                {
                    valueToAdd = busStats.stats[i].value * (value - 1f);
                }

                // Corrección del bug de struct: modificamos directamente el elemento del array
                busStats.stats[i].value += valueToAdd;

                // Propagar al sistema de BusStats del chasis en tiempo de ejecución
                if (type.TryConvertToStatType(out StatType statType))
                {
                    var bus = FindFirstObjectByType<BusMotor>();
                    if (bus != null && bus.Stats != null)
                    {
                        bus.Stats.Set(this, statType, busStats.stats[i].value);
                    }
                }
                break;
            }
        }
    }

    #endregion

    private void Awake()
    {
        if (instance == null) instance = this;
        else { Destroy(gameObject); }
    }
}
```

### 18.5 Scripts generados por Input System (referencia)

#### `EncavaRacingGJ+/Assets/_Frameworks/Input/GameInput.cs`

```csharp
//------------------------------------------------------------------------------
// <auto-generated>
//     This code was auto-generated by com.unity.inputsystem:InputActionCodeGenerator
//     version 1.19.0
//     from Assets/_Frameworks/Input/GameInput.inputactions
//
//     Changes to this file may cause incorrect behavior and will be lost if
//     the code is regenerated.
// </auto-generated>
//------------------------------------------------------------------------------

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Framework.Input
{
    /// <summary>
    /// Provides programmatic access to <see cref="InputActionAsset" />, <see cref="InputActionMap" />, <see cref="InputAction" /> and <see cref="InputControlScheme" /> instances defined in asset "Assets/_Frameworks/Input/GameInput.inputactions".
    /// </summary>
    /// <remarks>
    /// This class is source generated and any manual edits will be discarded if the associated asset is reimported or modified.
    /// </remarks>
    /// <example>
    /// <code>
    /// using namespace UnityEngine;
    /// using UnityEngine.InputSystem;
    ///
    /// // Example of using an InputActionMap named "Player" from a UnityEngine.MonoBehaviour implementing callback interface.
    /// public class Example : MonoBehaviour, MyActions.IPlayerActions
    /// {
    ///     private MyActions_Actions m_Actions;                  // Source code representation of asset.
    ///     private MyActions_Actions.PlayerActions m_Player;     // Source code representation of action map.
    ///
    ///     void Awake()
    ///     {
    ///         m_Actions = new MyActions_Actions();              // Create asset object.
    ///         m_Player = m_Actions.Player;                      // Extract action map object.
    ///         m_Player.AddCallbacks(this);                      // Register callback interface IPlayerActions.
    ///     }
    ///
    ///     void OnDestroy()
    ///     {
    ///         m_Actions.Dispose();                              // Destroy asset object.
    ///     }
    ///
    ///     void OnEnable()
    ///     {
    ///         m_Player.Enable();                                // Enable all actions within map.
    ///     }
    ///
    ///     void OnDisable()
    ///     {
    ///         m_Player.Disable();                               // Disable all actions within map.
    ///     }
    ///
    ///     #region Interface implementation of MyActions.IPlayerActions
    ///
    ///     // Invoked when "Move" action is either started, performed or canceled.
    ///     public void OnMove(InputAction.CallbackContext context)
    ///     {
    ///         Debug.Log($"OnMove: {context.ReadValue&lt;Vector2&gt;()}");
    ///     }
    ///
    ///     // Invoked when "Attack" action is either started, performed or canceled.
    ///     public void OnAttack(InputAction.CallbackContext context)
    ///     {
    ///         Debug.Log($"OnAttack: {context.ReadValue&lt;float&gt;()}");
    ///     }
    ///
    ///     #endregion
    /// }
    /// </code>
    /// </example>
    public partial class @GameInput: IInputActionCollection2, IDisposable
    {
        /// <summary>
        /// Provides access to the underlying asset instance.
        /// </summary>
        public InputActionAsset asset { get; }

        /// <summary>
        /// Constructs a new instance.
        /// </summary>
        public @GameInput()
        {
            asset = InputActionAsset.FromJson(@"{
    ""version"": 1,
    ""name"": ""GameInput"",
    ""maps"": [
        {
            ""name"": ""Gameplay"",
            ""id"": ""df70fa95-8a34-4494-b137-73ab6b9c7d37"",
            ""actions"": [
                {
                    ""name"": ""Move"",
                    ""type"": ""Value"",
                    ""id"": ""351f2ccd-1f9f-44bf-9bec-d62ac5c5f408"",
                    ""expectedControlType"": ""Vector2"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""Look"",
                    ""type"": ""Value"",
                    ""id"": ""6b444451-8a00-4d00-a97e-f47457f736a8"",
                    ""expectedControlType"": ""Vector2"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""Attack"",
                    ""type"": ""Button"",
                    ""id"": ""6c2ab1b8-8984-453a-af3d-a3c78ae1679a"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Interact"",
                    ""type"": ""Button"",
                    ""id"": ""852140f2-7766-474d-8707-702459ba45f3"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": ""Hold"",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Crouch"",
                    ""type"": ""Button"",
                    ""id"": ""27c5f898-bc57-4ee1-8800-db469aca5fe3"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Jump"",
                    ""type"": ""Button"",
                    ""id"": ""f1ba0d36-48eb-4cd5-b651-1c94a6531f70"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Previous"",
                    ""type"": ""Button"",
                    ""id"": ""2776c80d-3c14-4091-8c56-d04ced07a2b0"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Next"",
                    ""type"": ""Button"",
                    ""id"": ""b7230bb6-fc9b-4f52-8b25-f5e19cb2c2ba"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Dash"",
                    ""type"": ""Button"",
                    ""id"": ""641cd816-40e6-41b4-8c3d-04687c349290"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                }
            ],
            ""bindings"": [
                {
                    ""name"": """",
                    ""id"": ""978bfe49-cc26-4a3d-ab7b-7d7a29327403"",
                    ""path"": ""<Gamepad>/leftStick"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""WASD"",
                    ""id"": ""00ca640b-d935-4593-8157-c05846ea39b3"",
                    ""path"": ""Dpad"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Move"",
                    ""isComposite"": true,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""up"",
                    ""id"": ""e2062cb9-1b15-46a2-838c-2f8d72a0bdd9"",
                    ""path"": ""<Keyboard>/w"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""up"",
                    ""id"": ""8180e8bd-4097-4f4e-ab88-4523101a6ce9"",
                    ""path"": ""<Keyboard>/upArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""320bffee-a40b-4347-ac70-c210eb8bc73a"",
                    ""path"": ""<Keyboard>/s"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""1c5327b5-f71c-4f60-99c7-4e737386f1d1"",
                    ""path"": ""<Keyboard>/downArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""d2581a9b-1d11-4566-b27d-b92aff5fabbc"",
                    ""path"": ""<Keyboard>/a"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""2e46982e-44cc-431b-9f0b-c11910bf467a"",
                    ""path"": ""<Keyboard>/leftArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""fcfe95b8-67b9-4526-84b5-5d0bc98d6400"",
                    ""path"": ""<Keyboard>/d"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""77bff152-3580-4b21-b6de-dcd0c7e41164"",
                    ""path"": ""<Keyboard>/rightArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": """",
                    ""id"": ""1635d3fe-58b6-4ba9-a4e2-f4b964f6b5c8"",
                    ""path"": ""<XRController>/{Primary2DAxis}"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""3ea4d645-4504-4529-b061-ab81934c3752"",
                    ""path"": ""<Joystick>/stick"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Move"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""c1f7a91b-d0fd-4a62-997e-7fb9b69bf235"",
                    ""path"": ""<Gamepad>/rightStick"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Look"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""8c8e490b-c610-4785-884f-f04217b23ca4"",
                    ""path"": ""<Pointer>/delta"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse;Touch"",
                    ""action"": ""Look"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""3e5f5442-8668-4b27-a940-df99bad7e831"",
                    ""path"": ""<Joystick>/{Hatswitch}"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Look"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""143bb1cd-cc10-4eca-a2f0-a3664166fe91"",
                    ""path"": ""<Gamepad>/buttonWest"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""05f6913d-c316-48b2-a6bb-e225f14c7960"",
                    ""path"": ""<Mouse>/leftButton"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""886e731e-7071-4ae4-95c0-e61739dad6fd"",
                    ""path"": ""<Touchscreen>/primaryTouch/tap"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Touch"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""ee3d0cd2-254e-47a7-a8cb-bc94d9658c54"",
                    ""path"": ""<Joystick>/trigger"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""8255d333-5683-4943-a58a-ccb207ff1dce"",
                    ""path"": ""<XRController>/{PrimaryAction}"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""b3c1c7f0-bd20-4ee7-a0f1-899b24bca6d7"",
                    ""path"": ""<Keyboard>/enter"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Attack"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""cbac6039-9c09-46a1-b5f2-4e5124ccb5ed"",
                    ""path"": ""<Keyboard>/2"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Next"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""e15ca19d-e649-4852-97d5-7fe8ccc44e94"",
                    ""path"": ""<Gamepad>/dpad/right"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Next"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""f2e9ba44-c423-42a7-ad56-f20975884794"",
                    ""path"": ""<Keyboard>/leftShift"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Dash"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""8cbb2f4b-a784-49cc-8d5e-c010b8c7f4e6"",
                    ""path"": ""<Gamepad>/leftStickPress"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Dash"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""d8bf24bf-3f2f-4160-a97c-38ec1eb520ba"",
                    ""path"": ""<XRController>/trigger"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""Dash"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""eb40bb66-4559-4dfa-9a2f-820438abb426"",
                    ""path"": ""<Keyboard>/space"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Jump"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""daba33a1-ad0c-4742-a909-43ad1cdfbeb6"",
                    ""path"": ""<Gamepad>/buttonSouth"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Jump"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""603f3daf-40bd-4854-8724-93e8017f59e3"",
                    ""path"": ""<XRController>/secondaryButton"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""Jump"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""1534dc16-a6aa-499d-9c3a-22b47347b52a"",
                    ""path"": ""<Keyboard>/1"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Previous"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""25060bbd-a3a6-476e-8fba-45ae484aad05"",
                    ""path"": ""<Gamepad>/dpad/left"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Previous"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""1c04ea5f-b012-41d1-a6f7-02e963b52893"",
                    ""path"": ""<Keyboard>/e"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Interact"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""b3f66d0b-7751-423f-908b-a11c5bd95930"",
                    ""path"": ""<Gamepad>/buttonNorth"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Interact"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""4f4649ac-64a8-4a73-af11-b3faef356a4d"",
                    ""path"": ""<Gamepad>/buttonEast"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Gamepad"",
                    ""action"": ""Crouch"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""36e52cba-0905-478e-a818-f4bfcb9f3b9a"",
                    ""path"": ""<Keyboard>/c"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Crouch"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                }
            ]
        },
        {
            ""name"": ""UI"",
            ""id"": ""272f6d14-89ba-496f-b7ff-215263d3219f"",
            ""actions"": [
                {
                    ""name"": ""Navigate"",
                    ""type"": ""PassThrough"",
                    ""id"": ""c95b2375-e6d9-4b88-9c4c-c5e76515df4b"",
                    ""expectedControlType"": ""Vector2"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Submit"",
                    ""type"": ""Button"",
                    ""id"": ""7607c7b6-cd76-4816-beef-bd0341cfe950"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Cancel"",
                    ""type"": ""Button"",
                    ""id"": ""15cef263-9014-4fd5-94d9-4e4a6234a6ef"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""Point"",
                    ""type"": ""PassThrough"",
                    ""id"": ""32b35790-4ed0-4e9a-aa41-69ac6d629449"",
                    ""expectedControlType"": ""Vector2"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""Click"",
                    ""type"": ""PassThrough"",
                    ""id"": ""3c7022bf-7922-4f7c-a998-c437916075ad"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": true
                },
                {
                    ""name"": ""RightClick"",
                    ""type"": ""PassThrough"",
                    ""id"": ""44b200b1-1557-4083-816c-b22cbdf77ddf"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""MiddleClick"",
                    ""type"": ""PassThrough"",
                    ""id"": ""dad70c86-b58c-4b17-88ad-f5e53adf419e"",
                    ""expectedControlType"": ""Button"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""ScrollWheel"",
                    ""type"": ""PassThrough"",
                    ""id"": ""0489e84a-4833-4c40-bfae-cea84b696689"",
                    ""expectedControlType"": ""Vector2"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""TrackedDevicePosition"",
                    ""type"": ""PassThrough"",
                    ""id"": ""24908448-c609-4bc3-a128-ea258674378a"",
                    ""expectedControlType"": ""Vector3"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                },
                {
                    ""name"": ""TrackedDeviceOrientation"",
                    ""type"": ""PassThrough"",
                    ""id"": ""9caa3d8a-6b2f-4e8e-8bad-6ede561bd9be"",
                    ""expectedControlType"": ""Quaternion"",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                }
            ],
            ""bindings"": [
                {
                    ""name"": ""Gamepad"",
                    ""id"": ""809f371f-c5e2-4e7a-83a1-d867598f40dd"",
                    ""path"": ""2DVector"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Navigate"",
                    ""isComposite"": true,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""up"",
                    ""id"": ""14a5d6e8-4aaf-4119-a9ef-34b8c2c548bf"",
                    ""path"": ""<Gamepad>/leftStick/up"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""up"",
                    ""id"": ""9144cbe6-05e1-4687-a6d7-24f99d23dd81"",
                    ""path"": ""<Gamepad>/rightStick/up"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""2db08d65-c5fb-421b-983f-c71163608d67"",
                    ""path"": ""<Gamepad>/leftStick/down"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""58748904-2ea9-4a80-8579-b500e6a76df8"",
                    ""path"": ""<Gamepad>/rightStick/down"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""8ba04515-75aa-45de-966d-393d9bbd1c14"",
                    ""path"": ""<Gamepad>/leftStick/left"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""712e721c-bdfb-4b23-a86c-a0d9fcfea921"",
                    ""path"": ""<Gamepad>/rightStick/left"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""fcd248ae-a788-4676-a12e-f4d81205600b"",
                    ""path"": ""<Gamepad>/leftStick/right"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""1f04d9bc-c50b-41a1-bfcc-afb75475ec20"",
                    ""path"": ""<Gamepad>/rightStick/right"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": """",
                    ""id"": ""fb8277d4-c5cd-4663-9dc7-ee3f0b506d90"",
                    ""path"": ""<Gamepad>/dpad"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Gamepad"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""Joystick"",
                    ""id"": ""e25d9774-381c-4a61-b47c-7b6b299ad9f9"",
                    ""path"": ""2DVector"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Navigate"",
                    ""isComposite"": true,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""up"",
                    ""id"": ""3db53b26-6601-41be-9887-63ac74e79d19"",
                    ""path"": ""<Joystick>/stick/up"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""0cb3e13e-3d90-4178-8ae6-d9c5501d653f"",
                    ""path"": ""<Joystick>/stick/down"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""0392d399-f6dd-4c82-8062-c1e9c0d34835"",
                    ""path"": ""<Joystick>/stick/left"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""942a66d9-d42f-43d6-8d70-ecb4ba5363bc"",
                    ""path"": ""<Joystick>/stick/right"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Joystick"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""Keyboard"",
                    ""id"": ""ff527021-f211-4c02-933e-5976594c46ed"",
                    ""path"": ""2DVector"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Navigate"",
                    ""isComposite"": true,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": ""up"",
                    ""id"": ""563fbfdd-0f09-408d-aa75-8642c4f08ef0"",
                    ""path"": ""<Keyboard>/w"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""up"",
                    ""id"": ""eb480147-c587-4a33-85ed-eb0ab9942c43"",
                    ""path"": ""<Keyboard>/upArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""2bf42165-60bc-42ca-8072-8c13ab40239b"",
                    ""path"": ""<Keyboard>/s"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""down"",
                    ""id"": ""85d264ad-e0a0-4565-b7ff-1a37edde51ac"",
                    ""path"": ""<Keyboard>/downArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""74214943-c580-44e4-98eb-ad7eebe17902"",
                    ""path"": ""<Keyboard>/a"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""left"",
                    ""id"": ""cea9b045-a000-445b-95b8-0c171af70a3b"",
                    ""path"": ""<Keyboard>/leftArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""8607c725-d935-4808-84b1-8354e29bab63"",
                    ""path"": ""<Keyboard>/d"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": ""right"",
                    ""id"": ""4cda81dc-9edd-4e03-9d7c-a71a14345d0b"",
                    ""path"": ""<Keyboard>/rightArrow"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Navigate"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": true
                },
                {
                    ""name"": """",
                    ""id"": ""9e92bb26-7e3b-4ec4-b06b-3c8f8e498ddc"",
                    ""path"": ""*/{Submit}"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse;Gamepad;Touch;Joystick;XR"",
                    ""action"": ""Submit"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""82627dcc-3b13-4ba9-841d-e4b746d6553e"",
                    ""path"": ""*/{Cancel}"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse;Gamepad;Touch;Joystick;XR"",
                    ""action"": ""Cancel"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""c52c8e0b-8179-41d3-b8a1-d149033bbe86"",
                    ""path"": ""<Mouse>/position"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Point"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""e1394cbc-336e-44ce-9ea8-6007ed6193f7"",
                    ""path"": ""<Pen>/position"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""Point"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""5693e57a-238a-46ed-b5ae-e64e6e574302"",
                    ""path"": ""<Touchscreen>/touch*/position"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Touch"",
                    ""action"": ""Point"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""4faf7dc9-b979-4210-aa8c-e808e1ef89f5"",
                    ""path"": ""<Mouse>/leftButton"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Click"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""8d66d5ba-88d7-48e6-b1cd-198bbfef7ace"",
                    ""path"": ""<Pen>/tip"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""Click"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""47c2a644-3ebc-4dae-a106-589b7ca75b59"",
                    ""path"": ""<Touchscreen>/touch*/press"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Touch"",
                    ""action"": ""Click"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""bb9e6b34-44bf-4381-ac63-5aa15d19f677"",
                    ""path"": ""<XRController>/trigger"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""Click"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""38c99815-14ea-4617-8627-164d27641299"",
                    ""path"": ""<Mouse>/scroll"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": "";Keyboard&Mouse"",
                    ""action"": ""ScrollWheel"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""4c191405-5738-4d4b-a523-c6a301dbf754"",
                    ""path"": ""<Mouse>/rightButton"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""RightClick"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""24066f69-da47-44f3-a07e-0015fb02eb2e"",
                    ""path"": ""<Mouse>/middleButton"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""Keyboard&Mouse"",
                    ""action"": ""MiddleClick"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""7236c0d9-6ca3-47cf-a6ee-a97f5b59ea77"",
                    ""path"": ""<XRController>/devicePosition"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""TrackedDevicePosition"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""23e01e3a-f935-4948-8d8b-9bcac77714fb"",
                    ""path"": ""<XRController>/deviceRotation"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": ""XR"",
                    ""action"": ""TrackedDeviceOrientation"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                }
            ]
        },
        {
            ""name"": ""Common"",
            ""id"": ""921bdb7e-3fbc-440b-8231-9e589d995feb"",
            ""actions"": [
                {
                    ""name"": ""Pause"",
                    ""type"": ""Button"",
                    ""id"": ""2eb66987-1266-4a73-9c74-669aa41a5cc3"",
                    ""expectedControlType"": """",
                    ""processors"": """",
                    ""interactions"": """",
                    ""initialStateCheck"": false
                }
            ],
            ""bindings"": [
                {
                    ""name"": """",
                    ""id"": ""045a1eee-f64d-430b-b63d-0440fccd4844"",
                    ""path"": ""<Gamepad>/start"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Pause"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                },
                {
                    ""name"": """",
                    ""id"": ""0b443f3e-74bc-4903-a89d-611dcb075811"",
                    ""path"": ""<Keyboard>/escape"",
                    ""interactions"": """",
                    ""processors"": """",
                    ""groups"": """",
                    ""action"": ""Pause"",
                    ""isComposite"": false,
                    ""isPartOfComposite"": false
                }
            ]
        }
    ],
    ""controlSchemes"": [
        {
            ""name"": ""Keyboard&Mouse"",
            ""bindingGroup"": ""Keyboard&Mouse"",
            ""devices"": [
                {
                    ""devicePath"": ""<Keyboard>"",
                    ""isOptional"": false,
                    ""isOR"": false
                },
                {
                    ""devicePath"": ""<Mouse>"",
                    ""isOptional"": false,
                    ""isOR"": false
                }
            ]
        },
        {
            ""name"": ""Gamepad"",
            ""bindingGroup"": ""Gamepad"",
            ""devices"": [
                {
                    ""devicePath"": ""<Gamepad>"",
                    ""isOptional"": false,
                    ""isOR"": false
                }
            ]
        },
        {
            ""name"": ""Touch"",
            ""bindingGroup"": ""Touch"",
            ""devices"": [
                {
                    ""devicePath"": ""<Touchscreen>"",
                    ""isOptional"": false,
                    ""isOR"": false
                }
            ]
        },
        {
            ""name"": ""Joystick"",
            ""bindingGroup"": ""Joystick"",
            ""devices"": [
                {
                    ""devicePath"": ""<Joystick>"",
                    ""isOptional"": false,
                    ""isOR"": false
                }
            ]
        },
        {
            ""name"": ""XR"",
            ""bindingGroup"": ""XR"",
            ""devices"": [
                {
                    ""devicePath"": ""<XRController>"",
                    ""isOptional"": false,
                    ""isOR"": false
                }
            ]
        }
    ]
}");
            // Gameplay
            m_Gameplay = asset.FindActionMap("Gameplay", throwIfNotFound: true);
            m_Gameplay_Move = m_Gameplay.FindAction("Move", throwIfNotFound: true);
            m_Gameplay_Look = m_Gameplay.FindAction("Look", throwIfNotFound: true);
            m_Gameplay_Attack = m_Gameplay.FindAction("Attack", throwIfNotFound: true);
            m_Gameplay_Interact = m_Gameplay.FindAction("Interact", throwIfNotFound: true);
            m_Gameplay_Crouch = m_Gameplay.FindAction("Crouch", throwIfNotFound: true);
            m_Gameplay_Jump = m_Gameplay.FindAction("Jump", throwIfNotFound: true);
            m_Gameplay_Previous = m_Gameplay.FindAction("Previous", throwIfNotFound: true);
            m_Gameplay_Next = m_Gameplay.FindAction("Next", throwIfNotFound: true);
            m_Gameplay_Dash = m_Gameplay.FindAction("Dash", throwIfNotFound: true);
            // UI
            m_UI = asset.FindActionMap("UI", throwIfNotFound: true);
            m_UI_Navigate = m_UI.FindAction("Navigate", throwIfNotFound: true);
            m_UI_Submit = m_UI.FindAction("Submit", throwIfNotFound: true);
            m_UI_Cancel = m_UI.FindAction("Cancel", throwIfNotFound: true);
            m_UI_Point = m_UI.FindAction("Point", throwIfNotFound: true);
            m_UI_Click = m_UI.FindAction("Click", throwIfNotFound: true);
            m_UI_RightClick = m_UI.FindAction("RightClick", throwIfNotFound: true);
            m_UI_MiddleClick = m_UI.FindAction("MiddleClick", throwIfNotFound: true);
            m_UI_ScrollWheel = m_UI.FindAction("ScrollWheel", throwIfNotFound: true);
            m_UI_TrackedDevicePosition = m_UI.FindAction("TrackedDevicePosition", throwIfNotFound: true);
            m_UI_TrackedDeviceOrientation = m_UI.FindAction("TrackedDeviceOrientation", throwIfNotFound: true);
            // Common
            m_Common = asset.FindActionMap("Common", throwIfNotFound: true);
            m_Common_Pause = m_Common.FindAction("Pause", throwIfNotFound: true);
        }

        ~@GameInput()
        {
            UnityEngine.Debug.Assert(!m_Gameplay.enabled, "This will cause a leak and performance issues, GameInput.Gameplay.Disable() has not been called.");
            UnityEngine.Debug.Assert(!m_UI.enabled, "This will cause a leak and performance issues, GameInput.UI.Disable() has not been called.");
            UnityEngine.Debug.Assert(!m_Common.enabled, "This will cause a leak and performance issues, GameInput.Common.Disable() has not been called.");
        }

        /// <summary>
        /// Destroys this asset and all associated <see cref="InputAction"/> instances.
        /// </summary>
        public void Dispose()
        {
            UnityEngine.Object.Destroy(asset);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.bindingMask" />
        public InputBinding? bindingMask
        {
            get => asset.bindingMask;
            set => asset.bindingMask = value;
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.devices" />
        public ReadOnlyArray<InputDevice>? devices
        {
            get => asset.devices;
            set => asset.devices = value;
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.controlSchemes" />
        public ReadOnlyArray<InputControlScheme> controlSchemes => asset.controlSchemes;

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Contains(InputAction)" />
        public bool Contains(InputAction action)
        {
            return asset.Contains(action);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.GetEnumerator()" />
        public IEnumerator<InputAction> GetEnumerator()
        {
            return asset.GetEnumerator();
        }

        /// <inheritdoc cref="IEnumerable.GetEnumerator()" />
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Enable()" />
        public void Enable()
        {
            asset.Enable();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.Disable()" />
        public void Disable()
        {
            asset.Disable();
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.bindings" />
        public IEnumerable<InputBinding> bindings => asset.bindings;

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.FindAction(string, bool)" />
        public InputAction FindAction(string actionNameOrId, bool throwIfNotFound = false)
        {
            return asset.FindAction(actionNameOrId, throwIfNotFound);
        }

        /// <inheritdoc cref="UnityEngine.InputSystem.InputActionAsset.FindBinding(InputBinding, out InputAction)" />
        public int FindBinding(InputBinding bindingMask, out InputAction action)
        {
            return asset.FindBinding(bindingMask, out action);
        }

        // Gameplay
        private readonly InputActionMap m_Gameplay;
        private List<IGameplayActions> m_GameplayActionsCallbackInterfaces = new List<IGameplayActions>();
        private readonly InputAction m_Gameplay_Move;
        private readonly InputAction m_Gameplay_Look;
        private readonly InputAction m_Gameplay_Attack;
        private readonly InputAction m_Gameplay_Interact;
        private readonly InputAction m_Gameplay_Crouch;
        private readonly InputAction m_Gameplay_Jump;
        private readonly InputAction m_Gameplay_Previous;
        private readonly InputAction m_Gameplay_Next;
        private readonly InputAction m_Gameplay_Dash;
        /// <summary>
        /// Provides access to input actions defined in input action map "Gameplay".
        /// </summary>
        public struct GameplayActions
        {
            private @GameInput m_Wrapper;

            /// <summary>
            /// Construct a new instance of the input action map wrapper class.
            /// </summary>
            public GameplayActions(@GameInput wrapper) { m_Wrapper = wrapper; }
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Move".
            /// </summary>
            public InputAction @Move => m_Wrapper.m_Gameplay_Move;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Look".
            /// </summary>
            public InputAction @Look => m_Wrapper.m_Gameplay_Look;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Attack".
            /// </summary>
            public InputAction @Attack => m_Wrapper.m_Gameplay_Attack;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Interact".
            /// </summary>
            public InputAction @Interact => m_Wrapper.m_Gameplay_Interact;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Crouch".
            /// </summary>
            public InputAction @Crouch => m_Wrapper.m_Gameplay_Crouch;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Jump".
            /// </summary>
            public InputAction @Jump => m_Wrapper.m_Gameplay_Jump;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Previous".
            /// </summary>
            public InputAction @Previous => m_Wrapper.m_Gameplay_Previous;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Next".
            /// </summary>
            public InputAction @Next => m_Wrapper.m_Gameplay_Next;
            /// <summary>
            /// Provides access to the underlying input action "Gameplay/Dash".
            /// </summary>
            public InputAction @Dash => m_Wrapper.m_Gameplay_Dash;
            /// <summary>
            /// Provides access to the underlying input action map instance.
            /// </summary>
            public InputActionMap Get() { return m_Wrapper.m_Gameplay; }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Enable()" />
            public void Enable() { Get().Enable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Disable()" />
            public void Disable() { Get().Disable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.enabled" />
            public bool enabled => Get().enabled;
            /// <summary>
            /// Implicitly converts an <see ref="GameplayActions" /> to an <see ref="InputActionMap" /> instance.
            /// </summary>
            public static implicit operator InputActionMap(GameplayActions set) { return set.Get(); }
            /// <summary>
            /// Adds <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <param name="instance">Callback instance.</param>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c> or <paramref name="instance"/> have already been added this method does nothing.
            /// </remarks>
            /// <seealso cref="GameplayActions" />
            public void AddCallbacks(IGameplayActions instance)
            {
                if (instance == null || m_Wrapper.m_GameplayActionsCallbackInterfaces.Contains(instance)) return;
                m_Wrapper.m_GameplayActionsCallbackInterfaces.Add(instance);
                @Move.started += instance.OnMove;
                @Move.performed += instance.OnMove;
                @Move.canceled += instance.OnMove;
                @Look.started += instance.OnLook;
                @Look.performed += instance.OnLook;
                @Look.canceled += instance.OnLook;
                @Attack.started += instance.OnAttack;
                @Attack.performed += instance.OnAttack;
                @Attack.canceled += instance.OnAttack;
                @Interact.started += instance.OnInteract;
                @Interact.performed += instance.OnInteract;
                @Interact.canceled += instance.OnInteract;
                @Crouch.started += instance.OnCrouch;
                @Crouch.performed += instance.OnCrouch;
                @Crouch.canceled += instance.OnCrouch;
                @Jump.started += instance.OnJump;
                @Jump.performed += instance.OnJump;
                @Jump.canceled += instance.OnJump;
                @Previous.started += instance.OnPrevious;
                @Previous.performed += instance.OnPrevious;
                @Previous.canceled += instance.OnPrevious;
                @Next.started += instance.OnNext;
                @Next.performed += instance.OnNext;
                @Next.canceled += instance.OnNext;
                @Dash.started += instance.OnDash;
                @Dash.performed += instance.OnDash;
                @Dash.canceled += instance.OnDash;
            }

            /// <summary>
            /// Removes <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <remarks>
            /// Calling this method when <paramref name="instance" /> have not previously been registered has no side-effects.
            /// </remarks>
            /// <seealso cref="GameplayActions" />
            private void UnregisterCallbacks(IGameplayActions instance)
            {
                @Move.started -= instance.OnMove;
                @Move.performed -= instance.OnMove;
                @Move.canceled -= instance.OnMove;
                @Look.started -= instance.OnLook;
                @Look.performed -= instance.OnLook;
                @Look.canceled -= instance.OnLook;
                @Attack.started -= instance.OnAttack;
                @Attack.performed -= instance.OnAttack;
                @Attack.canceled -= instance.OnAttack;
                @Interact.started -= instance.OnInteract;
                @Interact.performed -= instance.OnInteract;
                @Interact.canceled -= instance.OnInteract;
                @Crouch.started -= instance.OnCrouch;
                @Crouch.performed -= instance.OnCrouch;
                @Crouch.canceled -= instance.OnCrouch;
                @Jump.started -= instance.OnJump;
                @Jump.performed -= instance.OnJump;
                @Jump.canceled -= instance.OnJump;
                @Previous.started -= instance.OnPrevious;
                @Previous.performed -= instance.OnPrevious;
                @Previous.canceled -= instance.OnPrevious;
                @Next.started -= instance.OnNext;
                @Next.performed -= instance.OnNext;
                @Next.canceled -= instance.OnNext;
                @Dash.started -= instance.OnDash;
                @Dash.performed -= instance.OnDash;
                @Dash.canceled -= instance.OnDash;
            }

            /// <summary>
            /// Unregisters <param cref="instance" /> and unregisters all input action callbacks via <see cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />.
            /// </summary>
            /// <seealso cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />
            public void RemoveCallbacks(IGameplayActions instance)
            {
                if (m_Wrapper.m_GameplayActionsCallbackInterfaces.Remove(instance))
                    UnregisterCallbacks(instance);
            }

            /// <summary>
            /// Replaces all existing callback instances and previously registered input action callbacks associated with them with callbacks provided via <param cref="instance" />.
            /// </summary>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c>, calling this method will only unregister all existing callbacks but not register any new callbacks.
            /// </remarks>
            /// <seealso cref="GameplayActions.AddCallbacks(IGameplayActions)" />
            /// <seealso cref="GameplayActions.RemoveCallbacks(IGameplayActions)" />
            /// <seealso cref="GameplayActions.UnregisterCallbacks(IGameplayActions)" />
            public void SetCallbacks(IGameplayActions instance)
            {
                foreach (var item in m_Wrapper.m_GameplayActionsCallbackInterfaces)
                    UnregisterCallbacks(item);
                m_Wrapper.m_GameplayActionsCallbackInterfaces.Clear();
                AddCallbacks(instance);
            }
        }
        /// <summary>
        /// Provides a new <see cref="GameplayActions" /> instance referencing this action map.
        /// </summary>
        public GameplayActions @Gameplay => new GameplayActions(this);

        // UI
        private readonly InputActionMap m_UI;
        private List<IUIActions> m_UIActionsCallbackInterfaces = new List<IUIActions>();
        private readonly InputAction m_UI_Navigate;
        private readonly InputAction m_UI_Submit;
        private readonly InputAction m_UI_Cancel;
        private readonly InputAction m_UI_Point;
        private readonly InputAction m_UI_Click;
        private readonly InputAction m_UI_RightClick;
        private readonly InputAction m_UI_MiddleClick;
        private readonly InputAction m_UI_ScrollWheel;
        private readonly InputAction m_UI_TrackedDevicePosition;
        private readonly InputAction m_UI_TrackedDeviceOrientation;
        /// <summary>
        /// Provides access to input actions defined in input action map "UI".
        /// </summary>
        public struct UIActions
        {
            private @GameInput m_Wrapper;

            /// <summary>
            /// Construct a new instance of the input action map wrapper class.
            /// </summary>
            public UIActions(@GameInput wrapper) { m_Wrapper = wrapper; }
            /// <summary>
            /// Provides access to the underlying input action "UI/Navigate".
            /// </summary>
            public InputAction @Navigate => m_Wrapper.m_UI_Navigate;
            /// <summary>
            /// Provides access to the underlying input action "UI/Submit".
            /// </summary>
            public InputAction @Submit => m_Wrapper.m_UI_Submit;
            /// <summary>
            /// Provides access to the underlying input action "UI/Cancel".
            /// </summary>
            public InputAction @Cancel => m_Wrapper.m_UI_Cancel;
            /// <summary>
            /// Provides access to the underlying input action "UI/Point".
            /// </summary>
            public InputAction @Point => m_Wrapper.m_UI_Point;
            /// <summary>
            /// Provides access to the underlying input action "UI/Click".
            /// </summary>
            public InputAction @Click => m_Wrapper.m_UI_Click;
            /// <summary>
            /// Provides access to the underlying input action "UI/RightClick".
            /// </summary>
            public InputAction @RightClick => m_Wrapper.m_UI_RightClick;
            /// <summary>
            /// Provides access to the underlying input action "UI/MiddleClick".
            /// </summary>
            public InputAction @MiddleClick => m_Wrapper.m_UI_MiddleClick;
            /// <summary>
            /// Provides access to the underlying input action "UI/ScrollWheel".
            /// </summary>
            public InputAction @ScrollWheel => m_Wrapper.m_UI_ScrollWheel;
            /// <summary>
            /// Provides access to the underlying input action "UI/TrackedDevicePosition".
            /// </summary>
            public InputAction @TrackedDevicePosition => m_Wrapper.m_UI_TrackedDevicePosition;
            /// <summary>
            /// Provides access to the underlying input action "UI/TrackedDeviceOrientation".
            /// </summary>
            public InputAction @TrackedDeviceOrientation => m_Wrapper.m_UI_TrackedDeviceOrientation;
            /// <summary>
            /// Provides access to the underlying input action map instance.
            /// </summary>
            public InputActionMap Get() { return m_Wrapper.m_UI; }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Enable()" />
            public void Enable() { Get().Enable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Disable()" />
            public void Disable() { Get().Disable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.enabled" />
            public bool enabled => Get().enabled;
            /// <summary>
            /// Implicitly converts an <see ref="UIActions" /> to an <see ref="InputActionMap" /> instance.
            /// </summary>
            public static implicit operator InputActionMap(UIActions set) { return set.Get(); }
            /// <summary>
            /// Adds <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <param name="instance">Callback instance.</param>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c> or <paramref name="instance"/> have already been added this method does nothing.
            /// </remarks>
            /// <seealso cref="UIActions" />
            public void AddCallbacks(IUIActions instance)
            {
                if (instance == null || m_Wrapper.m_UIActionsCallbackInterfaces.Contains(instance)) return;
                m_Wrapper.m_UIActionsCallbackInterfaces.Add(instance);
                @Navigate.started += instance.OnNavigate;
                @Navigate.performed += instance.OnNavigate;
                @Navigate.canceled += instance.OnNavigate;
                @Submit.started += instance.OnSubmit;
                @Submit.performed += instance.OnSubmit;
                @Submit.canceled += instance.OnSubmit;
                @Cancel.started += instance.OnCancel;
                @Cancel.performed += instance.OnCancel;
                @Cancel.canceled += instance.OnCancel;
                @Point.started += instance.OnPoint;
                @Point.performed += instance.OnPoint;
                @Point.canceled += instance.OnPoint;
                @Click.started += instance.OnClick;
                @Click.performed += instance.OnClick;
                @Click.canceled += instance.OnClick;
                @RightClick.started += instance.OnRightClick;
                @RightClick.performed += instance.OnRightClick;
                @RightClick.canceled += instance.OnRightClick;
                @MiddleClick.started += instance.OnMiddleClick;
                @MiddleClick.performed += instance.OnMiddleClick;
                @MiddleClick.canceled += instance.OnMiddleClick;
                @ScrollWheel.started += instance.OnScrollWheel;
                @ScrollWheel.performed += instance.OnScrollWheel;
                @ScrollWheel.canceled += instance.OnScrollWheel;
                @TrackedDevicePosition.started += instance.OnTrackedDevicePosition;
                @TrackedDevicePosition.performed += instance.OnTrackedDevicePosition;
                @TrackedDevicePosition.canceled += instance.OnTrackedDevicePosition;
                @TrackedDeviceOrientation.started += instance.OnTrackedDeviceOrientation;
                @TrackedDeviceOrientation.performed += instance.OnTrackedDeviceOrientation;
                @TrackedDeviceOrientation.canceled += instance.OnTrackedDeviceOrientation;
            }

            /// <summary>
            /// Removes <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <remarks>
            /// Calling this method when <paramref name="instance" /> have not previously been registered has no side-effects.
            /// </remarks>
            /// <seealso cref="UIActions" />
            private void UnregisterCallbacks(IUIActions instance)
            {
                @Navigate.started -= instance.OnNavigate;
                @Navigate.performed -= instance.OnNavigate;
                @Navigate.canceled -= instance.OnNavigate;
                @Submit.started -= instance.OnSubmit;
                @Submit.performed -= instance.OnSubmit;
                @Submit.canceled -= instance.OnSubmit;
                @Cancel.started -= instance.OnCancel;
                @Cancel.performed -= instance.OnCancel;
                @Cancel.canceled -= instance.OnCancel;
                @Point.started -= instance.OnPoint;
                @Point.performed -= instance.OnPoint;
                @Point.canceled -= instance.OnPoint;
                @Click.started -= instance.OnClick;
                @Click.performed -= instance.OnClick;
                @Click.canceled -= instance.OnClick;
                @RightClick.started -= instance.OnRightClick;
                @RightClick.performed -= instance.OnRightClick;
                @RightClick.canceled -= instance.OnRightClick;
                @MiddleClick.started -= instance.OnMiddleClick;
                @MiddleClick.performed -= instance.OnMiddleClick;
                @MiddleClick.canceled -= instance.OnMiddleClick;
                @ScrollWheel.started -= instance.OnScrollWheel;
                @ScrollWheel.performed -= instance.OnScrollWheel;
                @ScrollWheel.canceled -= instance.OnScrollWheel;
                @TrackedDevicePosition.started -= instance.OnTrackedDevicePosition;
                @TrackedDevicePosition.performed -= instance.OnTrackedDevicePosition;
                @TrackedDevicePosition.canceled -= instance.OnTrackedDevicePosition;
                @TrackedDeviceOrientation.started -= instance.OnTrackedDeviceOrientation;
                @TrackedDeviceOrientation.performed -= instance.OnTrackedDeviceOrientation;
                @TrackedDeviceOrientation.canceled -= instance.OnTrackedDeviceOrientation;
            }

            /// <summary>
            /// Unregisters <param cref="instance" /> and unregisters all input action callbacks via <see cref="UIActions.UnregisterCallbacks(IUIActions)" />.
            /// </summary>
            /// <seealso cref="UIActions.UnregisterCallbacks(IUIActions)" />
            public void RemoveCallbacks(IUIActions instance)
            {
                if (m_Wrapper.m_UIActionsCallbackInterfaces.Remove(instance))
                    UnregisterCallbacks(instance);
            }

            /// <summary>
            /// Replaces all existing callback instances and previously registered input action callbacks associated with them with callbacks provided via <param cref="instance" />.
            /// </summary>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c>, calling this method will only unregister all existing callbacks but not register any new callbacks.
            /// </remarks>
            /// <seealso cref="UIActions.AddCallbacks(IUIActions)" />
            /// <seealso cref="UIActions.RemoveCallbacks(IUIActions)" />
            /// <seealso cref="UIActions.UnregisterCallbacks(IUIActions)" />
            public void SetCallbacks(IUIActions instance)
            {
                foreach (var item in m_Wrapper.m_UIActionsCallbackInterfaces)
                    UnregisterCallbacks(item);
                m_Wrapper.m_UIActionsCallbackInterfaces.Clear();
                AddCallbacks(instance);
            }
        }
        /// <summary>
        /// Provides a new <see cref="UIActions" /> instance referencing this action map.
        /// </summary>
        public UIActions @UI => new UIActions(this);

        // Common
        private readonly InputActionMap m_Common;
        private List<ICommonActions> m_CommonActionsCallbackInterfaces = new List<ICommonActions>();
        private readonly InputAction m_Common_Pause;
        /// <summary>
        /// Provides access to input actions defined in input action map "Common".
        /// </summary>
        public struct CommonActions
        {
            private @GameInput m_Wrapper;

            /// <summary>
            /// Construct a new instance of the input action map wrapper class.
            /// </summary>
            public CommonActions(@GameInput wrapper) { m_Wrapper = wrapper; }
            /// <summary>
            /// Provides access to the underlying input action "Common/Pause".
            /// </summary>
            public InputAction @Pause => m_Wrapper.m_Common_Pause;
            /// <summary>
            /// Provides access to the underlying input action map instance.
            /// </summary>
            public InputActionMap Get() { return m_Wrapper.m_Common; }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Enable()" />
            public void Enable() { Get().Enable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.Disable()" />
            public void Disable() { Get().Disable(); }
            /// <inheritdoc cref="UnityEngine.InputSystem.InputActionMap.enabled" />
            public bool enabled => Get().enabled;
            /// <summary>
            /// Implicitly converts an <see ref="CommonActions" /> to an <see ref="InputActionMap" /> instance.
            /// </summary>
            public static implicit operator InputActionMap(CommonActions set) { return set.Get(); }
            /// <summary>
            /// Adds <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <param name="instance">Callback instance.</param>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c> or <paramref name="instance"/> have already been added this method does nothing.
            /// </remarks>
            /// <seealso cref="CommonActions" />
            public void AddCallbacks(ICommonActions instance)
            {
                if (instance == null || m_Wrapper.m_CommonActionsCallbackInterfaces.Contains(instance)) return;
                m_Wrapper.m_CommonActionsCallbackInterfaces.Add(instance);
                @Pause.started += instance.OnPause;
                @Pause.performed += instance.OnPause;
                @Pause.canceled += instance.OnPause;
            }

            /// <summary>
            /// Removes <see cref="InputAction.started"/>, <see cref="InputAction.performed"/> and <see cref="InputAction.canceled"/> callbacks provided via <param cref="instance" /> on all input actions contained in this map.
            /// </summary>
            /// <remarks>
            /// Calling this method when <paramref name="instance" /> have not previously been registered has no side-effects.
            /// </remarks>
            /// <seealso cref="CommonActions" />
            private void UnregisterCallbacks(ICommonActions instance)
            {
                @Pause.started -= instance.OnPause;
                @Pause.performed -= instance.OnPause;
                @Pause.canceled -= instance.OnPause;
            }

            /// <summary>
            /// Unregisters <param cref="instance" /> and unregisters all input action callbacks via <see cref="CommonActions.UnregisterCallbacks(ICommonActions)" />.
            /// </summary>
            /// <seealso cref="CommonActions.UnregisterCallbacks(ICommonActions)" />
            public void RemoveCallbacks(ICommonActions instance)
            {
                if (m_Wrapper.m_CommonActionsCallbackInterfaces.Remove(instance))
                    UnregisterCallbacks(instance);
            }

            /// <summary>
            /// Replaces all existing callback instances and previously registered input action callbacks associated with them with callbacks provided via <param cref="instance" />.
            /// </summary>
            /// <remarks>
            /// If <paramref name="instance" /> is <c>null</c>, calling this method will only unregister all existing callbacks but not register any new callbacks.
            /// </remarks>
            /// <seealso cref="CommonActions.AddCallbacks(ICommonActions)" />
            /// <seealso cref="CommonActions.RemoveCallbacks(ICommonActions)" />
            /// <seealso cref="CommonActions.UnregisterCallbacks(ICommonActions)" />
            public void SetCallbacks(ICommonActions instance)
            {
                foreach (var item in m_Wrapper.m_CommonActionsCallbackInterfaces)
                    UnregisterCallbacks(item);
                m_Wrapper.m_CommonActionsCallbackInterfaces.Clear();
                AddCallbacks(instance);
            }
        }
        /// <summary>
        /// Provides a new <see cref="CommonActions" /> instance referencing this action map.
        /// </summary>
        public CommonActions @Common => new CommonActions(this);
        private int m_KeyboardMouseSchemeIndex = -1;
        /// <summary>
        /// Provides access to the input control scheme.
        /// </summary>
        /// <seealso cref="UnityEngine.InputSystem.InputControlScheme" />
        public InputControlScheme KeyboardMouseScheme
        {
            get
            {
                if (m_KeyboardMouseSchemeIndex == -1) m_KeyboardMouseSchemeIndex = asset.FindControlSchemeIndex("Keyboard&Mouse");
                return asset.controlSchemes[m_KeyboardMouseSchemeIndex];
            }
        }
        private int m_GamepadSchemeIndex = -1;
        /// <summary>
        /// Provides access to the input control scheme.
        /// </summary>
        /// <seealso cref="UnityEngine.InputSystem.InputControlScheme" />
        public InputControlScheme GamepadScheme
        {
            get
            {
                if (m_GamepadSchemeIndex == -1) m_GamepadSchemeIndex = asset.FindControlSchemeIndex("Gamepad");
                return asset.controlSchemes[m_GamepadSchemeIndex];
            }
        }
        private int m_TouchSchemeIndex = -1;
        /// <summary>
        /// Provides access to the input control scheme.
        /// </summary>
        /// <seealso cref="UnityEngine.InputSystem.InputControlScheme" />
        public InputControlScheme TouchScheme
        {
            get
            {
                if (m_TouchSchemeIndex == -1) m_TouchSchemeIndex = asset.FindControlSchemeIndex("Touch");
                return asset.controlSchemes[m_TouchSchemeIndex];
            }
        }
        private int m_JoystickSchemeIndex = -1;
        /// <summary>
        /// Provides access to the input control scheme.
        /// </summary>
        /// <seealso cref="UnityEngine.InputSystem.InputControlScheme" />
        public InputControlScheme JoystickScheme
        {
            get
            {
                if (m_JoystickSchemeIndex == -1) m_JoystickSchemeIndex = asset.FindControlSchemeIndex("Joystick");
                return asset.controlSchemes[m_JoystickSchemeIndex];
            }
        }
        private int m_XRSchemeIndex = -1;
        /// <summary>
        /// Provides access to the input control scheme.
        /// </summary>
        /// <seealso cref="UnityEngine.InputSystem.InputControlScheme" />
        public InputControlScheme XRScheme
        {
            get
            {
                if (m_XRSchemeIndex == -1) m_XRSchemeIndex = asset.FindControlSchemeIndex("XR");
                return asset.controlSchemes[m_XRSchemeIndex];
            }
        }
        /// <summary>
        /// Interface to implement callback methods for all input action callbacks associated with input actions defined by "Gameplay" which allows adding and removing callbacks.
        /// </summary>
        /// <seealso cref="GameplayActions.AddCallbacks(IGameplayActions)" />
        /// <seealso cref="GameplayActions.RemoveCallbacks(IGameplayActions)" />
        public interface IGameplayActions
        {
            /// <summary>
            /// Method invoked when associated input action "Move" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnMove(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Look" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnLook(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Attack" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnAttack(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Interact" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnInteract(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Crouch" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnCrouch(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Jump" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnJump(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Previous" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnPrevious(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Next" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnNext(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Dash" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnDash(InputAction.CallbackContext context);
        }
        /// <summary>
        /// Interface to implement callback methods for all input action callbacks associated with input actions defined by "UI" which allows adding and removing callbacks.
        /// </summary>
        /// <seealso cref="UIActions.AddCallbacks(IUIActions)" />
        /// <seealso cref="UIActions.RemoveCallbacks(IUIActions)" />
        public interface IUIActions
        {
            /// <summary>
            /// Method invoked when associated input action "Navigate" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnNavigate(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Submit" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnSubmit(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Cancel" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnCancel(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Point" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnPoint(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "Click" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnClick(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "RightClick" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnRightClick(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "MiddleClick" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnMiddleClick(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "ScrollWheel" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnScrollWheel(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "TrackedDevicePosition" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnTrackedDevicePosition(InputAction.CallbackContext context);
            /// <summary>
            /// Method invoked when associated input action "TrackedDeviceOrientation" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnTrackedDeviceOrientation(InputAction.CallbackContext context);
        }
        /// <summary>
        /// Interface to implement callback methods for all input action callbacks associated with input actions defined by "Common" which allows adding and removing callbacks.
        /// </summary>
        /// <seealso cref="CommonActions.AddCallbacks(ICommonActions)" />
        /// <seealso cref="CommonActions.RemoveCallbacks(ICommonActions)" />
        public interface ICommonActions
        {
            /// <summary>
            /// Method invoked when associated input action "Pause" is either <see cref="UnityEngine.InputSystem.InputAction.started" />, <see cref="UnityEngine.InputSystem.InputAction.performed" /> or <see cref="UnityEngine.InputSystem.InputAction.canceled" />.
            /// </summary>
            /// <seealso cref="UnityEngine.InputSystem.InputAction.started" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.performed" />
            /// <seealso cref="UnityEngine.InputSystem.InputAction.canceled" />
            void OnPause(InputAction.CallbackContext context);
        }
    }
}
```

*Fin del anexo de código. Documento actualizado a partir de los scripts actuales del proyecto.*