# Movimiento 3D: guía de referencia

**Contenido:** revisión del módulo, cómo funciona cada pieza, cuándo usar CharacterController o Rigidbody, cómo hacer que `Jumper` y `Dasher` funcionen con ambos, cómo montar combate y otros sistemas encima, y qué puntos entender bien.

> **Alcance de la revisión.** Revisé a mano el archivo `Modulo_3_-_Movimiento_3D.md` que subiste (código, tablas y pasos de montaje). **No pude compilar ni ejecutar nada en Unity**, así que los problemas que señalo salen de leer el código y razonar sobre su comportamiento. El código nuevo de este documento tampoco está compilado: pruébalo con la lista de la sección 9.
> 
> **Namespace:** tu proyecto usa `Framework.Input` (no `Framework.Inputs`), y el código de este documento también.

---

## 0. Resumen

- **La base es sólida.** La separación en componentes pequeños, el uso de un único `controller.Move()`, la fórmula del salto, el coyote time, el jump buffer y la proyección sobre pendientes están bien planteados.
- **El problema principal es de arquitectura, no de errores.** `Jumper` y `Dasher` están escritos contra la clase concreta `Motor3D`, que exige un `CharacterController`. Por eso **no funcionan con `RigidbodyMover3D`**. Y `RigidbodyMover3D` es un bloque único que repite la lógica de salto y no tiene dash.
- **La solución** es que `Mover3D`, `Jumper`, `Dasher` y cualquier sistema futuro (combate, empujones, modificadores) dependan de una **interfaz `IMotor3D`**, y que haya dos motores intercambiables: `Motor3D` (CharacterController) y `RigidbodyMotor3D` (Rigidbody). Está en la sección 5.
- **Hay cuatro mejoras menores** de robustez (techo, bloqueos múltiples, dirección del dash, `Camera.main`) en la sección 1.

---

## 1. Revisión del módulo

### 1.1 Lo que está bien (verificado)

| Punto | Por qué está bien |
| --- | --- |
| Un solo `controller.Move()` por frame, en `Motor3D` | Evita movimientos duplicados y temblores |
| `v = √(2·h·\|g\|)` para el salto | Define el salto en metros, no en números mágicos |
| Coyote time solo se recarga con `IsGrounded && VerticalVelocity <= 0.01f` | Evita el doble salto accidental en los frames en que el suelo aún se detecta justo después de saltar |
| Salto variable (`jumpCutMultiplier`) | Solo corta si `VerticalVelocity > 0` |
| `ProjectOnPlane` sobre la normal del suelo | La velocidad sigue la pendiente y no hay "rebotes" al bajar rampas |
| Suscripciones en `OnEnable` y desuscripciones en `OnDisable` (incluido `RigidbodyMover3D` en tu versión) | No quedan oyentes fantasma |
| `WorldDirection` aplana la cámara con `ProjectOnPlane(…, Vector3.up)` | Mirar al suelo no frena el movimiento |
| `GroundCheck` con `SphereCast` desde por encima de los pies | No arranca dentro del suelo y no detecta al propio jugador si la capa `Player` está excluida |
| `LookRotator`: `yaw`/`pitch` acumulados y `Mathf.Clamp` | Evita la "vuelta de campana" y el gimbal lock |

### 1.2 Hallazgos y correcciones

