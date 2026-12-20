# Módulo 3: Movimiento 3D + Cámaras (1ª y 3ª persona)
## 0. Resumen
**Objetivo:** un personaje 3D construido con **componentes pequeños** (suelo, movimiento, salto, dash), configurable desde un ScriptableObject, más tres rigs de cámara con Cinemachine.

**Filosofía:** nada de un `PlayerController` gigante. Cada componente hace una sola cosa y todos comparten un "motor" que aplica el movimiento una sola vez por frame.

```
Input ──► Mover3D ──┐ (velocidad horizontal)
Input ──► Jumper ───┼──► Motor3D ──► CharacterController.Move()
Input ──► Dasher ───┘ (velocidad vertical / bloqueo)
          GroundCheck ◄── Motor3D (consulta el suelo cada frame)
```
## 1. Cómo está pensado el sistema

### 1.1 Tres capas

```
CAPA 1: INTENCIÓN          CAPA 2: MOTOR                   CAPA 3: MUNDO
(qué quiere hacer)         (cómo se aplica)                (colisiones y física)

Input                    Motor3D (CharacterController)        Collider / suelo
Jumper      ──────────►         o                 ───────►    paredes
Dasher       escriben    RigidbodyMotor3D (Rigidbody)         pendientes
Combate    velocidad  + gravedad + suelo                      otros cuerpos
otros...
```

```
Mover3D ┐
Jumper  ┼──dependen de──► IMotor3D ◄──implementan── Motor3D (CharacterController)
Dasher  ┤                                      └── RigidbodyMotor3D (Rigidbody)
Combate ┘
```

La idea central: **los sistemas de la capa 1 nunca mueven al personaje**. Solo le dicen al motor qué velocidad quieren. El motor es el **único** que toca el `CharacterController` o el `Rigidbody`.

### 1.2 Quién es dueño de qué dato

| Dato | Lo escribe | Lo lee | Notas |
| --- | --- | --- | --- |
| `PlanarVelocity` (X, Z) | `Mover3D`, `Dasher`, combate (knockback) | Motor, `Mover3D`, `Dasher` | Velocidad horizontal deseada, en m/s |
| `VerticalVelocity` (Y) | Motor (gravedad), `Jumper` (salto), combate | Motor, `Jumper` | Positiva = subiendo |
| `PlanarLocked` | Quien tenga un bloqueo activo | `Mover3D` | `Mover3D` se aparta mientras sea `true` |
| `IsGrounded`, `GroundNormal` | `GroundCheck` (vía el motor) | Todos | Solo se refresca una vez por ciclo del motor |
| `MovementConfig` | Tú, en el Inspector | Todos | **Solo lectura en ejecución** |

### 1.3 Qué pasa en cada frame (con CharacterController)

```
1. Input System dispara eventos (JumpPressed, DashPressed...)   ← antes de Update
2. Update de Mover3D, Jumper, Dasher: escriben PlanarVelocity / VerticalVelocity
3. Update de Motor3D:
     a) GroundCheck.Refresh()
     b) aplica gravedad (o pegado al suelo)
     c) proyecta la velocidad sobre la pendiente
     d) controller.Move(velocidad × dt)
4. LateUpdate: LookRotator gira el pivote de cámara
5. Cinemachine Brain coloca la cámara real
```

Con Rigidbody el paso 3 pasa a `FixedUpdate` (a otra frecuencia), y eso explica casi todas las diferencias de la sección 4.

### 1.4 Por qué `Update` y `FixedUpdate` no son lo mismo

- `Update` corre una vez por frame renderizado (60, 144 Hz... variable).
- `FixedUpdate` corre a intervalos fijos (por defecto 50 veces por segundo) y es donde la física avanza.

En el modelo con Rigidbody, `Mover3D`, `Jumper` y `Dasher` siguen corriendo en `Update` y **escriben velocidad deseada**; el motor la **consume** en `FixedUpdate`. Como escriben "acumulando" con `Time.deltaTime`, la aceleración total por segundo es la misma a cualquier tasa de frames.

---

## 2 Elementos Comunes `IMotor3d.cs`, `LookSet.cs` y `MovementConfig.cs`

### Interfaz `IMotor3D.cs`
**`IMotor3D.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public interface IMotor3D
    {
        bool IsGrounded { get; }
        Vector3 GroundNormal { get; }

        // Velocidad real observada (para animación, depuración, UI)
        Vector3 Velocity { get; }

        // Velocidad que DESEAN Mover3D, Dasher, combate...
        Vector3 PlanarVelocity { get; set; }    // X, Z (la Y se ignora)
        float VerticalVelocity { get; set; }    // positiva = subiendo

        // Bloqueo del movimiento horizontal por "dueño"
        bool PlanarLocked { get; }
        void AddPlanarLock(object owner);
        void RemovePlanarLock(object owner);
    }

    public static class Motor3DExtensions
    {
        // Empujón: suma velocidad horizontal y vertical
        public static void AddImpulse(this IMotor3D motor, Vector3 impulse)
        {
            motor.PlanarVelocity += new Vector3(impulse.x, 0f, impulse.z);
            motor.VerticalVelocity += impulse.y;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `interface` | Contrato: lista lo que un motor debe ofrecer, sin decir cómo |
| `static class` con `this IMotor3D motor` | **Método de extensión**: añade `motor.AddImpulse(...)` a cualquier `IMotor3D` sin repetir el código en cada motor |
| `object owner` | Cualquier objeto puede ser "dueño" de un bloqueo (normalmente `this`) |

### `LookSet.cs`

**`LockSet.cs`**: la lista de dueños de bloqueo, compartida por los dos motores.

Es un patrón para gestionar cuándo el personaje no debe responder al movimiento normal (por ejemplo, mientras realiza un dash, ejecuta un ataque o está aturdido).

**¿Cómo funciona?** En lugar de usar una variable booleana simple como `bool isLocked = true/false`, se utiliza un conjunto [`HashSet<object>`] donde cada sistema añade su firma (referencia) cuando quiere bloquear el movimiento, y la retira cuando termina.

**El problema que resuelve (por qué no usar un bool)**: Imagina la siguiente situación si usáramos solo un bool:

1. Realizas un Dash → activa `isLocked = true`.
2. Un enemigo te da un **Golpe/Aturdimiento** mientras haces el dash  → mantiene ``isLocked = true``.
3. El Dash termina a los  0.18s → el script del dash ejecuta ``isLocked = false``.

❌ Resultado: Recuperas el control del personaje inmediatamente, rompiendo el estado de aturdimiento antes de tiempo.

**La solución con lista de dueños (LockSet)**
Con una lista de dueños:

1. El Dasher añade su bloqueo: ``locks.Add(dasher)`` → Lista: ``[Dasher]``.
2. El Aturdimiento añade su bloqueo: ``locks.Add(stun)`` → Lista: ``[Dasher, Stun]``.
3. El Dash termina y retira su bloqueo: ``locks.Remove(dasher)`` → Lista: ``[Stun]``.

El personaje sigue bloqueado porque la lista no está vacía (``owners.Count > 0``). Solo cuando el aturdimiento termina y ejecuta ``locks.Remove(stun)``, la lista queda vacía (``[]``) y el personaje recupera el control.

```csharp
using System.Collections.Generic;

namespace Framework.Movement
{
    public class LockSet
    {
        readonly HashSet<object> owners = new();

        public bool Any => owners.Count > 0;

        public void Add(object owner) => owners.Add(owner);
        public void Remove(object owner) => owners.Remove(owner);
    }
}
```

**Por qué dueños y no un `bool`:** con un `bool`, si el dash termina mientras un golpe te tiene aturdido, el dash pone `PlanarLocked = false` y te libera antes de tiempo. Con dueños, el movimiento solo se libera cuando **todos** han quitado su bloqueo.

## 3 Sistema Movimiento 3D

### 3.1 Estructura

```
_Framework/Movement/
  Framework.Movement.asmdef     (refs: Framework.Core, Framework.Input; namespace: Framework.Movement)
  Common/
    MovementConfig.cs
  3D/
    GroundCheck.cs
    Motor3D.cs
    Mover3D.cs
    Jumper.cs
    Dasher.cs
    RigidbodyMover3D.cs         (versión alternativa con Rigidbody)
  2D/                           (módulo 4)

_Framework/CameraRig/
  Framework.CameraRig.asmdef    (refs: Core, Input, Unity.Cinemachine; namespace: Framework.CameraRig)
  LookRotator.cs
  CameraRigSwitcher.cs
  CursorStateSwitcher.cs
