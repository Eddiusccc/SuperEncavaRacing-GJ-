El módulo **Movimiento 3D** está diseñado con varios componentes pequeños en lugar de un único `PlayerController`. La idea principal es separar responsabilidades:

```text
InputReader
   ├──► Mover3D ── velocidad horizontal
   ├──► Jumper ─── velocidad vertical
   └──► Dasher ─── velocidad temporal del dash
                    │
                    ▼
                 Motor3D
                    │
                    ▼
          CharacterController.Move()
```

El `Motor3D` es el único componente que mueve físicamente al jugador.

---

# 1. `MovementConfig`: los datos del movimiento

El archivo `MovementConfig.cs` es un `ScriptableObject` que contiene los parámetros del personaje:

```csharp
public float moveSpeed = 6f;
public float acceleration = 40f;
public float deceleration = 50f;
public float rotationSpeed = 720f;

public float jumpHeight = 1.5f;
public float gravity = -25f;

public float coyoteTime = 0.12f;
public float jumpBufferTime = 0.12f;

public float dashSpeed = 18f;
public float dashDuration = 0.18f;
public float dashCooldown = 0.8f;

public LayerMask groundMask;
public float groundCheckRadius = 0.3f;
public float groundCheckOffset = 0.1f;
public float maxSlopeAngle = 45f;
```

## ¿Por qué usar un `ScriptableObject`?

Porque permite guardar los valores como un asset independiente del jugador.

Por ejemplo, puedes crear:

- `PlayerMovement`
- `HeavyCharacterMovement`
- `FastCharacterMovement`

Todos pueden usar los mismos componentes, pero con diferentes valores.

El `ScriptableObject` contiene datos de configuración. El estado cambiante, como la velocidad actual o si el jugador está haciendo dash, permanece en los componentes `MonoBehaviour`.

---

# 2. `GroundCheck`: comprobar si el jugador está en el suelo

El componente `GroundCheck` determina tres cosas:

```csharp
public bool IsGrounded { get; private set; }
public Vector3 Normal { get; private set; }
public float SlopeAngle { get; private set; }
```

- `IsGrounded`: indica si el personaje está apoyado en una superficie válida.
- `Normal`: dirección perpendicular de la superficie detectada.
- `SlopeAngle`: inclinación de la superficie respecto al mundo.

## `Physics.SphereCast`

La comprobación se hace con:

```csharp
Physics.SphereCast(
    origin,
    radius,
    Vector3.down,
    out RaycastHit hit,
    distance,
    config.groundMask,
    QueryTriggerInteraction.Ignore
)
```

Conceptualmente, Unity lanza una esfera hacia abajo:

```text
     Personaje
        ●
        │
        ▼
     esfera de prueba
        │
        ▼
      suelo
```

Es parecido a un `Raycast`, pero en lugar de lanzar una línea fina, lanza una esfera. Esto es más fiable en:

- Bordes de plataformas.
- Terrenos irregulares.
- Pequeñas separaciones entre el personaje y el suelo.

### Parámetros importantes

```csharp
float r = config.groundCheckRadius;
Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
float distance = 0.05f + config.groundCheckOffset;
```

El origen del personaje debe estar colocado en los pies. La esfera empieza un poco por encima de ellos y se lanza hacia abajo.

## `RaycastHit.normal`

Cuando el `SphereCast` encuentra una superficie:

```csharp
Normal = hit.normal;
```

`hit.normal` representa la dirección perpendicular a la superficie.

En un suelo plano normalmente es:

```csharp
Vector3.up
```

Es decir:

```text
normal = (0, 1, 0)
```

En una pendiente, la normal está inclinada.

## Calcular el ángulo de la pendiente

```csharp
SlopeAngle = Vector3.Angle(Normal, Vector3.up);
```

`Vector3.Angle` calcula el ángulo entre dos vectores.

- Una superficie horizontal produce `0°`.
- Una pared vertical produce aproximadamente `90°`.
- Una pendiente de 30 grados produce `30°`.

Después se decide si la superficie es suelo válido:

```csharp
IsGrounded = SlopeAngle <= config.maxSlopeAngle;
```

Si `maxSlopeAngle` es `45`, una pendiente de 50 grados no se considera suelo caminable.