| # | Gravedad | Hallazgo | Por qué importa | Dónde se arregla |
| --- | --- | --- | --- | --- |
| 1 | **Alta** | `Jumper` y `Dasher` tienen `[SerializeField] Motor3D motor`, y `Motor3D` tiene `[RequireComponent(typeof(CharacterController))]` | Con un Rigidbody no se pueden usar: añadir `Motor3D` fuerza un `CharacterController` y chocan | Sección 5 (`IMotor3D`) |
| 2 | **Media** | `RigidbodyMover3D` mezcla movimiento, salto y coyote en un solo script, y no tiene dash | Duplica lógica, y cada habilidad nueva habría que escribirla dos veces | Sección 5 (`RigidbodyMotor3D`) |
| 3 | **Media** | Al golpear un techo saltando, `VerticalVelocity` sigue siendo positiva | El personaje queda "pegado" al techo hasta que la gravedad compensa la velocidad | Sección 5.3 (`CollisionFlags.Above`) |
| 4 | **Media** | `PlanarLocked` es un `bool` | Si dos sistemas lo usan (dash y aturdimiento, por ejemplo), el primero en terminar lo pone a `false` y libera al otro antes de tiempo | Sección 5.2 (bloqueos por dueño) |
| 5 | **Baja** | `Dasher` sin input usa `transform.forward` del Player raíz | En 3ª persona el raíz no rota (rota `Visual`), así que el dash sale siempre hacia el mismo lado | Sección 5.6 (`facing`) |
| 6 | **Baja** | `Camera.main` puede ser `null` y se lee en cada frame | Si falta el tag `MainCamera`, `Mover3D` lanza excepción en cada frame | Sección 5.5 (resolver una vez y avisar) |
| 7 | **Baja** | `Motor3D` refresca `GroundCheck` en su propio `Update`; `Jumper` puede ejecutarse antes o después | `Jumper` puede leer el suelo del frame anterior (1 frame de diferencia). No rompe nada, pero conviene saberlo | Sección 5.3 (`DefaultExecutionOrder`) |
| 8 | **Info** | Namespace `Framework.Input` | Funciona. Pero dentro de cualquier `namespace Framework.*`, la palabra `Input` se resuelve al namespace y no a `UnityEngine.Input`, así que `Input.GetKey(...)` no compilaría. Con el Input System nuevo no lo usas | Nota de la sección 8 |
| 9 | **Info** | El documento tiene dos secciones "3.9" | Solo es de numeración | Renombra la segunda a 3.9b |
| 10 | **Info** | Faltan límites conocidos | No hay plataformas móviles, agacharse ni caída controlada en escalones hacia abajo | Sección 7 |

---

## 2. Cómo está pensado el sistema

### 2.1 Tres capas

```
CAPA 1: INTENCIÓN        CAPA 2: MOTOR                CAPA 3: MUNDO
(qué quiere hacer)       (cómo se aplica)             (colisiones y física)

Input                    Motor3D (CharacterController)   Collider / suelo
Mover3D      ──────────►        o                 ───────►  paredes
Jumper       escriben   RigidbodyMotor3D (Rigidbody)         pendientes
Dasher       velocidad  + gravedad + suelo                   otros cuerpos
Combate...
```

La idea central: **los sistemas de la capa 1 nunca mueven al personaje**. Solo le dicen al motor qué velocidad quieren. El motor es el **único** que toca el `CharacterController` o el `Rigidbody`.

### 2.2 Quién es dueño de qué dato

| Dato | Lo escribe | Lo lee | Notas |
| --- | --- | --- | --- |
| `PlanarVelocity` (X, Z) | `Mover3D`, `Dasher`, combate (knockback) | Motor, `Mover3D`, `Dasher` | Velocidad horizontal deseada, en m/s |
| `VerticalVelocity` (Y) | Motor (gravedad), `Jumper` (salto), combate | Motor, `Jumper` | Positiva = subiendo |
| `PlanarLocked` | Quien tenga un bloqueo activo | `Mover3D` | `Mover3D` se aparta mientras sea `true` |
| `IsGrounded`, `GroundNormal` | `GroundCheck` (vía el motor) | Todos | Solo se refresca una vez por ciclo del motor |
| `MovementConfig` | Tú, en el Inspector | Todos | **Solo lectura en ejecución** |

### 2.3 Qué pasa en cada frame (con CharacterController)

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

### 2.4 Por qué `Update` y `FixedUpdate` no son lo mismo

- `Update` corre una vez por frame renderizado (60, 144 Hz... variable).
- `FixedUpdate` corre a intervalos fijos (por defecto 50 veces por segundo) y es donde la física avanza.

En el modelo con Rigidbody, `Mover3D`, `Jumper` y `Dasher` siguen corriendo en `Update` y **escriben velocidad deseada**; el motor la **consume** en `FixedUpdate`. Como escriben "acumulando" con `Time.deltaTime`, la aceleración total por segundo es la misma a cualquier tasa de frames.

---

## 3. Los componentes uno por uno

Para cada uno: qué hace, qué lee y escribe, qué puedes modificar, y qué cuidar.