```

> Referencia: `Framework.Movement` solo usa `InputReader` (clase propia), así que **no** necesita `Unity.InputSystem`.
> **Error común:** `Vector3.sqrtMagnitude` no existe. Usa `Vector3.sqrMagnitude` (longitud al cuadrado). El método `sqrt()` es de `Mathf` si necesitas la raíz.

### 3.2 El ScriptableObject de configuración

**`Movement/Common/MovementConfig.cs`**
**Qué es:** todos los números del movimiento. Un asset por "tipo" de personaje (`PlayerMovement`, `EnemyBrute`, `Platformer2D`...).

**Cómo se usa:** se arrastra el mismo asset a cada componente del personaje.

**Se puede modificar:** cualquier valor, incluso en Play desde el Inspector para afinar (los cambios en Play se conservan en el editor).

**Cuidado:**

- **No cambies campos del asset por código en ejecución.** Es una sola copia compartida: afectaría a todos los que lo usen. Para un power-up temporal usa un modificador (sección 6.3).
- `gravity` es **negativa**. Si la pones positiva, el personaje flota hacia arriba.
- `jumpHeight` y `gravity` se combinan: `v = √(2·h·|g|)`. Subir la gravedad sin tocar la altura hace el salto más rápido y corto en el tiempo, no más bajo.

**Valores derivados útiles:**

| Quieres saber | Fórmula | Ejemplo (h = 1.5, g = -25) |
| --- | --- | --- |
| Velocidad inicial del salto | `√(2·h·\|g\|)` | 8.66 m/s |
| Tiempo hasta el punto más alto | `v / \|g\|` | 0.35 s |
| Tiempo total en el aire (mismo nivel) | `2 · v / \|g\|` | 0.69 s |
| Distancia horizontal de un salto | `moveSpeed × tiempo total` | 6 × 0.69 ≈ 4.2 m |
| Tiempo para alcanzar la velocidad máxima | `moveSpeed / acceleration` | 6 / 40 = 0.15 s |

```csharp
using UnityEngine;

namespace Framework.Movement
{
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "Framework/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        [Header("Desplazamiento")]
        public float moveSpeed = 6f;
        public float acceleration = 40f;     // unidades/s² al acelerar
        public float deceleration = 50f;      // unidades/s² al frenar
        public float rotationSpeed = 720f;    // grados/s (para girar el modelo)

        [Header("Salto")]
        public float jumpHeight = 1.5f;
        public float gravity = -25f;          // negativa
        public float coyoteTime = 0.12f;      // margen para saltar tras dejar el borde
        public float jumpBufferTime = 0.12f;  // margen si pulsas salto un poco antes de tocar suelo
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f; // salto variable al soltar

        [Header("Dash")]
        public float dashSpeed = 18f;
        public float dashDuration = 0.18f;
        public float dashCooldown = 0.8f;

        [Header("Suelo y pendientes")]
        public LayerMask groundMask = ~0;
        public float groundCheckRadius = 0.3f;
        public float groundCheckOffset = 0.1f; // cuánto por debajo de los pies se busca suelo
        public float maxSlopeAngle = 45f;
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[Header("...")]` | Pone un título en el Inspector para agrupar variables |
| `[Range(a, b)]` | Muestra un slider con límites en el Inspector |
| `LayerMask` | Selector de capas en el Inspector. `~0` significa "todas" |
| **Coyote time** | Perdonas al jugador: puede saltar unos milisegundos después de salir de un borde |
| **Jump buffer** | Si pulsa salto justo antes de aterrizar, el salto se ejecuta al tocar suelo |
| **Salto variable** | Si suelta el botón mientras sube, el salto se corta: más control de altura |

Crea el asset: *Create → Framework → Movement Config*, nómbralo `PlayerMovement`.

### 3.3 `GroundCheck`

**Cuidado:**

- El origen del Player debe estar **en los pies**.
- La capa del Player debe estar **excluida** de `groundMask`.
- El radio debe ser **menor** que el del collider del personaje (0.3 frente a 0.4), si no detecta paredes como suelo.
- Una pendiente demasiado inclinada deja `IsGrounded = false`, pero el personaje **no se desliza solo**: con `CharacterController` simplemente cae por gravedad sobre ella.

**Mejora:** dibujar el chequeo en la Scene para depurar.

**`Movement/3D/GroundCheck.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class GroundCheck : MonoBehaviour
    {
        [SerializeField] MovementConfig config;

        public bool IsGrounded { get; private set; }
        public Vector3 Normal { get; private set; } = Vector3.up;
        public float SlopeAngle { get; private set; }

        // Lo llama el Motor una vez por frame (orden determinista)
        public void Refresh()
        {
            float r = config.groundCheckRadius;
            Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
            float distance = 0.05f + config.groundCheckOffset;

            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit,
                    distance, config.groundMask, QueryTriggerInteraction.Ignore))
            {
                Normal = hit.normal;
                SlopeAngle = Vector3.Angle(Normal, Vector3.up);
                IsGrounded = SlopeAngle <= config.maxSlopeAngle;
            }
            else
            {
                Normal = Vector3.up;
                SlopeAngle = 0f;
                IsGrounded = false;
            }
        }

        void OnDrawGizmosSelected()
        {
            if (config == null) return;

            float r = config.groundCheckRadius;
            Vector3 start = transform.position + Vector3.up * (r + 0.05f);
            Vector3 end = start + Vector3.down * (0.05f + config.groundCheckOffset);

            Gizmos.color = IsGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(start, r);
            Gizmos.DrawWireSphere(end, r);
        }
    }
}
```

| Función | Qué hace |
| --- | --- |
| `Physics.SphereCast(origen, radio, dirección, out hit, distancia, máscara, trigger)` | Lanza una esfera como si fuera un rayo grueso. Más fiable que un rayo fino en bordes |
| `RaycastHit hit` | Datos del golpe: `hit.normal` (hacia dónde "mira" la superficie), `hit.point`, `hit.collider` |
| `Vector3.Angle(a, b)` | Ángulo en grados entre dos direcciones. Entre la normal y "arriba" da la inclinación de la pendiente |
| `QueryTriggerInteraction.Ignore` | Ignora colliders marcados como *Is Trigger* |

> **Importante:** el origen del Player (`transform.position`) debe estar **en los pies**. Y el Player debe estar en una capa propia (`Player`) que **excluyas** de `groundMask`, o la esfera podría detectar al propio personaje.

### 3.4 `Motor3D` (CharacterController)

**Qué hace:** es el único que mueve al personaje. Cada frame refresca el suelo, aplica la gravedad, ajusta la velocidad a la pendiente y llama a `controller.Move()`.

**Lee:** `PlanarVelocity`, `VerticalVelocity`, `MovementConfig`, `GroundCheck`. **Escribe:** `VerticalVelocity` (gravedad), la posición vía `Move`.

**Se puede modificar:**

- Gravedad variable: caída más rápida que la subida (multiplicar la gravedad cuando `VerticalVelocity < 0`).
- Velocidad terminal: `VerticalVelocity = Mathf.Max(VerticalVelocity, -maxFallSpeed)`.
- Plataformas móviles (sección 7).

**Cuidado:**

- No añadas otro `CapsuleCollider` al raíz: choca con el `CharacterController`.
- El `-2f` del suelo no es un número mágico cualquiera: mantiene un contacto leve con el suelo para que `IsGrounded` sea estable al bajar rampas.
- Si cambias `transform.position` a mano (teletransporte, cargar partida), tienes que **desactivar el `CharacterController` un instante**, o lo revierte.

**`Movement/3D/Motor3D.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    // Corre DESPUÉS de Mover3D, Jumper y Dasher: usa la intención más reciente
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(CharacterController))]
    public class Motor3D : MonoBehaviour, IMotor3D
    {
        [SerializeField] MovementConfig config;
        [SerializeField] GroundCheck ground;

        CharacterController controller;
        readonly LockSet locks = new();

        public Vector3 PlanarVelocity { get; set; } // horizontal (X, Z)
        public float VerticalVelocity { get; set; } // vertical (Y)

        public bool IsGrounded => ground.IsGrounded;
        public Vector3 GroundNormal => ground.Normal;
        public Vector3 Velocity => controller.velocity;

        public bool PlanarLocked => locks.Any;
        public void AddPlanarLock(object owner) => locks.Add(owner);
        public void RemovePlanarLock(object owner) => locks.Remove(owner);

        // Se ejecuta al añadir el componente en el editor: rellena la referencia solo
        void Reset() => ground = GetComponent<GroundCheck>();

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.slopeLimit = config.maxSlopeAngle;
        }

        void Update()
        {
            ground.Refresh();

            if (ground.IsGrounded && VerticalVelocity < 0f)
                VerticalVelocity = -2f;                       // pegado al suelo
            else
                VerticalVelocity += config.gravity * Time.deltaTime;

            Vector3 planar = new Vector3(PlanarVelocity.x, 0f, PlanarVelocity.z);
            if (ground.IsGrounded)
                planar = Vector3.ProjectOnPlane(planar, ground.Normal);

            Vector3 motion = planar + Vector3.up * VerticalVelocity;
            CollisionFlags flags = controller.Move(motion * Time.deltaTime);

            // Si chocamos con el techo subiendo, cancela la subida (hallazgo 3)
            if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0f)
                VerticalVelocity = 0f;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `[RequireComponent(typeof(X))]` | Unity añade `X` automáticamente y no deja quitarlo |