## `QueryTriggerInteraction.Ignore`

```csharp
QueryTriggerInteraction.Ignore
```

Indica que la detección no debe considerar colliders configurados como `Is Trigger`.

Esto evita que una zona de daño o un trigger invisible se considere suelo.

---

# 3. `Motor3D`: el encargado de aplicar el movimiento

El componente utiliza un `CharacterController`:

```csharp
[RequireComponent(typeof(CharacterController))]
public class Motor3D : MonoBehaviour
```

## `[RequireComponent]`

Este atributo obliga a que el GameObject tenga un `CharacterController`.

Si no lo tiene, Unity lo añade automáticamente. Además, evita que se elimine accidentalmente mientras el script lo necesita.

## Variables principales

```csharp
public Vector3 PlanarVelocity { get; set; }
public float VerticalVelocity { get; set; }
public bool PlanarLocked { get; set; }
```

### `PlanarVelocity`

Representa el movimiento horizontal:

```text
X = izquierda / derecha
Z = adelante / atrás
Y = 0
```

Por ejemplo:

```csharp
new Vector3(3f, 0f, 5f)
```

significa que el personaje se mueve horizontalmente en X y Z.

### `VerticalVelocity`

Representa el movimiento vertical:

- Valores positivos: subida.
- Cero: sin movimiento vertical.
- Valores negativos: caída.

### `PlanarLocked`

Se utiliza durante el dash. Mientras vale `true`, `Mover3D` no puede modificar la velocidad horizontal normal.

Esto evita que el input del jugador interrumpa el dash.

---

# 4. La función `Motor3D.Update`

La lógica principal es:

```csharp
void Update()
{
    ground.Refresh();

    if (ground.IsGrounded && VerticalVelocity < 0f)
        VerticalVelocity = -2f;
    else
        VerticalVelocity += config.gravity * Time.deltaTime;

    Vector3 planar = PlanarVelocity;

    if (ground.IsGrounded)
        planar = Vector3.ProjectOnPlane(planar, ground.Normal);

    Vector3 motion = planar + Vector3.up * VerticalVelocity;

    controller.Move(motion * Time.deltaTime);
}
```

Vamos a separarla.

---

## 4.1 `ground.Refresh()`

```csharp
ground.Refresh();
```

Actualiza la información del suelo:

- Si está grounded.
- La normal de la superficie.
- El ángulo de la pendiente.

El motor lo llama una vez por frame para que los demás componentes consulten información actualizada.

---

## 4.2 Gravedad manual

```csharp
if (ground.IsGrounded && VerticalVelocity < 0f)
    VerticalVelocity = -2f;
else
    VerticalVelocity += config.gravity * Time.deltaTime;
```

Aquí no se está usando la gravedad física de un `Rigidbody`. La gravedad se calcula manualmente.

Si el jugador está cayendo y toca el suelo:

```csharp
VerticalVelocity = -2f;
```

Ese valor negativo pequeño mantiene al personaje pegado al suelo.

Si se pusiera simplemente:

```csharp
VerticalVelocity = 0f;
```

podrían aparecer problemas como:

- Pequeños rebotes.
- Pérdida de contacto con una pendiente.
- Sensación de que el jugador flota sobre el suelo.

Cuando el jugador no está grounded, se aplica:

```csharp
VerticalVelocity += config.gravity * Time.deltaTime;
```

Por ejemplo, si:

```csharp
gravity = -25f
```

cada frame la velocidad vertical se vuelve más negativa.

La ecuación es una integración sencilla de la aceleración:

```text
velocidad nueva = velocidad actual + gravedad × tiempo
```

---

# 5. Movimiento sobre pendientes

El movimiento horizontal se ajusta con:

```csharp
planar = Vector3.ProjectOnPlane(planar, ground.Normal);
```

## ¿Qué hace `ProjectOnPlane`?

Proyecta un vector sobre una superficie.

Si el personaje intenta moverse horizontalmente sobre una pendiente, el vector original podría atravesar parcialmente el suelo o separarse de él. `ProjectOnPlane` modifica el vector para que siga la inclinación.

Ejemplo conceptual:

```text
Movimiento original:       →
Pendiente:                 /
Movimiento proyectado:    ↗
```

Esto permite que el personaje:

