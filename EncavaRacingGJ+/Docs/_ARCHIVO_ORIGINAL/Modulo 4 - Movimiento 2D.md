## Módulo 4: Movimiento 2D (platformer + top-down)

**Objetivo:** reutilizar la misma filosofía y el **mismo `MovementConfig`** del módulo 3, con `Rigidbody2D`.

**Qué reutilizas:** `InputReader`, `MovementConfig`, la idea de componentes pequeños. **Qué cambia:** en 2D se usa `Rigidbody2D` (no hay `CharacterController`), el movimiento va en `FixedUpdate`, y la gravedad la pone el motor de física (la ajustamos con `gravityScale`).

### 4.1 Estructura

Todo dentro del mismo assembly `Framework.Movement`, en la carpeta `Movement/2D/`:

```
Movement/2D/
  GroundCheck2D.cs
  Mover2D.cs
  Jumper2D.cs
  Dasher2D.cs
  TopDownMover2D.cs
```

Crea un asset aparte (`Platformer2D`, *Create → Framework → Movement Config*) con valores propios: `moveSpeed` 7, `jumpHeight` 2.5, `gravity` -35.

### 4.2 `GroundCheck2D`

```csharp
using UnityEngine;

namespace Framework.Movement
{
    public class GroundCheck2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] Vector2 boxSize = new(0.5f, 0.2f);

        public bool IsGrounded { get; private set; }

        public void Refresh()
        {
            IsGrounded = Physics2D.OverlapBox(Center(), boxSize, 0f, config.groundMask) != null;
        }

        Vector2 Center()
            => (Vector2)transform.position + Vector2.down * config.groundCheckOffset;

        void OnDrawGizmosSelected()
        {
            if (config == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Center(), boxSize);
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `Physics2D.OverlapBox(centro, tamaño, ángulo, máscara)` | Devuelve un `Collider2D` si algo toca esa caja, o `null` si no |
| `new(0.5f, 0.2f)` | `new` sin repetir el tipo (C# deduce `Vector2`) |
| `OnDrawGizmosSelected` | Dibuja ayudas visuales en la Scene cuando seleccionas el objeto. Así **ves** la caja amarilla |
| `(Vector2)transform.position` | Convierte `Vector3` a `Vector2` (descarta Z) |

### 4.3 `Mover2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Mover2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] SpriteRenderer sprite;   // opcional, para voltear

        Rigidbody2D rb;

        public bool Locked { get; set; }   // true durante el dash

        void Awake() => rb = GetComponent<Rigidbody2D>();

        void FixedUpdate()
        {
            if (Locked) return;

            float x = input.Move.x;
            float target = x * config.moveSpeed;
            float rate = Mathf.Abs(x) > 0.01f ? config.acceleration : config.deceleration;

            float newX = Mathf.MoveTowards(rb.linearVelocity.x, target, rate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(newX, rb.linearVelocity.y);

            if (sprite != null && Mathf.Abs(x) > 0.01f)
                sprite.flipX = x < 0f;
        }
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `FixedUpdate` | Se ejecuta a intervalos fijos, sincronizado con la física. Todo lo que toque un `Rigidbody` va aquí |
| `Time.fixedDeltaTime` | El paso fijo de la física (0.02 s por defecto) |
| `rb.linearVelocity` | Velocidad del Rigidbody2D (en Unity 6; antes `velocity`) |
| `sprite.flipX` | Voltea el sprite horizontalmente |
| `Mathf.Abs(x)` | Valor absoluto |

### 4.4 `Jumper2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Jumper2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] GroundCheck2D ground;

        Rigidbody2D rb;
        float coyoteTimer, bufferTimer;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            // Convertimos nuestra gravedad (m/s²) al multiplicador de Unity
            rb.gravityScale = config.gravity / Physics2D.gravity.y;
        }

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
            Vector2 v = rb.linearVelocity;
            if (v.y > 0f)
                rb.linearVelocity = new Vector2(v.x, v.y * config.jumpCutMultiplier);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            ground.Refresh();

            if (ground.IsGrounded && rb.linearVelocity.y <= 0.01f)
                coyoteTimer = config.coyoteTime;
            else
                coyoteTimer -= dt;

            bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f)
            {
                float v = Mathf.Sqrt(2f * config.jumpHeight * -config.gravity);
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, v);
                bufferTimer = coyoteTimer = 0f;
            }
        }
    }
}
```

`Physics2D.gravity` es la gravedad global del proyecto (por defecto `(0, -9.81)`). `gravityScale` es un multiplicador por objeto, así que `gravityScale = -35 / -9.81 ≈ 3.57` da una gravedad efectiva de -35.

### 4.5 `Dasher2D`

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class Dasher2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;
        [SerializeField] Mover2D mover;

        Rigidbody2D rb;
        float normalGravity;
        float dashTimer, cooldownTimer;
        float facing = 1f;
        float dashDirection = 1f;

        public bool IsDashing => dashTimer > 0f;

        void Awake() => rb = GetComponent<Rigidbody2D>();

        // Start corre después de los Awake de todos: ya está la gravedad puesta
        void Start() => normalGravity = rb.gravityScale;

        void OnEnable()  => input.DashPressed += TryDash;
        void OnDisable() => input.DashPressed -= TryDash;

        void TryDash()
        {
            if (IsDashing || cooldownTimer > 0f) return;

            dashDirection = facing;
            dashTimer = config.dashDuration;
            cooldownTimer = config.dashCooldown;
            mover.Locked = true;
            rb.gravityScale = 0f;   // sin caída durante el dash
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            cooldownTimer -= dt;

            if (Mathf.Abs(input.Move.x) > 0.1f)
                facing = Mathf.Sign(input.Move.x);

            if (!IsDashing) return;

            dashTimer -= dt;
            rb.linearVelocity = new Vector2(dashDirection * config.dashSpeed, 0f);

            if (dashTimer <= 0f)
            {
                mover.Locked = false;
                rb.gravityScale = normalGravity;
                rb.linearVelocity = new Vector2(dashDirection * config.moveSpeed, 0f);
            }
        }
    }
}
```