| `CharacterController` | Componente de Unity para mover personajes con colisiones sin usar física. Se mueve con `Move(desplazamiento)` |
| `controller.Move(v)` | Mueve el personaje esa distancia (por eso multiplicamos por `Time.deltaTime`: velocidad × tiempo = distancia) |
| `Vector3.ProjectOnPlane(v, normal)` | Aplana un vector sobre un plano. Si el plano es la pendiente, el movimiento sigue la pendiente y evita el efecto de "rebotar" al bajar |
| `-2f` en el suelo | Una pequeña velocidad hacia abajo mantiene el contacto con el suelo |

**Por qué un solo `Move()`:** si cada componente llamara a `controller.Move()`, harías varios movimientos por frame y los resultados chocarían.

### 3.5 Alternativa del Motor con Rigidbody

**Cuidado:**

- Necesita `CapsuleCollider` normal y **no** `CharacterController`.
- Usa `rb.useGravity = false` y aplica su propia gravedad, para que `jumpHeight` signifique metros reales.
- Un **Physic Material** con fricción 0 evita que se pegue a las paredes.

Para cuando necesitas **física real**. no uses `Motor3D` + `CharacterController` a la vez.

**`Movement/3D/RigidbodyMotor3D.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody))]
    public class RigidbodyMotor3D : MonoBehaviour, IMotor3D
    {
        [SerializeField] MovementConfig config;
        [SerializeField] GroundCheck ground;

        Rigidbody rb;
        readonly LockSet locks = new();
        Vector3 lastApplied;   // la velocidad que escribimos en el paso anterior

        public Vector3 PlanarVelocity { get; set; }
        public float VerticalVelocity { get; set; }

        public bool IsGrounded => ground.IsGrounded;
        public Vector3 GroundNormal => ground.Normal;
        public Vector3 Velocity => rb.linearVelocity;

        public bool PlanarLocked => locks.Any;
        public void AddPlanarLock(object owner) => locks.Add(owner);
        public void RemovePlanarLock(object owner) => locks.Remove(owner);

        void Reset() => ground = GetComponent<GroundCheck>();

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;                       // la gravedad la ponemos nosotros
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            ground.Refresh();

            // Techo: la subida que pedimos el paso anterior no se cumplió
            if (lastApplied.y > 0.5f && rb.linearVelocity.y < 0.1f)
                VerticalVelocity = Mathf.Min(VerticalVelocity, rb.linearVelocity.y);

            // Gravedad o pegado al suelo
            if (ground.IsGrounded && VerticalVelocity <= 0.01f)
                VerticalVelocity = -2f;
            else
                VerticalVelocity += config.gravity * dt;

            // Velocidad horizontal ajustada a la pendiente
            Vector3 planar = new Vector3(PlanarVelocity.x, 0f, PlanarVelocity.z);
            if (ground.IsGrounded)
                planar = Vector3.ProjectOnPlane(planar, ground.Normal);

            lastApplied = planar + Vector3.up * VerticalVelocity;
            rb.linearVelocity = lastApplied;
        }
    }
}
```

> **Fíjate en el nombre:** en Unity 6 `rb.velocity` se renombró a **`rb.linearVelocity`** (y `drag` a `linearDamping`). Si encuentras tutoriales viejos con `velocity`, tradúcelo.

**Configuración del Rigidbody:** *Freeze Rotation* X/Y/Z (lo hace el script), **Interpolate** activado, **Collision Detection: Continuous**. Dale al collider un **Physic Material** con fricción 0 para que no se pegue a las paredes.

**Diferencias importantes con el `Motor3D`:**

| Punto | Detalle |
| --- | --- |
| Frecuencia | Los componentes escriben en `Update` y el motor consume en `FixedUpdate`. No se pierde aceleración porque `Mover3D` acumula con `Time.deltaTime` |
| Techo | No hay `CollisionFlags`. Se compara la velocidad vertical pedida (`lastApplied.y`) con la real. Los umbrales (0.5 y 0.1) filtran la cima del salto |
| Gravedad | `useGravity = false` y la ponemos nosotros, así `jumpHeight` son metros reales |
| Fuerzas externas | **Se pisan** cada paso. Usa `motor.AddImpulse(...)`, no `rb.AddForce(...)` |
| Pared | La física frena el cuerpo, pero `PlanarVelocity` sigue "pidiendo" avanzar. No es un problema práctico: al soltar la tecla frena con `deceleration` |

**Configuración del Player con Rigidbody:**

```
Player                    ← capa "Player"
  Rigidbody               (Use Gravity: lo apaga el script; Interpolate; Continuous)
  CapsuleCollider         (Height 1.8, Radius 0.4, Center (0, 0.9, 0), con Physic Material fricción 0, Friction Combine = Minimum)
  GroundCheck, RigidbodyMotor3D, Mover3D, Jumper, Dasher
  ├─ Visual               (sin collider)
  ├─ CameraTarget
  └─ CameraPivot
```

### 3.5 `Mover3D`

**Qué hace:** convierte el input (`Move`) en una dirección del mundo relativa a la cámara, y acelera o frena suavemente hacia la velocidad objetivo. Además gira el modelo (`rotateTarget`) hacia donde se mueve.

**Lee:** `input.Move`, la cámara, `MovementConfig`. **Escribe:** `motor.PlanarVelocity`, y la rotación de `rotateTarget`. **Se aparta** mientras `motor.PlanarLocked` sea `true`.

**Se puede modificar:**

- Sprint: multiplicar `moveSpeed` (necesita una acción `Sprint` en el `InputReader`).
- Control en el aire menor: usar otra aceleración cuando `!motor.IsGrounded`.
- Movimiento sin cámara relativa (tanque, side-scroller 3D): cambiar `WorldDirection`.
- Modificadores de velocidad (sección 6.3).

**Cuidado:**

- En 1ª persona, `rotateTarget` debe estar vacío o apuntar a un `Visual` oculto.
- `Camera.main` es `null` si ninguna cámara tiene el tag `MainCamera`. Asigna `Camera Transform` o etiqueta la cámara.

**`Movement/3D/Mover3D.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Mover3D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Transform cameraTransform;  // opcional
        [SerializeField] Transform rotateTarget;     // modelo que gira (null = no gira)

        IMotor3D motor;
        MovementModifiers modifiers;   // opcional (sección 6.3)
        Transform cam;

        void Awake()
        {
            motor = GetComponent<IMotor3D>();
            modifiers = GetComponent<MovementModifiers>();   // puede ser null

            if (motor == null)
                Debug.LogError("Mover3D: no hay ningún IMotor3D (Motor3D o RigidbodyMotor3D) en este objeto.", this);
        }

        void Start()
        {
            // Resolvemos la cámara una sola vez
            cam = cameraTransform != null ? cameraTransform
                : Camera.main != null ? Camera.main.transform
                : null;

            if (cam == null)
                Debug.LogError("Mover3D: asigna 'Camera Transform' o etiqueta la cámara como MainCamera.", this);
        }

        void Update()
        {
            if (motor == null || cam == null || motor.PlanarLocked) return;

            Vector3 dir = WorldDirection(input.Move);
            float speed = config.moveSpeed * (modifiers != null ? modifiers.SpeedMultiplier : 1f);
            float rate = dir.sqrMagnitude > 0.01f ? config.acceleration : config.deceleration;

            motor.PlanarVelocity = Vector3.MoveTowards(
                motor.PlanarVelocity, dir * speed, rate * Time.deltaTime);

            if (rotateTarget != null && dir.sqrMagnitude > 0.01f)
            {
                rotateTarget.rotation = Quaternion.RotateTowards(
                    rotateTarget.rotation, Quaternion.LookRotation(dir),
                    config.rotationSpeed * Time.deltaTime);
            }
        }

        Vector3 WorldDirection(Vector2 move)
        {
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            return Vector3.ClampMagnitude(forward * move.y + right * move.x, 1f);
        }
    }
}
```

| Función | Qué hace |
| --- | --- |
| `Vector3.MoveTowards(a, b, paso)` | Acerca `a` a `b` como mucho `paso`. Con `paso = aceleración × dt` da aceleración y frenado suaves |
| `Quaternion.RotateTowards(a, b, gradosMax)` | Gira de `a` hacia `b` con un máximo de grados por llamada |
| `Vector3.ClampMagnitude(v, max)` | Limita la longitud del vector. Evita ir más rápido en diagonal |
| `cam.forward / cam.right` | Hacia dónde apunta la cámara (adelante y derecha) |
| `Camera.main` | Busca la cámara con tag `MainCamera`. Puede ser `null`; para una integración robusta, asigna `Camera Transform` o comprueba que la cámara tenga ese tag |