- Suba pendientes.
- Baje pendientes con mayor naturalidad.
- No rebote innecesariamente al moverse sobre una superficie inclinada.

---

# 6. `CharacterController.Move`

Finalmente se construye el movimiento total:

```csharp
Vector3 motion = planar + Vector3.up * VerticalVelocity;
```

Se combinan:

- Movimiento horizontal: `planar`.
- Movimiento vertical: `Vector3.up * VerticalVelocity`.

Después:

```csharp
controller.Move(motion * Time.deltaTime);
```

La velocidad está expresada en unidades por segundo. Para convertirla en distancia recorrida durante este frame se multiplica por `Time.deltaTime`.

La fórmula es:

```text
distancia = velocidad × tiempo
```

Por ejemplo:

```text
6 unidades/s × 0.016 s = 0.096 unidades este frame
```

## Importante: solo un `Move`

`Mover3D`, `Jumper` y `Dasher` no llaman directamente a `CharacterController.Move`.

Solo escriben valores en `Motor3D`.

Esto evita que varios componentes intenten mover al personaje por separado durante el mismo frame.

---

# 7. `Mover3D`: movimiento horizontal

La estructura principal es:

```csharp
void Update()
{
    if (motor.PlanarLocked) return;

    Vector3 dir = WorldDirection(input.Move);
    Vector3 target = dir * config.moveSpeed;

    float rate = dir.sqrMagnitude > 0.01f
        ? config.acceleration
        : config.deceleration;

    motor.PlanarVelocity = Vector3.MoveTowards(
        motor.PlanarVelocity,
        target,
        rate * Time.deltaTime
    );
}
```

---

## 7.1 Convertir el input a dirección

`InputReader.Move` es un `Vector2`.

Por ejemplo:

```text
W       = (0, 1)
S       = (0, -1)
A       = (-1, 0)
D       = (1, 0)
```

Pero el personaje es 3D, por lo que el input debe convertirse en un `Vector3`.

Además, el movimiento es relativo a la cámara:

- W mueve al personaje hacia donde mira la cámara.
- D mueve al personaje hacia la derecha de la cámara.
- S mueve hacia atrás respecto a la cámara.

La función obtiene:

```csharp
Vector3 forward = Vector3.ProjectOnPlane(
    cam.forward,
    Vector3.up
).normalized;
```

Aquí se elimina el componente vertical de la cámara. Si la cámara mira hacia abajo, no queremos que pulsar W haga que el personaje se hunda en el suelo.

También se calcula la dirección derecha de la cámara:

```csharp
Vector3 right = Vector3.ProjectOnPlane(
    cam.right,
    Vector3.up
).normalized;
```

Luego se combinan ambas:

```csharp
return right * move.x + forward * move.y;
```

---

## 7.2 Aceleración y desaceleración

El objetivo de velocidad es:

```csharp
Vector3 target = dir * config.moveSpeed;
```

Si el jugador quiere avanzar y `moveSpeed` es 6:

```csharp
target = dirección × 6
```

Pero el personaje no pasa instantáneamente de velocidad 0 a velocidad 6. Se utiliza:

```csharp
Vector3.MoveTowards(
    motor.PlanarVelocity,
    target,
    rate * Time.deltaTime
);
```

`Vector3.MoveTowards` mueve un vector hacia otro sin sobrepasarlo.

### Cuando hay input

```csharp
rate = config.acceleration;
```

El personaje acelera.

### Cuando no hay input

```csharp
rate = config.deceleration;
```

El personaje frena progresivamente.

Esto produce un movimiento más natural que asignar directamente:

```csharp
motor.PlanarVelocity = target;
```

---

# 8. Rotación del modelo

Para que el personaje mire hacia la dirección de movimiento:

```csharp
Quaternion look = Quaternion.LookRotation(dir);
```

`Quaternion.LookRotation` crea una rotación orientada hacia `dir`.

Después:

```csharp
rotateTarget.rotation = Quaternion.RotateTowards(
    rotateTarget.rotation,
    look,
    config.rotationSpeed * Time.deltaTime
);
```

`Quaternion.RotateTowards` gira gradualmente hacia la rotación objetivo.

La ventaja frente a asignar directamente:

```csharp
rotateTarget.rotation = look;
```