### 3.1 `MovementConfig` (ScriptableObject)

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

### 3.2 `GroundCheck`

**Qué hace:** lanza una esfera hacia abajo desde los pies y responde: ¿hay suelo?, ¿cuál es su normal?, ¿qué inclinación tiene?

**Lee:** `MovementConfig` (radio, offset, máscara, ángulo máximo). **Escribe:** `IsGrounded`, `Normal`, `SlopeAngle`. **Quién lo llama:** el motor, una vez por ciclo (`Refresh()`).

**Se puede modificar:**

- `groundCheckOffset`: más grande = "pegajoso" al borde (detecta suelo más lejos). Más pequeño = más estricto.
- `maxSlopeAngle`: una pendiente más inclinada cuenta como "no suelo".
- Para detectar el tipo de suelo (hielo, barro, agua), lee `hit.collider` y expón, por ejemplo, un `GroundCollider` o un tag.

**Cuidado:**

- El origen del Player debe estar **en los pies**.
- La capa del Player debe estar **excluida** de `groundMask`.
- El radio debe ser **menor** que el del collider del personaje (0.3 frente a 0.4), si no detecta paredes como suelo.
- Una pendiente demasiado inclinada deja `IsGrounded = false`, pero el personaje **no se desliza solo**: con `CharacterController` simplemente cae por gravedad sobre ella.

**Mejora opcional:** dibujar el chequeo en la Scene para depurar. Añade al final de la clase:

```csharp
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
```

`OnDrawGizmosSelected` dibuja ayudas en la vista Scene cuando seleccionas el objeto. Verde = suelo detectado, rojo = no.

### 3.3 `Motor3D` (CharacterController)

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

### 3.4 `Mover3D`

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

### 3.5 `Jumper`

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

### 3.6 `Dasher`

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

### 3.7 `RigidbodyMover3D` (versión actual)

**Qué hace:** hace **todo** en un solo script (movimiento, gravedad, salto, coyote, buffer, rotación) escribiendo `rb.linearVelocity` en `FixedUpdate`.

**Por qué es una alternativa y no un complemento:** no usa `Motor3D`, así que `Jumper` y `Dasher` no pueden manejarlo. Funciona para un prototipo rápido, pero para crecer conviene sustituirlo (sección 5).

**Cuidado:**

- Necesita `CapsuleCollider` normal y **no** `CharacterController`.
- Usa `rb.useGravity = false` y aplica su propia gravedad, para que `jumpHeight` signifique metros reales.
- Un **Physic Material** con fricción 0 evita que se pegue a las paredes.

### 3.8 Cámaras: `LookRotator`, `CameraRigSwitcher`, `CursorStateSwitcher`

| Componente | Qué hace | Se puede modificar |
| --- | --- | --- |
| `LookRotator` | Gira un pivote con el input de mirar. La cámara virtual sigue al pivote | Invertir Y (`pitch + look.y`), sensibilidad desde un SO de ajustes, suavizado, límites de pitch por situación |
| `CameraRigSwitcher` | Cambia la prioridad de las cámaras virtuales | Añadir cámaras (apuntar, cinemática), transiciones personalizadas con el Brain |
| `CursorStateSwitcher` | Bloquea o libera el cursor según `GameplayInputChanged` | Nada habitual |

**Idea clave:** el `LookRotator` no mueve la cámara, mueve un **objeto**; Cinemachine decide cómo seguirlo. Para efectos (zoom al correr, sacudida al golpear), actúa sobre la cámara virtual (Lens y Noise), no sobre el pivote.

---

## 4. CharacterController o Rigidbody: cuándo usar cada uno

### 4.1 La diferencia en una frase

- **CharacterController (sistema "no-Rigidbody"):** tú decides **cuánto se desplaza** el personaje cada frame (`Move`). Unity solo evita que atraviese cosas y lo desliza por las paredes. No hay física: nada lo empuja, no tiene masa.
- **Rigidbody:** tú le das una **velocidad** y el motor de física decide el resto: contactos, fricción, choques con otros cuerpos.

### 4.2 Cuándo usar CharacterController (con ejemplos)