### 3.6 `Jumper` (coyote time + jump buffer + salto variable)

**Qué hace:** decide **cuándo** saltar (coyote + buffer) y **con qué velocidad**, y recorta el salto si sueltas el botón.

**Lee:** eventos `JumpPressed` / `JumpReleased`, `motor.IsGrounded`, `motor.VerticalVelocity`, `MovementConfig`. **Escribe:** `motor.VerticalVelocity`.

**Cómo funciona en detalle:**

```
JumpPressed  ──► bufferTimer = jumpBufferTime        (la intención "quiero saltar" dura 0.12 s)
En suelo      ──► coyoteTimer = coyoteTime            (la capacidad "puedo saltar" dura 0.12 s tras dejar el suelo)
Cada frame: ambos timers bajan. Si los dos son > 0  ──► Jump() y ambos a 0
JumpReleased ──► si va subiendo: VerticalVelocity *= jumpCutMultiplier
```

**Se puede modificar:**

- Doble salto o salto en pared: contador de saltos extra (sección 7).
- Salto más alto si corres: multiplicar `jumpHeight` por la velocidad actual.
- Sonidos y partículas: publicar un evento `PlayerJumped` en `Jump()`.

**Cuidado:**

- No lo uses con un motor que no escriba `VerticalVelocity` de vuelta (ver sección 5).
- La condición `VerticalVelocity <= 0.01f` para recargar coyote es lo que evita el doble salto: no la quites.

**`Movement/3D/Jumper.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Jumper : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        IMotor3D motor;

        void Awake() => motor = GetComponent<IMotor3D>();
        float coyoteTimer;
        float bufferTimer;

        void OnEnable()
        {
            input.JumpPressed += OnJumpPressed;
            input.JumpReleased += OnJumpReleased;
        }

        void OnDisable()
        {
            input.JumpPressed -= OnJumpPressed;
            input.JumpReleased -= OnJumpReleased;
        }

        void OnJumpPressed() => bufferTimer = config.jumpBufferTime;

        void OnJumpReleased()
        {
            // Si suelta mientras sube, recortamos el salto
            if (motor.VerticalVelocity > 0f)
                motor.VerticalVelocity *= config.jumpCutMultiplier;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Solo recargamos coyote si está en suelo Y no está subiendo
            if (motor.IsGrounded && motor.VerticalVelocity <= 0.01f)
                coyoteTimer = config.coyoteTime;
            else
                coyoteTimer -= dt;

            bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f)
                Jump();
        }

        void Jump()
        {
            // v = raíz(2 · altura · gravedad)
            motor.VerticalVelocity = Mathf.Sqrt(2f * config.jumpHeight * -config.gravity);
            bufferTimer = 0f;
            coyoteTimer = 0f;
        }
    }
}
```

**La fórmula del salto:** para llegar a una altura `h` con gravedad `g`, la velocidad inicial es `v = √(2·h·|g|)`. Así defines el salto en **metros** (jumpHeight) y no en valores mágicos.

**Cómo funcionan los dos timers:** ambos son contadores que bajan con el tiempo. Se salta cuando **los dos** son positivos: "se pulsó salto hace poco" **y** "estuvo en suelo hace poco".

| Función | Qué hace |
| --- | --- |
| `Mathf.Sqrt(x)` | Raíz cuadrada |
| `-config.gravity` | La gravedad es negativa; el signo menos la vuelve positiva para la raíz |

### 3.7 `Dasher`

**Qué hace:** impulso horizontal corto con duración y enfriamiento.

**Lee:** `DashPressed`, `motor.PlanarVelocity`, `MovementConfig`. **Escribe:** `motor.PlanarVelocity` mientras dura, y activa el bloqueo del motor.

**Se puede modificar:**

- Dash en el aire o solo en suelo (comprobar `motor.IsGrounded`).
- Número de cargas de dash en vez de un solo cooldown.
- Invulnerabilidad durante el dash (publicar un evento o exponer `IsDashing`).
- Cancelarlo al aturdirse (método `Cancel()`, sección 5.6).

**Cuidado:**

- Mientras dura, la gravedad **sigue actuando**. Si quieres un dash plano en el aire, pon `VerticalVelocity = 0` durante el dash.
- Dos sistemas que bloquean con un `bool` se pisan: usa los bloqueos por dueño de la sección 5.2.