### 4.6 `TopDownMover2D` (vista cenital)

```csharp
using Framework.Inputs;
using UnityEngine;

namespace Framework.Movement
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class TopDownMover2D : MonoBehaviour
    {
        [SerializeField] MovementConfig config;
        [SerializeField] InputReader input;

        Rigidbody2D rb;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
        }

        void FixedUpdate()
        {
            Vector2 target = input.Move * config.moveSpeed;
            float rate = target.sqrMagnitude > 0.01f ? config.acceleration : config.deceleration;

            rb.linearVelocity = Vector2.MoveTowards(
                rb.linearVelocity, target, rate * Time.fixedDeltaTime);
        }
    }
}
```

`input.Move` ya viene con longitud máxima 1 (el composite WASD está en *Digital Normalized*), así que la diagonal no es más rápida.

### 4.7 Armar el Player 2D (platformer)

```
Player2D                  ← capa "Player"
  SpriteRenderer, Rigidbody2D, CapsuleCollider2D (o Box)
  GroundCheck2D, Mover2D, Jumper2D, Dasher2D
```

1. **Rigidbody2D:** Body Type **Dynamic**, **Freeze Rotation Z** activado, **Interpolate: Interpolate**, **Collision Detection: Continuous**.
2. **Collider:** crea un **Physics Material 2D** con **Friction 0** y asígnalo, para que no se pegue a las paredes.
3. Origen del objeto **en los pies** (si el pivote del sprite está en el centro, mueve el sprite como hijo).
4. Suelo y plataformas en una capa `Ground`. En el `MovementConfig` pon **Ground Mask** = solo `Ground`.
5. Arrastra a cada componente el config, el `InputReader`, y las referencias del mismo objeto.
6. Cámara: usa el rig `CM_Follow2D` del módulo 3.

### 4.8 Reutilizar la máquina de estados (opcional)

Si más adelante quieres animaciones, no metas `if` en los movers: crea una `StateMachine` con estados `Idle`, `Run`, `Jump`, `Fall` y transiciones por condiciones (`rb.linearVelocity.y > 0.1f`, `ground.IsGrounded`...). Cada estado solo cambia de animación. Los movers siguen sin cambiar.

### 4.9 Prueba: `Movement2D_Demo`

Una escena con suelo, 3 plataformas a distintas alturas, un hueco y una pared.

| Prueba | Resultado |
| --- | --- |
| A/D | Acelera y frena suave, el sprite se voltea |
| Espacio mantenido vs. pulsación corta | Salto alto vs. salto corto |
| Salto justo al salir del borde | Funciona (coyote) |
| Shift | Dash horizontal sin caer |
| Gizmo amarillo | Visible bajo los pies al seleccionar el Player |
| Pegarse a una pared saltando | No se queda pegado (fricción 0) |

### 4.10 Errores comunes

| Síntoma | Causa |
| --- | --- |
| Nunca "grounded" | `groundMask` incluye la capa `Player` o no incluye `Ground`; o la caja no llega al suelo (mira el gizmo) |
| Se mueve a tirones | Falta **Interpolate** en el Rigidbody2D |
| El salto es distinto a lo esperado | Revisa que `gravityScale` se calcula en `Awake` y que no la cambias a mano en el Inspector |
| Tiembla al estar de pie | `Mover2D` escribe en `FixedUpdate`; no mezcles con código en `Update` |
| El sprite no se voltea | Falta arrastrar el `SpriteRenderer` en `Mover2D` |

### 4.11 Checkpoint

- [ ] Platformer funcional con coyote, buffer, salto variable y dash.
- [ ] Top-down funcional con un solo componente.
- [ ] Ambos usan el mismo `InputReader` y `MovementConfig` que el 3D.

---