es que no produce giros instantáneos.

El valor:

```csharp
rotationSpeed = 720f;
```

significa que el modelo puede girar hasta 720 grados por segundo.

---

# 9. `Jumper`: salto, coyote time y jump buffer

El salto no usa una fuerza física de `Rigidbody`. En su lugar, modifica:

```csharp
motor.VerticalVelocity
```

## Fórmula de salto

El código utiliza:

```csharp
Mathf.Sqrt(2f * config.jumpHeight * -config.gravity)
```

La fórmula física es:

```text
v = √(2 × h × |g|)
```

Donde:

- `v` es la velocidad inicial del salto.
- `h` es la altura deseada.
- `g` es la gravedad.
- `|g|` es el valor absoluto de la gravedad.

Por ejemplo:

```csharp
jumpHeight = 1.5f;
gravity = -25f;
```

produce aproximadamente:

```text
v = √(2 × 1.5 × 25)
v ≈ 8.66
```

Entonces:

```csharp
motor.VerticalVelocity = 8.66f;
```

El jugador sube porque la velocidad vertical es positiva. La gravedad va reduciendo esa velocidad hasta llegar a cero y comenzar la caída.

---

## 9.1 Coyote time

El `coyote time` permite saltar durante unos milisegundos después de abandonar una plataforma.

```csharp
if (motor.IsGrounded && motor.VerticalVelocity <= 0.01f)
    coyoteTimer = config.coyoteTime;
else
    coyoteTimer -= dt;
```

Si el jugador acaba de estar en el suelo, el temporizador se rellena:

```text
coyoteTimer = 0.12 segundos
```

Aunque deje de estar grounded inmediatamente después, todavía puede saltar mientras:

```csharp
coyoteTimer > 0f
```

Esto evita que el salto falle por pulsar el botón justo después de abandonar el borde.

---

## 9.2 Jump buffer

El `jump buffer` guarda una pulsación de salto realizada ligeramente antes de aterrizar:

```csharp
void OnJumpPressed()
{
    bufferTimer = config.jumpBufferTime;
}
```

Si el jugador pulsa salto mientras está en el aire, se guarda la intención durante un corto período.

El salto se ejecuta cuando ambas condiciones son ciertas:

```csharp
if (bufferTimer > 0f && coyoteTimer > 0f)
    Jump();
```

Es decir:

1. El jugador pulsó salto recientemente.
2. Está en el suelo o acaba de tocarlo.

Esto hace que el control se sienta más receptivo.

---

## 9.3 Salto variable

Cuando el jugador suelta el botón:

```csharp
if (motor.VerticalVelocity > 0f)
    motor.VerticalVelocity *= config.jumpCutMultiplier;
```

Si todavía está subiendo, se reduce su velocidad vertical.

Por ejemplo:

```csharp
jumpCutMultiplier = 0.5f;
```

Si la velocidad era:

```text
8
```

pasa a ser:

```text
4
```

El salto continúa, pero alcanza una altura menor.

Por eso:

- Pulsación corta: salto pequeño.
- Botón mantenido: salto completo.

---

# 10. `Dasher`: desplazamiento rápido temporal

El dash utiliza temporizadores:

```csharp
float dashTimer;
float cooldownTimer;
```

Se puede hacer dash si:

```csharp
!IsDashing && cooldownTimer <= 0f
```

Cuando se inicia:

```csharp
dashDirection = motor.PlanarVelocity.sqrMagnitude > 0.01f
    ? motor.PlanarVelocity.normalized
    : transform.forward;
```

La dirección será:

1. La dirección actual de movimiento, si el jugador se está moviendo.
2. La dirección hacia donde mira el personaje, si está quieto.

Después:

```csharp
dashTimer = config.dashDuration;
cooldownTimer = config.dashCooldown;
motor.PlanarLocked = true;
```

Durante el dash:

```csharp
motor.PlanarVelocity = dashDirection * config.dashSpeed;
```

El personaje mantiene una velocidad fija y rápida.

Si:

```csharp
dashSpeed = 18f;
dashDuration = 0.18f;
```

la distancia aproximada del dash será:

```text
18 × 0.18 = 3.24 unidades
```

Cuando termina:

```csharp
motor.PlanarLocked = false;
motor.PlanarVelocity = dashDirection * config.moveSpeed;
```