**`Movement/3D/Dasher.cs`**

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.Movement
{
    public class Dasher : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Transform facing;            // modelo (Visual). Si es null usa este transform
        [SerializeField] bool flatInAir = false;      // true = el dash no cae durante su duración

        IMotor3D motor;
        float dashTimer;
        float cooldownTimer;
        Vector3 dashDirection;

        public bool IsDashing => dashTimer > 0f;

        void Awake() => motor = GetComponent<IMotor3D>();

        void OnEnable()  => input.DashPressed += TryDash;

        void OnDisable()
        {
            input.DashPressed -= TryDash;
            Cancel();   // si se desactiva a mitad, no deja el bloqueo puesto
        }

        void TryDash()
        {
            if (IsDashing || cooldownTimer > 0f) return;

            Vector3 planar = motor.PlanarVelocity;
            Transform look = facing != null ? facing : transform;

            dashDirection = planar.sqrMagnitude > 0.01f
                ? planar.normalized
                : new Vector3(look.forward.x, 0f, look.forward.z).normalized;

            dashTimer = config.dashDuration;
            cooldownTimer = config.dashCooldown;
            motor.AddPlanarLock(this);
        }

        void Update()
        {
            cooldownTimer -= Time.deltaTime;
            if (!IsDashing) return;

            dashTimer -= Time.deltaTime;
            motor.PlanarVelocity = dashDirection * config.dashSpeed;
            if (flatInAir) motor.VerticalVelocity = 0f;

            if (dashTimer <= 0f)
            {
                Cancel();
                motor.PlanarVelocity = dashDirection * config.moveSpeed;
            }
        }

        // Cortar el dash: la llama el propio dash al terminar, o el combate al recibir un golpe
        public void Cancel()
        {
            dashTimer = 0f;
            motor?.RemovePlanarLock(this);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `cond ? a : b` | Operador ternario: si `cond` es verdadera da `a`, si no `b` |
| `normalized` | El mismo vector con longitud 1: solo la dirección |
| `AddPlanarLock(this)` / `RemovePlanarLock(this)` | Bloqueo por dueño |
| `facing` | En 3ª persona el raíz no rota; la dirección de mirada es la del `Visual` |
| `Cancel()` público | Un sistema de combate puede interrumpir el dash al aturdir |
| `OnDisable` llama a `Cancel()` | Si el componente se desactiva a mitad, el personaje no queda bloqueado para siempre |
| `motor?.RemovePlanarLock(this)` | `?.` evita error si el motor no existe |

### 3.8 `CharacterPusher` Empujar cajas con `CharacterController`

Muchas veces se elige Rigidbody solo para poder empujar cajas. Con `CharacterController` se puede lograr con un componente pequeño:

```csharp
using UnityEngine;

namespace Framework.Movement
{
    // Ponlo en el mismo GameObject que el CharacterController
    public class CharacterPusher : MonoBehaviour
    {
        [SerializeField] float pushSpeed = 2f;

        // Unity llama a este método cuando el CharacterController choca con algo al moverse
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody;
            if (body == null || body.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return;   // no empujes lo que tienes debajo

            Vector3 direction = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            body.linearVelocity = direction * pushSpeed;
        }
    }
}
```

| Elemento | Qué es |
| --- | --- |
| `OnControllerColliderHit(ControllerColliderHit hit)` | Mensaje de Unity que se envía a los scripts del objeto con `CharacterController` cuando choca |
| `hit.collider.attachedRigidbody` | El Rigidbody al que pertenece lo que golpeaste (o `null` si es estático) |
| `hit.moveDirection` | Dirección en la que te movías al chocar |
| `body.isKinematic` | Si es `true`, la física no lo mueve; no se empuja |

Con esto, un Player con `CharacterController` empuja cajas y conserva el control preciso. **Para una jam, esta combinación cubre la mayoría de casos.**



### 3.9 `MovementModifiers` (opcional, lo usa `Mover3D`)

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Movement
{
    public class MovementModifiers : MonoBehaviour
    {
        readonly Dictionary<object, float> speed = new();

        public float SpeedMultiplier
        {
            get
            {
                float total = 1f;
                foreach (float m in speed.Values) total *= m;
                return total;
            }
        }

        public void SetSpeed(object source, float multiplier) => speed[source] = multiplier;
        public void ClearSpeed(object source) => speed.Remove(source);
    }
}
```

Cada fuente (una poción, un hechizo de ralentización, un pantano) pone su propio multiplicador con **su propio dueño**, y lo quita sin afectar a las demás. Es la misma idea que los bloqueos: **estado por dueño**.

## 4 Cámaras con Cinemachine

**Cómo funciona Cinemachine:** en la cámara real (`Main Camera`) pones un componente **CinemachineBrain**. Después creas varias **CinemachineCamera** (cámaras virtuales, no renderizan nada). El Brain mueve la cámara real a la virtual con **mayor prioridad**, con una transición suave entre ellas.

**Paso previo:** en `Main Camera` → *Add Component → CinemachineBrain*.

| Componente | Qué hace | Se puede modificar |
| --- | --- | --- |
| `LookRotator` | Gira un pivote con el input de mirar. La cámara virtual sigue al pivote | Invertir Y (`pitch + look.y`), sensibilidad desde un SO de ajustes, suavizado, límites de pitch por situación |
| `CameraRigSwitcher` | Cambia la prioridad de las cámaras virtuales | Añadir cámaras (apuntar, cinemática), transiciones personalizadas con el Brain |
| `CursorStateSwitcher` | Bloquea o libera el cursor según `GameplayInputChanged` | Nada habitual |

**Idea clave:** el `LookRotator` no mueve la cámara, mueve un **objeto**; Cinemachine decide cómo seguirlo. Para efectos (zoom al correr, sacudida al golpear), actúa sobre la cámara virtual (Lens y Noise), no sobre el pivote.

Tercera persona: Yaw Target = CameraTarget, Pitch Target = CameraTarget (el mismo objeto).
Primera persona: Yaw Target = Player, Pitch Target = CameraPivot.

### Los componentes propios del módulo

**`CameraRig/LookRotator.cs`**: lee el `Look` del `InputReader` y gira objetos (yaw = horizontal, pitch = vertical). La cámara virtual simplemente **sigue** a esos objetos.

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

| Función | Qué hace |
| --- | --- |
| `Quaternion.Euler(x, y, z)` | Crea una rotación a partir de ángulos en grados |
| `Mathf.Clamp(v, min, max)` | Limita un valor a un rango. Evita dar la vuelta de campana con la cámara |
| `Mathf.DeltaAngle(a, b)` | Diferencia entre dos ángulos en el rango -180..180. Convierte 350° en -10° |
| `eulerAngles` / `localRotation` | Rotación del objeto en grados / relativa a su padre |
| `LateUpdate` | Corre después de todos los `Update`. Ideal para cámaras, para mover después del personaje |

**`CameraRig/CursorStateSwitcher.cs`**: bloquea el cursor durante el juego y lo libera en menús, pausa y diálogos.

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

Observa la ventaja del evento `GameplayInputChanged`: el cursor se libera **automáticamente** cuando el `GameFlow` pausa, o cuando el diálogo desactiva el gameplay, sin que este script conozca ni a uno ni a otro.

**`CameraRig/CameraRigSwitcher.cs`**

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

| Concepto | Explicación |
| --- | --- |
| `using Unity.Cinemachine;` | Namespace de Cinemachine 3 (en la versión 2 era `Cinemachine`) |
| `CinemachineCamera` | La cámara virtual (en Cinemachine 2 se llamaba `CinemachineVirtualCamera`) |
| `Priority` | El Brain activa la cámara virtual con mayor prioridad |
| `PrioritySettings` | Struct con `Enabled` (usar o no la prioridad) y `Value` (el número) |
| `const` | Constante: un valor fijo con nombre |
| `static void` | Método que no usa datos de la instancia |
| `enum` | Lista de opciones con nombre. Se ve como un desplegable en el Inspector |

### Rig 1: Primera persona

1. Crea una CinemachineCamera (*GameObject → Cinemachine → Cinemachine Camera*, o un objeto vacío + *Add Component → CinemachineCamera*). Llámala `CM_FirstPerson`.
2. **Tracking Target:** `CameraPivot` (el hijo del Player a la altura de la cabeza).
3. **Position Control:** `Hard Lock To Target`. **Rotation Control:** `Rotate With Follow Target`.
4. Lens: Field of View 70 a 80.
5. En el Player añade `LookRotator`: **Input**: el `InputReader`. **Yaw Target**: el **Player**. **Pitch Target**: `CameraPivot`.
6. En `Mover3D` deja **Rotate Target** vacío o apuntando al `Visual` (que estará oculto).

### Rig 2: Tercera persona con colisión

1. Otra CinemachineCamera: `CM_ThirdPerson`.
2. **Tracking Target:** `CameraTarget`.
3. **Position Control:** `Third Person Follow`. Ajusta **Camera Distance** (\~4), **Shoulder Offset** (\~0.5, -0.4, 0).
4. **Colisión:** en el mismo componente, **Camera Collision Filter** = todas las capas menos `Player`, **Camera Radius** ≈ 0.2. La cámara se acerca sola si hay una pared detrás.
5. **Rotation Control:** `Rotate With Follow Target`.
6. Añade otro `LookRotator` (puede ser en el mismo Player): **Yaw Target** = `CameraTarget` y **Pitch Target** = `CameraTarget` (**el mismo objeto**).
7. En `Mover3D`: **Rotate Target** = `Visual`.

### Rig 3: 2D con look-ahead (se usa en el módulo 4)

1. `CM_Follow2D`, **Tracking Target:** el Player 2D.
2. **Position Control:** `Position Composer`. Activa **Lookahead** (Time \~0.3, Smoothing \~10) y sube un poco el **Damping**.
3. **Rotation Control:** `None`.
4. En la `Main Camera` pon **Projection: Orthographic**.
5. Para limitar el mapa: añade la extensión **Cinemachine Confiner 2D** y arrastra un `PolygonCollider2D` (con *Is Trigger*) como **Bounding Shape 2D**.

> Los nombres exactos del Inspector pueden variar levemente entre versiones 3.x de Cinemachine. Si no encuentras una opción, busca el componente por su nombre en el menú **Add Component** (`CinemachineThirdPersonFollow`, `CinemachinePositionComposer`).

## 5. CharacterController o Rigidbody: cuándo usar cada uno

### 5.1 La diferencia en una frase

- **CharacterController (sistema "no-Rigidbody"):** tú decides **cuánto se desplaza** el personaje cada frame (`Move`). Unity solo evita que atraviese cosas y lo desliza por las paredes. No hay física: nada lo empuja, no tiene masa.
- **Rigidbody:** tú le das una **velocidad** y el motor de física decide el resto: contactos, fricción, choques con otros cuerpos.

### 5.2 Cuándo usar CharacterController (con ejemplos)

| Situación | Ejemplo | Por qué encaja |
| --- | --- | --- |
| Plataformas 3D de control preciso | Estilo Mario 3D, Crash Bandicoot, Ratchet & Clank | El personaje hace **exactamente** lo que dice el código. Saltos reproducibles, nada rebota por sorpresa |
| Aventura o acción en 3ª persona | Estilo Zelda, Uncharted, un hack and slash | Rampas y escaleras funcionan solas (`slopeLimit`, `stepOffset`); el combate necesita un cuerpo que no salga volando por un choque |
| FPS y arena shooters | Estilo Doom Eternal, Quake, un shooter de pasillos | Movimiento determinista y escaleras limpias. Los objetos del escenario no deben empujar al jugador |
| Sigilo y exploración | Un stealth, un walking simulator, un juego de terror | Caminar por interiores sin atascos ni deslizamientos |
| Muchos NPC con movimiento simple | Enemigos, aldeanos, multitudes | Más barato y más estable que decenas de Rigidbodies |
| Game jam | Casi cualquier idea | Menos cosas que afinar: no hay fricción, rebotes ni *tunneling* que depurar |

**Regla práctica:** si tu juego se resuelve con "el personaje va donde le digo", usa `CharacterController`.

### 5.3 Cuándo usar Rigidbody (con ejemplos)

| Situación | Ejemplo | Por qué encaja |
| --- | --- | --- |
| El personaje y los objetos se afectan **en los dos sentidos** | Un juego de puzles de física donde empujas cajas pesadas y la masa importa; estilo Human Fall Flat | La colisión con otros Rigidbodies es automática |
| Fuerzas externas como parte del diseño | Viento, explosiones, rocket jump, catapultas, cintas transportadoras | `AddForce` y `AddExplosionForce` funcionan sin código extra |
| Cambiar entre control y física total | Un personaje que se convierte en **ragdoll** al morir o al ser golpeado | El Rigidbody es el estado natural del ragdoll |
| Superficies con deslizamiento | Hielo, barro, pendientes resbaladizas | La fricción de los **Physic Materials** hace el trabajo (si **no** pisas la velocidad cada frame) |
| Vehículos y personajes que se montan en ellos | Subir a un coche o una vagoneta física | Comparte el mismo sistema de física |
| Interacción con articulaciones (Joints) | Arrastrar un objeto con una cuerda, un gancho | Los joints requieren Rigidbody |

**Regla práctica:** si el diseño pide que **el mundo empuje al jugador** o que **el jugador empuje al mundo con masa real**, usa Rigidbody.

### 5.4 Diferencias de implementación (tabla completa)

| Aspecto | CharacterController (`Motor3D`) | Rigidbody (`RigidbodyMotor3D`) |
| --- | --- | --- |
| Qué se le ordena | Un **desplazamiento**: `controller.Move(v · dt)` | Una **velocidad**: `rb.linearVelocity = v` |
| Dónde corre | `Update` (a la tasa de frames) | `FixedUpdate` (paso fijo, 50 Hz por defecto) |
| Quién resuelve colisiones | El propio controlador al moverse (desliza) | El solver de física (contactos, fricción, rebote) |
| Collider | El `CharacterController` **es** el collider | `CapsuleCollider` normal + Physic Material de fricción 0 |
| Gravedad | Manual en el motor | Manual (`useGravity = false`) para que `jumpHeight` sea exacto |
| Escaleras | `stepOffset` (gratis) | No existen: hay que usar rampas invisibles o código |
| Pendientes | `slopeLimit` + proyección de velocidad | Proyección de velocidad; sin ella el personaje "rebota" al bajar |
| Techo | Se detecta con `CollisionFlags.Above` | Se detecta comparando la velocidad real con la pedida |
| Empujar objetos | Manual (`CharacterPusher`) | Automático por colisión (ver nota) |
| Ser empujado por la física | No | Solo si no pisas la velocidad (ver nota) |
| Plataformas móviles | Manual (sección 7) | Manual (sección 7) |
| Suavizado visual | No necesita (mueve el transform) | **Interpolate** obligatorio, o se ve a tirones |
| Predecibilidad | Alta | Menor (depende del solver) |
| Coste | Bajo | Medio |
| Riesgos típicos | Teletransportar sin desactivar el controlador; olvidar el techo | *Tunneling* a alta velocidad, atascarse en esquinas, deslizarse en rampas |

**Nota sobre "ser empujado" con Rigidbody:** el `RigidbodyMotor3D` de este documento escribe la velocidad **completa** cada paso (modelo "autoritativo"). Eso da un control tan preciso como el del `CharacterController`, pero significa que una caja que te choca **no te desplaza** (el motor sobreescribe la velocidad) y que `rb.AddForce(...)` desde otro script **se pierde**. Para empujones usa `motor.AddImpulse(...)` (sección 5.2). Si algún día necesitas que la física te mueva de verdad, hay que pasar a un modelo que sume las fuerzas externas en vez de pisarlas.

### 5.5 Guía rápida de decisión

```
¿Necesitas que objetos pesados empujen al jugador, o ragdoll, o joints?
   ├─ Sí ──► Rigidbody
   └─ No
        ¿Necesitas escaleras limpias y control exacto?
           ├─ Sí ──► CharacterController  (+ CharacterPusher si empujas cajas)
           └─ No / no sé ──► CharacterController (por defecto en jams)
```

**Lo importante:** con la arquitectura de la sección 5 **la decisión deja de ser definitiva**. `Mover3D`, `Jumper`, `Dasher` y el combate funcionan con ambos motores; cambiarte supone cambiar un componente y no reescribir el personaje.

---


## 6. Sistemas futuros sobre el motor (combate y más)

### 6.1 El principio

> **Un sistema nuevo no mueve al personaje. Le pide al motor.**

Para cualquier sistema (golpes, empujones, aturdimiento, hechizos, trampas), las únicas operaciones válidas son:

| Quiero... | Uso |
| --- | --- |
| Que el personaje se desplace con cierta velocidad | Escribir `motor.PlanarVelocity` (y bloquear a `Mover3D` si hace falta) |
| Lanzarlo hacia arriba | Escribir `motor.VerticalVelocity` |
| Darle un empujón | `motor.AddImpulse(vector)` |
| Impedir que el jugador lo controle un rato | `motor.AddPlanarLock(this)` y luego `RemovePlanarLock(this)` |
| Hacerlo más lento o más rápido | `MovementModifiers.SetSpeed(this, multiplicador)` |
| Saber cómo se está moviendo | `motor.Velocity`, `motor.IsGrounded` |

Lo que **no** se hace: llamar a `controller.Move()`, escribir `rb.linearVelocity` o `rb.AddForce()` desde un sistema de combate. Así tu combate funciona igual con cualquier motor.

### 6.2 Knockback (empujón al recibir un golpe)

La interfaz va en Core, para que armas, trampas y explosiones puedan empujar sin conocer al jugador (igual que `IDamageable`).

**`Core/IKnockbackable.cs`**

```csharp
using UnityEngine;

namespace Framework.Core
{
    public interface IKnockbackable
    {
        void Knockback(Vector3 direction, float force);
    }
}
```

**`Movement/3D/KnockbackReceiver.cs`**

```csharp
using Framework.Core;
using UnityEngine;

namespace Framework.Movement
{
    public class KnockbackReceiver : MonoBehaviour, IKnockbackable
    {
        [SerializeField] float stunTime = 0.25f;     // cuánto tiempo pierde el control
        [SerializeField] float upwardSpeed = 3f;     // pequeño salto al ser golpeado
        [SerializeField] float friction = 20f;       // cuánto frena el empujón (m/s²)

        IMotor3D motor;
        float timer;

        void Awake() => motor = GetComponent<IMotor3D>();

        void OnDisable()
        {
            timer = 0f;
            motor?.RemovePlanarLock(this);
        }

        public void Knockback(Vector3 direction, float force)
        {
            Vector3 flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude < 0.0001f) return;
            flat.Normalize();

            // Un dash en curso pisaría el empujón: se cancela
            if (TryGetComponent(out Dasher dasher)) dasher.Cancel();

            motor.PlanarVelocity = flat * force;
            motor.VerticalVelocity = upwardSpeed;

            if (timer <= 0f) motor.AddPlanarLock(this);   // solo un bloqueo, aunque lo golpeen varias veces
            timer = stunTime;
        }

        void Update()
        {
            if (timer <= 0f) return;

            timer -= Time.deltaTime;
            // Mientras está bloqueado, Mover3D no frena: lo frenamos aquí
            motor.PlanarVelocity = Vector3.MoveTowards(
                motor.PlanarVelocity, Vector3.zero, friction * Time.deltaTime);

            if (timer <= 0f) motor.RemovePlanarLock(this);
        }
    }
}
```

**Cómo lo usaría un arma** (en `_Game/Combat/`):

```csharp
void OnTriggerEnter(Collider other)
{
    if (other.TryGetComponent(out IDamageable damageable))
        damageable.TakeDamage(10);

    if (other.TryGetComponent(out IKnockbackable knockable))
        knockable.Knockback(other.transform.position - transform.position, 8f);
}
```

El arma no sabe si el objetivo tiene `CharacterController` o `Rigidbody`. Le basta con `IKnockbackable`.

### 6.3 Modificadores de velocidad

`MovementModifiers` (sección 5.7) sirve para efectos temporales **sin tocar el `MovementConfig`** (que es compartido y no debe modificarse en ejecución):

```csharp
// Poción de velocidad durante 5 segundos
IEnumerator SpeedBoost(MovementModifiers mods)
{
    mods.SetSpeed(this, 1.5f);
    yield return new WaitForSeconds(5f);
    mods.ClearSpeed(this);
}
```

Dos fuentes a la vez (poción ×1.5 y pantano ×0.5) se combinan multiplicando (×0.75). Al quitarse una, la otra sigue.

### 6.4 Un ataque que bloquea el movimiento

```csharp
using System.Collections;
using Framework.Movement;
using UnityEngine;

public class MeleeAttack : MonoBehaviour
{
    [SerializeField] float duration = 0.4f;

    IMotor3D motor;
    Coroutine routine;

    void Awake() => motor = GetComponent<IMotor3D>();

    public void Attack()
    {
        if (routine != null) return;    // ya está atacando
        routine = StartCoroutine(AttackRoutine());
    }

    IEnumerator AttackRoutine()
    {
        motor.AddPlanarLock(this);
        motor.PlanarVelocity = Vector3.zero;

        // aquí: animación, activar el hitbox...
        yield return new WaitForSeconds(duration);

        motor.RemovePlanarLock(this);
        routine = null;
    }

    // Si el componente se desactiva a mitad del ataque, no dejes el personaje bloqueado
    void OnDisable()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        motor?.RemovePlanarLock(this);
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `IEnumerator` + `yield return new WaitForSeconds(s)` | Corrutina: se "pausa" `s` segundos de juego (se congela con `timeScale = 0`) y continúa |
| `Coroutine routine` | Guarda la corrutina en curso para saber si ya está atacando y poder pararla |
| `OnDisable` | **Regla del módulo:** todo componente que ponga un bloqueo o un modificador debe quitarlo si se desactiva a mitad |

**Variante "moverse lento mientras atacas":** en vez de un bloqueo, `modifiers.SetSpeed(this, 0.3f)` al empezar y `ClearSpeed(this)` al terminar.

### 6.5 Con la máquina de estados (Locomoción, Ataque, Aturdido, Muerto)

Cuando haya varios estados de combate, una `StateMachine` evita los `if` entre habilidades. Un estado que bloquea el movimiento:

```csharp
using Framework.Movement;
using Framework.States;

public class StunnedState : IState
{
    readonly IMotor3D motor;

    public StunnedState(IMotor3D motor) => this.motor = motor;

    public void Enter() => motor.AddPlanarLock(this);
    public void Tick(float deltaTime) { }
    public void Exit() => motor.RemovePlanarLock(this);
}
```

**Dónde va este archivo:** en `_Game/` (o `_Game/Combat/`). Necesita ver `Movement` y `StateMachine`, que **no se ven entre sí**; `_Game` sí puede ver los dos. Es el ejemplo de por qué `_Game` es "la capa que junta las piezas".

### 6.6 Alimentar animaciones

`motor.Velocity` es la velocidad **real** observada. Útil para el Animator:

```csharp
using Framework.Movement;
using UnityEngine;

public class PlayerAnimatorBridge : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] MovementConfig config;

    IMotor3D motor;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");

    void Awake() => motor = GetComponent<IMotor3D>();

    void Update()
    {
        Vector3 v = motor.Velocity;
        float planarSpeed = new Vector3(v.x, 0f, v.z).magnitude;

        animator.SetFloat(SpeedHash, planarSpeed / config.moveSpeed);   // 0 a 1
        animator.SetBool(GroundedHash, motor.IsGrounded);
    }
}
```

`Animator.StringToHash("Speed")` convierte el nombre del parámetro en un número una vez (más rápido que usar el texto cada frame).

### 6.7 Plantilla para diseñar un sistema nuevo

Antes de escribir un sistema (dash, ataque, trampa, escalada), responde:

| Pregunta | Si la respuesta es... |
| --- | --- |
| ¿Qué **lee** del motor? | Solo `IMotor3D`: bien |
| ¿Qué **escribe**? | `PlanarVelocity`, `VerticalVelocity`, bloqueos, modificadores: bien. Cualquier otra cosa: revisa |
| ¿Quién es el **dueño** de cada bloqueo o modificador? | `this`. Nunca un `bool` compartido |
| ¿Qué pasa si el componente se **desactiva a mitad**? | Debe limpiar en `OnDisable` |
| ¿Qué pasa si **otro sistema** actúa a la vez (dash + golpe)? | Define quién cancela a quién (método `Cancel()`) |
| ¿Necesita `Update` o `FixedUpdate`? | `Update` casi siempre: el motor ya se encarga de la frecuencia |

---

## 7. Ampliaciones: qué tocar para cada una

| Ampliación | Qué tocar | Idea | Cuidado |
| --- | --- | --- | --- |
| **Sprint** | `InputReader` (acción `Sprint`), `Mover3D` | Multiplicar `speed` mientras se mantiene el botón. O mejor: `MovementModifiers` | La acción nueva exige método `OnSprint` en `InputReader` |
| **Control en el aire** | `Mover3D` | Usar otra `acceleration` si `!motor.IsGrounded` | Poca aceleración en aire da saltos "pesados" |
| **Velocidad terminal / caída rápida** | Ambos motores | `VerticalVelocity = Mathf.Max(VerticalVelocity, -maxFall)`; gravedad ×1.5 al caer (`VerticalVelocity < 0`) | Hacerlo en **los dos** motores, o se comportarán distinto |
| **Doble salto** | `Jumper` | Contador `jumpsLeft` (ver abajo) | Decidir si el salto en el aire consume el buffer |
| **Salto en pared** | `Jumper` + chequeo de pared | `Physics.Raycast` lateral; al saltar, `PlanarVelocity` alejándose de la pared | Evitar escalar infinitamente: limita con un timer |
| **Agacharse** | Motor (altura del collider) + `Mover3D` | Reducir `controller.height`/`CapsuleCollider.height` y la velocidad | Antes de levantarse, comprobar que hay espacio arriba (`Physics.CheckSphere`) |
| **Plataformas móviles** | `GroundCheck`, ambos motores | Ver abajo | Aproximación: el personaje hereda la velocidad de la plataforma |
| **Escaleras de mano / escalar** | Un estado nuevo (con `StateMachine`) | Estado `Climbing`: bloquea el movimiento y mueve verticalmente | Desactivar la gravedad del motor mientras escala |
| **Nadar** | Un estado + volumen de agua | Gravedad reducida, otra velocidad | Cambiar de estado al entrar/salir del volumen |
| **Evento de aterrizaje** | `Jumper` o un componente nuevo | Detectar la transición `!IsGrounded` → `IsGrounded` y publicar un evento | Medir la velocidad de impacto para el daño por caída |
| **Pasos/sonido** | Componente nuevo | Temporizador según `Velocity` y `IsGrounded` | No lo metas en `Mover3D` |
| **Dash con cargas** | `Dasher` | Contador de cargas con recarga en vez de un solo cooldown |  |

### 7.1 Doble salto

Cambios en `Jumper`:

```csharp
[SerializeField, Min(0)] int extraJumps = 1;
int jumpsLeft;

void Update()
{
    float dt = Time.deltaTime;

    if (motor.IsGrounded && motor.VerticalVelocity <= 0.01f)
    {
        coyoteTimer = config.coyoteTime;
        jumpsLeft = extraJumps;                // recarga al tocar suelo
    }
    else coyoteTimer -= dt;

    bufferTimer -= dt;

    if (bufferTimer > 0f)
    {
        if (coyoteTimer > 0f) Jump();                          // salto normal
        else if (jumpsLeft > 0) { jumpsLeft--; Jump(); }       // salto extra en el aire
    }
}
```

**Efecto secundario:** si pulsas salto justo antes de aterrizar, el buffer gastará el salto extra en el aire en lugar de esperar al suelo. Si no te gusta, solo permite el extra si se pulsó el botón **este** frame.

### 7.2 Plataformas móviles (aproximación)

**1. `MovingPlatform`** (en la plataforma): calcula su propia velocidad.

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class MovingPlatform : MonoBehaviour
    {
        public Vector3 Velocity { get; private set; }

        Vector3 last;

        void Start() => last = transform.position;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) Velocity = (transform.position - last) / dt;
            last = transform.position;
        }
    }
}
```

**2. `GroundCheck`**: guardar sobre qué se está parado. Añade una propiedad y asígnala en `Refresh`:

```csharp
public Collider GroundCollider { get; private set; }   // nuevo