| Situación | Ejemplo | Por qué encaja |
| --- | --- | --- |
| Plataformas 3D de control preciso | Estilo Mario 3D, Crash Bandicoot, Ratchet & Clank | El personaje hace **exactamente** lo que dice el código. Saltos reproducibles, nada rebota por sorpresa |
| Aventura o acción en 3ª persona | Estilo Zelda, Uncharted, un hack and slash | Rampas y escaleras funcionan solas (`slopeLimit`, `stepOffset`); el combate necesita un cuerpo que no salga volando por un choque |
| FPS y arena shooters | Estilo Doom Eternal, Quake, un shooter de pasillos | Movimiento determinista y escaleras limpias. Los objetos del escenario no deben empujar al jugador |
| Sigilo y exploración | Un stealth, un walking simulator, un juego de terror | Caminar por interiores sin atascos ni deslizamientos |
| Muchos NPC con movimiento simple | Enemigos, aldeanos, multitudes | Más barato y más estable que decenas de Rigidbodies |
| Game jam | Casi cualquier idea | Menos cosas que afinar: no hay fricción, rebotes ni *tunneling* que depurar |

**Regla práctica:** si tu juego se resuelve con "el personaje va donde le digo", usa `CharacterController`.

### 4.3 Cuándo usar Rigidbody (con ejemplos)

| Situación | Ejemplo | Por qué encaja |
| --- | --- | --- |
| El personaje y los objetos se afectan **en los dos sentidos** | Un juego de puzles de física donde empujas cajas pesadas y la masa importa; estilo Human Fall Flat | La colisión con otros Rigidbodies es automática |
| Fuerzas externas como parte del diseño | Viento, explosiones, rocket jump, catapultas, cintas transportadoras | `AddForce` y `AddExplosionForce` funcionan sin código extra |
| Cambiar entre control y física total | Un personaje que se convierte en **ragdoll** al morir o al ser golpeado | El Rigidbody es el estado natural del ragdoll |
| Superficies con deslizamiento | Hielo, barro, pendientes resbaladizas | La fricción de los **Physic Materials** hace el trabajo (si **no** pisas la velocidad cada frame) |
| Vehículos y personajes que se montan en ellos | Subir a un coche o una vagoneta física | Comparte el mismo sistema de física |
| Interacción con articulaciones (Joints) | Arrastrar un objeto con una cuerda, un gancho | Los joints requieren Rigidbody |

**Regla práctica:** si el diseño pide que **el mundo empuje al jugador** o que **el jugador empuje al mundo con masa real**, usa Rigidbody.

### 4.4 La opción híbrida: CharacterController + empujar por código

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

### 4.5 Diferencias de implementación (tabla completa)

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

### 4.6 Guía rápida de decisión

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

## 5. Hacer los sistemas independientes del motor (`IMotor3D`)

### 5.1 El problema, con un ejemplo

Hoy:

```
Jumper  ──depende de──►  Motor3D  ──exige──►  CharacterController
```

Si tienes un Rigidbody no hay `Motor3D` válido, y `Jumper`/`Dasher` no se pueden usar. Cada sistema nuevo (combate, empujones) heredaría el mismo problema.

Después:

```
Mover3D ┐
Jumper  ┼──dependen de──► IMotor3D ◄──implementan── Motor3D (CharacterController)
Dasher  ┤                                      └── RigidbodyMotor3D (Rigidbody)
Combate ┘
```

Los sistemas hablan con una **interfaz**. No saben (ni les importa) qué motor hay debajo.

### 5.2 Archivos nuevos en `Movement/Common/`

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

**`LockSet.cs`**: la lista de dueños de bloqueo, compartida por los dos motores.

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

### 5.3 Motor con CharacterController (`Motor3D`, versión 2)

Reemplaza el contenido de `Motor3D.cs`:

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

        public Vector3 PlanarVelocity { get; set; }
        public float VerticalVelocity { get; set; }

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

**Qué cambió y por qué:**

| Cambio | Motivo |
| --- | --- |
| `: IMotor3D` | Cumple el contrato |
| `LockSet` en lugar de `bool` | Bloqueos por dueño |
| `[DefaultExecutionOrder(100)]` | Un número mayor corre **después**. Así el motor aplica el movimiento con la intención de **este** frame, no la anterior |
| `CollisionFlags flags = controller.Move(...)` | `Move` devuelve de qué lados chocó. `CollisionFlags.Above` = techo |
| `(flags & CollisionFlags.Above) != 0` | Comprobación de bit: "¿está activada la bandera Above?" |
| `void Reset()` | Método especial del editor, se llama al añadir el componente. Autocompleta el `GroundCheck` |