El movimiento normal vuelve a estar disponible.

---

# 11. Funciones de ciclo de vida de Unity usadas

## `Awake`

```csharp
void Awake()
{
    controller = GetComponent<CharacterController>();
}
```

Se ejecuta cuando el objeto se inicializa.

Se usa para:

- Obtener componentes.
- Preparar referencias.
- Configurar valores iniciales.

## `Update`

```csharp
void Update()
```

Se ejecuta una vez por frame renderizado.

En este módulo se usa para:

- Leer y procesar movimiento.
- Aplicar gravedad manual.
- Actualizar temporizadores.
- Llamar a `CharacterController.Move`.

Como `CharacterController` no es un `Rigidbody`, este diseño utiliza `Update` en vez de `FixedUpdate`.

## `OnEnable`

```csharp
void OnEnable()
{
    input.JumpPressed += OnJumpPressed;
}
```

Se llama cuando el componente se activa.

Se utiliza para suscribirse a eventos.

## `OnDisable`

```csharp
void OnDisable()
{
    input.JumpPressed -= OnJumpPressed;
}
```

Se llama cuando el componente se desactiva.

Se utiliza para cancelar suscripciones y evitar:

- Eventos duplicados.
- Referencias inválidas.
- Métodos ejecutándose varias veces.

---

# 12. `CharacterController` frente a `Rigidbody`

El módulo principal utiliza `CharacterController`, no `Rigidbody`.

## `CharacterController`

Tiene movimiento controlado manualmente:

```csharp
controller.Move(...)
```

Ventajas:

- Es sencillo controlar al jugador.
- No depende de fuerzas físicas reales.
- Es fácil implementar saltos, pendientes y dashes.
- No se cae por gravedad automáticamente: hay que programarla.

Desventajas:

- No responde como un objeto físico normal.
- No recibe fuerzas automáticamente.
- No tiene una velocidad física administrada por el motor.

## `RigidbodyMover3D`

El documento también incluye una versión alternativa llamada `RigidbodyMover3D`.

En ese caso:

- Se utiliza un `Rigidbody`.
- La física real de Unity administra la velocidad.
- La lógica debe ejecutarse normalmente en `FixedUpdate`.
- Se puede utilizar `Rigidbody.linearVelocity`.

La diferencia esencial es:

```text
CharacterController:
tú calculas y aplicas el desplazamiento.

Rigidbody:
Unity simula fuerzas, colisiones, gravedad y velocidad.
```

---

# 13. Orden completo de ejecución

En un frame normal, la lógica conceptual es:

```text
1. InputReader recibe WASD, salto o dash.

2. Mover3D calcula una dirección relativa a la cámara.

3. Mover3D actualiza Motor3D.PlanarVelocity.

4. Jumper actualiza Motor3D.VerticalVelocity si corresponde.

5. Dasher puede bloquear y sustituir la velocidad horizontal.

6. Motor3D comprueba el suelo.

7. Motor3D aplica la gravedad.

8. Motor3D adapta el movimiento a la pendiente.

9. Motor3D combina velocidad horizontal y vertical.

10. CharacterController.Move aplica un único desplazamiento.
```

La idea más importante es que los componentes no se mueven directamente. Cada uno modifica una parte del estado del motor, y `Motor3D` combina todo en un único movimiento coherente.

---

# Resumen

La física del módulo es una **física personalizada basada en velocidades**, no una simulación completa con `Rigidbody`:

- `GroundCheck` detecta suelo con `Physics.SphereCast`.
- `Motor3D` aplica gravedad y movimiento.
- `Mover3D` calcula dirección, aceleración y rotación.
- `Jumper` calcula la velocidad inicial mediante una fórmula física.
- `Dasher` sustituye temporalmente la velocidad horizontal.
- `CharacterController.Move` resuelve el desplazamiento y las colisiones.
- `Time.deltaTime` hace que el movimiento sea independiente de los FPS.
- `Vector3.ProjectOnPlane` permite caminar correctamente sobre pendientes.
- `coyoteTime`, `jumpBufferTime` y el salto variable mejoran la sensación de control.

La arquitectura separa el **qué quiere hacer el jugador** del **cómo se aplica físicamente ese movimiento**.