// dentro de Refresh(): en el if del SphereCast
GroundCollider = hit.collider;

// en el else
GroundCollider = null;
```

**3. `Motor3D`**: sumar la velocidad de la plataforma al movimiento, antes de `Move`:

```csharp
Vector3 motion = planar + Vector3.up * VerticalVelocity;

if (ground.IsGrounded && ground.GroundCollider != null &&
    ground.GroundCollider.TryGetComponent(out MovingPlatform platform))
    motion += platform.Velocity;
```

En `RigidbodyMotor3D` se suma igual a `lastApplied`. **Aviso:** es una aproximación sencilla; plataformas muy rápidas o que giran necesitan un tratamiento más cuidadoso (por ejemplo, hacer al jugador hijo de la plataforma).

---

## 8. Los puntos que hay que entender (y no olvidar)

1. **Un solo escritor por efecto.** Solo el motor toca el `CharacterController` o el `Rigidbody`. Todo lo demás escribe velocidades. Es la regla que evita temblores y comportamientos contradictorios.
2. **Intención y aplicación están separadas.** `Mover3D`, `Jumper` y `Dasher` expresan **qué quiero**; el motor decide **cómo se aplica**. Por eso se puede cambiar de motor sin tocar las habilidades.
3. **El `MovementConfig` es solo lectura en ejecución.** Es compartido. Lo que cambia con el tiempo (power-ups, aturdimientos) se guarda en componentes.
4. **Estado compartido = estado por dueño.** Cualquier "interruptor" que varios sistemas puedan activar (bloqueos, multiplicadores) se guarda por dueño. Un `bool` compartido es un bug esperando a ocurrir.
5. **`Update` y `FixedUpdate` no se mezclan en el mismo motor.** `CharacterController.Move` va en `Update`. El Rigidbody se escribe en `FixedUpdate`. Los componentes de intención van siempre en `Update`.
6. **Un motor por personaje.** Nunca `CharacterController` y `Rigidbody` a la vez. Nunca dos motores en el mismo objeto (`GetComponent<IMotor3D>()` devolvería el primero que encuentre).
7. **Las unidades importan.** Todo está en **metros por segundo** y **metros por segundo al cuadrado**. Una velocidad se multiplica por `dt` para obtener distancia; una aceleración, por `dt` para obtener cambio de velocidad.
8. **El origen del Player está en los pies,** y su capa está excluida del `groundMask`. Casi todos los problemas de "no detecta el suelo" vienen de aquí.
9. **El orden de ejecución existe.** El `[DefaultExecutionOrder(100)]` del motor hace que corra después de las habilidades. Si algo parece ir "un frame tarde", empieza por ahí.
10. **Todo lo que se suscriba o bloquee, se limpia en `OnDisable`.** Eventos, bloqueos, modificadores, corrutinas.
11. **Teletransportar exige cuidado.** Con `CharacterController`, desactívalo un instante (como hace `TransformSaver`). Con Rigidbody, usa `rb.position` y pon la velocidad a cero.
12. **Pausa (`timeScale = 0`):** `Update` sigue corriendo pero `Time.deltaTime` es 0, así que no se mueve nada. `FixedUpdate` deja de ejecutarse. Al reanudar no hay saltos bruscos.
13. **Con el namespace `Framework.Input`** la palabra `Input` dentro de `namespace Framework.*` apunta al namespace, no a `UnityEngine.Input`. Con el Input System nuevo no lo necesitas. Si algún día pegas código antiguo con `Input.GetKey`, no compilará: escribe `UnityEngine.Input.GetKey`.
14. **Los sistemas entre módulos se hablan por interfaces o eventos.** `IDamageable`, `IKnockbackable`, `IInteractable` en Core; `IMotor3D` dentro de Movement para los sistemas que ya conocen Movement; eventos en el `EventBus` para todo lo demás.

---

## 9. Pruebas y depuración

### 9.1 Panel de depuración

Ponlo en el Player para ver el estado del motor en pantalla.

**`Movement/3D/MovementDebugHUD.cs`**

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class MovementDebugHUD : MonoBehaviour
    {
        IMotor3D motor;

        void Awake() => motor = GetComponent<IMotor3D>();

        void OnGUI()
        {
            if (motor == null) return;

            GUILayout.BeginArea(new Rect(10, 10, 320, 150), GUI.skin.box);
            GUILayout.Label($"Grounded:  {motor.IsGrounded}");
            GUILayout.Label($"Planar (deseada):  {motor.PlanarVelocity.magnitude:F2} m/s");
            GUILayout.Label($"Vertical (deseada): {motor.VerticalVelocity:F2} m/s");
            GUILayout.Label($"Velocidad real:  {motor.Velocity.magnitude:F2} m/s");
            GUILayout.Label($"Bloqueado:  {motor.PlanarLocked}");
            GUILayout.EndArea();
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `OnGUI` | Método de Unity para dibujar interfaz inmediata (IMGUI). Es de uso rápido para depurar, no para UI de juego |
| `GUILayout.Label(...)` | Dibuja una línea de texto |
| `{valor:F2}` | En un string interpolado, formatea el número con 2 decimales |

**Qué mirar:** la diferencia entre "deseada" y "real" delata choques (contra una pared la deseada sube y la real no).

### 9.2 Lista de pruebas (hazla con **cada** motor)

| # | Prueba | Resultado esperado | Si falla, mirar |
| --- | --- | --- | --- |
| 1 | Quieto en suelo plano | `Grounded = true`, Vertical ≈ -2, velocidad real ≈ 0, sin temblor | Origen del Player, capa en `groundMask`, collider duplicado |
| 2 | Quieto en una rampa de 30° | No se desliza (velocidad real ≈ 0) | Proyección sobre la pendiente, fricción del Physic Material (Rigidbody) |
| 3 | Subir y bajar la rampa corriendo | Sin rebotes; `Grounded` no parpadea | `groundCheckOffset` muy pequeño |
| 4 | Pendiente de 55° | No sube; `Grounded = false` | `maxSlopeAngle` y `slopeLimit` |
| 5 | Salto normal | Sube ≈ `jumpHeight` (pon un cubo marcador a esa altura) | `gravity` en positivo, `jumpHeight` |
| 6 | Salto corto vs largo | Pulsación breve = salto más bajo | `jumpCutMultiplier`, evento `JumpReleased` |
| 7 | **Saltar bajo un techo bajo** | Cae enseguida, no se queda pegado | `CollisionFlags.Above` (CC) o los umbrales de techo (RB) |
| 8 | Caminar fuera de un borde y saltar tarde | Salta (coyote) | `coyoteTime` |
| 9 | Pulsar salto justo antes de aterrizar | Salta al tocar el suelo (buffer) | `jumpBufferTime` |
| 10 | Dash en suelo y en el aire | Se desplaza `dashSpeed × dashDuration` ≈ 3.2 m | `PlanarLocked` y `Cancel` |
| 11 | Dash sin input (3ª persona) | Sale hacia donde **mira el modelo** | Campo `facing` del `Dasher` |
| 12 | Dash y recibir un empujón a la vez | El dash se cancela, el empujón manda | `dasher.Cancel()` en `KnockbackReceiver` |
| 13 | Correr contra una pared y soltar | Frena en ≈ 0.1 s, sin pegarse | Fricción 0 (Rigidbody), `deceleration` |
| 14 | Empujón con `AddImpulse` | Sale despedido y se frena | `friction` del receptor, bloqueo |
| 15 | Pausa y reanudar | No se mueve en pausa, no se dispara al volver | `timeScale`, `OnDestroy` del `GameFlow` |
| 16 | **Cambiar de motor** (CC ↔ RB) con los mismos `Jumper`/`Dasher` | Comportamiento equivalente | Que `Mover3D`/`Jumper`/`Dasher` sean la versión 2 |
| 17 | Teletransportar (cargar partida) | Aparece en la posición guardada | `TransformSaver`, `CharacterController` desactivado un instante |

### 9.3 Errores frecuentes específicos de este módulo

| Síntoma | Causa probable |
| --- | --- |
| `Mover3D: no hay ningún IMotor3D` | El motor no está en el **mismo GameObject** que `Mover3D` |
| El personaje no se mueve y no hay errores | `PlanarLocked` quedó en `true` (un bloqueo sin liberar). Mira el HUD |
| Se queda bloqueado tras un ataque o dash | Un componente se desactivó sin llamar a `RemovePlanarLock` en `OnDisable` |
| Con Rigidbody se ve a tirones | Falta `Interpolate` en el Rigidbody |
| Con Rigidbody se queda "pegado" a la pared al saltar | Falta el Physic Material de fricción 0 (con Friction Combine en Minimum) |
| `rb.AddForce` no hace nada | El motor sobreescribe la velocidad cada paso. Usa `motor.AddImpulse` |
| El dash va siempre hacia el mismo lado en 3ª persona | Falta asignar `facing` (el `Visual`) en el `Dasher` |
| Ambos motores en el mismo objeto | `GetComponent<IMotor3D>()` devuelve el primero; quita el que sobra |

---

## 10. Afinado: valores de partida

Son **puntos de partida**, no verdades. Afina de arriba hacia abajo, porque cada paso cambia la sensación del siguiente.

| Parámetro | Plataformas 3D (tipo Mario) | Aventura 3ª persona | FPS arcade | Acción lenta (tipo Souls) |
| --- | --- | --- | --- | --- |
| `moveSpeed` | 7 | 5.5 | 7.5 | 4 |
| `acceleration` | 60 | 30 | 80 | 20 |
| `deceleration` | 70 | 40 | 90 | 30 |
| `jumpHeight` | 2.2 | 1.2 | 1.3 | 0 (sin salto) o 0.8 |
| `gravity` | -35 | -25 | -30 | -25 |
| `coyoteTime` | 0.10 | 0.12 | 0.10 | 0.10 |
| `jumpBufferTime` | 0.12 | 0.12 | 0.10 | 0.10 |
| `dashSpeed` | 16 | 14 | 14 | 9 (esquiva) |
| `dashDuration` | 0.18 | 0.2 | 0.15 | 0.5 |
| `dashCooldown` | 0.6 | 0.8 | 0.8 | 0.2 |

**Orden de afinado recomendado:**

1. **`gravity` y `jumpHeight`**: fijan cuánto "pesa" el salto. Más gravedad con la misma altura = salto más rápido y seco.
2. **`moveSpeed`**: la velocidad máxima.
3. **`acceleration` y `deceleration`**: lo "ágil" o "deslizante" que se siente.
4. **`coyoteTime` y `jumpBufferTime`**: pequeños ajustes de indulgencia (0.08 a 0.15 s).
5. **Dash**: al final, con el resto ya cómodo.

Cambia valores **en Play** y observa. Anota los que te gusten antes de salir de Play (o copia el componente/asset y pégalo después).