### 5.4 Motor con Rigidbody (`RigidbodyMotor3D`, nuevo)

Archivo nuevo `Movement/3D/RigidbodyMotor3D.cs`:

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

**Cómo funciona (modelo "autoritativo"):**

1. `Mover3D`, `Jumper` y `Dasher` escriben `PlanarVelocity` y `VerticalVelocity` en `Update`.
2. En `FixedUpdate`, el motor añade gravedad o pegado al suelo y **escribe la velocidad completa** en el Rigidbody.
3. La física mueve el cuerpo y resuelve colisiones.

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

**No pongas `CharacterController` ni `Motor3D` en el mismo objeto.** Y quita `RigidbodyMover3D`.

### 5.5 `Mover3D`, versión 2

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

**Qué cambió:**

| Cambio | Motivo |
| --- | --- |
| `IMotor3D motor` obtenido con `GetComponent<IMotor3D>()` en `Awake` | Ya no se arrastra a mano ni depende de la clase concreta. Los campos `[SerializeField] Motor3D motor` desaparecen |
| Cámara resuelta en `Start` | `Camera.main` se consulta una vez y se avisa si falta (hallazgo 6) |
| `MovementModifiers` opcional | Permite lentitudes y aceleraciones sin tocar el `MovementConfig` |

> **`GetComponent<IMotor3D>()`** funciona con interfaces. Los tres componentes (`Mover3D`, `Jumper`, `Dasher`) y el motor deben estar en el **mismo GameObject** (el Player).

### 5.6 `Jumper` y `Dasher`, versión 2

**`Jumper`:** solo cambian el campo y el `Awake`. Todo lo demás (timers, fórmula, eventos) queda igual.

```csharp
// ANTES
[SerializeField] Motor3D motor;

// DESPUÉS
IMotor3D motor;

void Awake() => motor = GetComponent<IMotor3D>();
```

Los usos `motor.IsGrounded`, `motor.VerticalVelocity` siguen compilando sin cambios, porque están en la interfaz.

**`Dasher`:** cambia el campo, usa bloqueos por dueño, la dirección de **mirada** y permite cancelarse.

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

| Cambio | Motivo |
| --- | --- |
| `AddPlanarLock(this)` / `RemovePlanarLock(this)` | Bloqueo por dueño (hallazgo 4) |
| `facing` | En 3ª persona el raíz no rota; la dirección de mirada es la del `Visual` (hallazgo 5) |
| `Cancel()` público | Un sistema de combate puede interrumpir el dash al aturdir |
| `OnDisable` llama a `Cancel()` | Si el componente se desactiva a mitad, el personaje no queda bloqueado para siempre |
| `motor?.RemovePlanarLock(this)` | `?.` evita error si el motor no existe |

### 5.7 `MovementModifiers` (opcional, lo usa `Mover3D`)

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

### 5.8 Migración paso a paso

**Si usas CharacterController (lo recomendado por defecto):**

1. Crea `IMotor3D.cs` y `LockSet.cs` en `Movement/Common/`.
2. Reemplaza `Motor3D.cs` por la versión 2.
3. Actualiza `Mover3D`, `Jumper` y `Dasher`.
4. En el Player, en cada uno de ellos **desaparece** el campo `Motor`; no hay que arrastrar nada.
5. Prueba la lista de la sección 9.

**Si pasas a Rigidbody:**

1. Haz los pasos 1 a 3 de arriba.
2. En el Player: quita `CharacterController`, `Motor3D` y `RigidbodyMover3D`.
3. Añade `Rigidbody`, `CapsuleCollider` (con Physic Material de fricción 0) y `RigidbodyMotor3D`.
4. Arrastra `Config` y `Ground` en `RigidbodyMotor3D` (el `Reset` suele rellenar `Ground` solo).
5. `Mover3D`, `Jumper`, `Dasher` no se tocan: encuentran el motor por sí solos.
6. Prueba la lista de la sección 9, especialmente **techo**, **rampa en reposo** y **pared**.

**Pruebas que confirman que el desacople funciona:** el mismo `Jumper` y el mismo `Dasher` funcionan con ambos motores, sin cambiar una línea.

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

---

## Anexo A: archivos del módulo tras la migración

```
_Framework/Core/
  IKnockbackable.cs                    (nuevo)

_Framework/Movement/                   (refs: Framework.Core, Framework.Input)
  Common/
    MovementConfig.cs
    IMotor3D.cs                        (nuevo)
    LockSet.cs                         (nuevo)
    MovementModifiers.cs               (nuevo)
  3D/
    GroundCheck.cs
    Motor3D.cs                         (versión 2)
    RigidbodyMotor3D.cs                (nuevo; sustituye a RigidbodyMover3D)
    Mover3D.cs                         (versión 2)
    Jumper.cs                          (versión 2)
    Dasher.cs                          (versión 2)
    KnockbackReceiver.cs               (nuevo)
    CharacterPusher.cs                 (nuevo, opcional)
    MovementDebugHUD.cs                (nuevo, opcional)
  2D/                                  (sin cambios)

_Game/
  Combat/...                           (MeleeAttack, StunnedState, armas)
```

**`RigidbodyMover3D.cs` se puede borrar** cuando `RigidbodyMotor3D` te funcione (o déjalo como referencia, pero no lo uses con el motor nuevo).

**Referencias de assembly:** no hacen falta nuevas. `Framework.Movement` ya referencia `Framework.Core` (para `IKnockbackable`) y `Framework.Input` (para `InputReader`).

## Anexo B: elementos nuevos que aparecen en este documento

| Elemento | Qué es |
| --- | --- |
| `[DefaultExecutionOrder(n)]` | Atributo: un número menor se ejecuta antes que uno mayor, entre scripts de la escena |
| `void Reset()` | Método especial del editor: se llama al añadir el componente o pulsar *Reset* en el menú. Sirve para autocompletar referencias |
| `CollisionFlags` | Bandera (enum de bits) que devuelve `CharacterController.Move`: `Above`, `Below`, `Sides` |
| `OnControllerColliderHit` | Mensaje que Unity envía cuando el `CharacterController` choca al moverse |
| Método de extensión (`this IMotor3D motor`) | Añade un método a un tipo (o interfaz) sin modificarlo |
| `GetComponent<IMotor3D>()` | `GetComponent` también funciona con interfaces |
| `HashSet<object>` | Conjunto sin repetidos. Aquí guarda los "dueños" de bloqueos |
| `Dictionary<object, float>` | Tabla de dueño → multiplicador |
| `rb.interpolation` | Suaviza el movimiento visual del Rigidbody entre pasos de física |
| `rb.collisionDetectionMode` (Continuous) | Evita atravesar colliders a alta velocidad |
| `rb.freezeRotation` | Impide que la física gire el cuerpo |
| Physic Material (Friction Combine = Minimum) | Material de fricción del collider; con Minimum gana el valor más bajo, y 0 evita pegarse a las paredes |
| `IEnumerator` / `StartCoroutine` / `StopCoroutine` | Corrutinas |
| `Animator.StringToHash` | Convierte el nombre de un parámetro del Animator en un número |
| `OnGUI` / `GUILayout` | Interfaz inmediata para depuración |
| `?.` en `motor?.RemovePlanarLock(this)` | Llama solo si `motor` no es `null` |

## Anexo C: lista de comprobación antes de dar por bueno el movimiento

- [ ] `IMotor3D`, `LockSet` y la versión 2 de `Motor3D`, `Mover3D`, `Jumper` y `Dasher` compilan sin errores.
- [ ] El Player tiene **un solo** motor.
- [ ] Todas las pruebas de la sección 9.2 pasan con el motor que usas.
- [ ] Si usas ambos motores, probaste la prueba 16.
- [ ] Todo sistema que bloquea o modifica limpia en `OnDisable`.
- [ ] Ningún sistema fuera del motor llama a `controller.Move()` ni escribe `rb.linearVelocity`.
- [ ] Sabes explicar, con tus palabras, por qué `Jumper` ya no sabe qué motor hay debajo.