# Cinemachine y cámaras: guía de referencia

**Contenido:** cómo está montado el sistema de cámaras, qué hace cada pieza, las tres cámaras implementadas (1ª persona, 3ª persona con colisión y 2D), una revisión con los problemas que encontré, mejoras con código, mejoras futuras y los puntos que hay que entender bien.

> **Alcance.** Revisé a mano el código del módulo (`LookRotator`, `CameraRigSwitcher`, `CursorStateSwitcher`) y sus pasos de montaje. Los componentes y propiedades de Cinemachine que cito los contrasté con la documentación oficial de **Cinemachine 3.1** (la versión 3.x es la que usa el namespace `Unity.Cinemachine`; comprueba la tuya en *Package Manager*). **No pude compilar ni ejecutar nada en Unity**, así que el código nuevo de este documento no está probado: usa la lista de pruebas de la sección 9. Los nombres exactos de las casillas del Inspector pueden variar un poco entre versiones 3.x.
> 
> **Namespace de Input:** tu proyecto usa `Framework.Input`, y el código de este documento también.

---

## 0. Resumen

- **La base está bien planteada.** La idea de que **el jugador no mueve la cámara, mueve un pivote, y Cinemachine sigue al pivote** es correcta, y permite cambiar de estilo de cámara sin tocar el movimiento.
- **El problema principal es el cambio entre cámaras.** `CameraRigSwitcher` cambia la prioridad de las cámaras virtuales y activa/desactiva los `LookRotator`, pero **no pasa la orientación** de uno al otro. Al cambiar de 1ª a 3ª persona (o al revés), la cámara que entra mira hacia donde estaba la última vez que se usó, y se ve un salto brusco.
- **Cuatro mejoras de robustez** más: orden de ejecución entre `LookRotator` y el Brain, sensibilidad y eje Y invertido, la velocidad del stick con `timeScale`, y el cursor en escenas sin `GameFlow`.
- **Se pueden añadir sin tocar el movimiento** (sección 6): sacudida de cámara, cambios de FOV al correr o hacer dash, cámara de apuntado, cámaras de zona y cámaras cinemáticas. Todas siguen el mismo patrón del proyecto: eventos y **estado por dueño**.

---

## 1. Revisión del módulo

### 1.1 Lo que está bien (verificado)

| Punto | Por qué está bien |
| --- | --- |
| El `LookRotator` gira un **objeto**, no la cámara | Cinemachine decide cómo seguirlo. Cambiar de 1ª a 3ª persona es cambiar la cámara virtual, no el control |
| `yaw` y `pitch` se acumulan en variables y se **reescriben** al transform | Evita deriva de ángulos y el gimbal lock |
| `Mathf.Clamp` del pitch | No da la "vuelta de campana" |
| Ratón por *delta* y stick por *velocidad × tiempo* (`LookFromGamepad`) | El ratón ya viene como desplazamiento por frame; el stick necesita multiplicarse por el tiempo |
| Prioridades con `PrioritySettings` | Es la forma en que Cinemachine 3 decide la cámara activa |
| `CameraTarget` cuelga del Player raíz que **no rota** | En 3ª persona el modelo gira y la cámara no se arrastra con él |
| `CursorStateSwitcher` reacciona a un **evento** | El cursor se libera solo en pausa y diálogos sin conocer a `GameFlow` ni al diálogo |
| La capa `Player` excluida del filtro de colisión de la cámara | La cámara no se "choca" con el propio personaje |

### 1.2 Hallazgos y correcciones

| # | Gravedad | Hallazgo | Por qué importa | Dónde se arregla |
| --- | --- | --- | --- | --- |
| 1 | **Media** | Al cambiar de modo no se transfiere `yaw`/`pitch` al `LookRotator` que entra | La cámara salta a una orientación antigua en el cambio | Secciones 5.2 y 6.2 |
| 2 | **Media** | `LookRotator` solo lee los ángulos iniciales en `Start` | Una vez re-activado, conserva ángulos viejos | Sección 6.1 (`Awake` + `SetAngles`) |
| 3 | **Media-baja** | `LookRotator` gira el pivote en `LateUpdate`, pero el orden respecto al `CinemachineBrain` no está garantizado | Si el Brain actualiza antes, la cámara va **un frame tarde** respecto al input | Sección 6.1 (`DefaultExecutionOrder`) |
| 4 | **Baja** | El stick usa `Time.deltaTime` (afectado por `timeScale`) y el ratón no | En cámara lenta el stick gira más despacio y el ratón no: sensación inconsistente | Sección 6.1 (`unscaledDeltaTime`) |
| 5 | **Baja** | Sin sensibilidad ajustable en juego ni eje Y invertido | Accesibilidad y comodidad básica | Sección 6.1 |
| 6 | **Baja** | `CursorStateSwitcher` solo actúa cuando llega un `GameplayInputChanged` | En una escena sin `GameFlow` el cursor nunca se bloquea | Sección 3.3 |
| 7 | **Baja** | El `Default Blend` del Brain suele ser lento (varios segundos) | Cambiar de cámara se siente como un travelling | Sección 5.3 |
| 8 | **Info** | En 1ª persona se oculta el modelo con `SetActive(false)` | El jugador pierde su sombra. Algunos juegos prefieren "solo sombras" | Sección 7 |
| 9 | **Info** | Prioridades fijas (20 y 0) | Si añades cámaras cinemáticas o de zona, necesitas rangos reservados | Sección 5.4 |
| 10 | **Info** | El rig 2D asume `Rigidbody2D` con interpolación | Sin interpolación, la cámara tiembla | Sección 4.3 |

---

## 2. Cómo funciona el sistema

### 2.1 El modelo mental en una imagen

```
INTENCIÓN (input)      PIVOTES (el mundo)          CÁMARAS VIRTUALES        CÁMARA REAL
                                                    (no renderizan nada)
InputReader.Look ──►  LookRotator ──► CameraPivot ──► CM_FirstPerson ─┐
                                      CameraTarget ─► CM_ThirdPerson ─┼─► CinemachineBrain ──► Main Camera
Player 2D (posición) ─────────────────────────────► CM_Follow2D ─────┘     (elige y mezcla)
                                                          ▲
                                          CameraRigSwitcher decide cuál tiene mayor Priority
```

Las tres ideas que sostienen todo:

1. **La cámara real (`Main Camera`) no tiene lógica.** Solo lleva un `CinemachineBrain`.
2. **Las cámaras virtuales (`CinemachineCamera`) describen cómo debería estar la cámara.** Cada una sigue un objetivo con su propio comportamiento.
3. **El Brain elige la cámara virtual con mayor prioridad y mueve la cámara real hacia ella**, mezclando suavemente si hay un cambio.

### 2.2 Las piezas de Cinemachine que usamos

| Pieza | Qué es | Dónde está en nuestro proyecto |
| --- | --- | --- |
| **`CinemachineBrain`** | Componente de la cámara real. Elige la cámara virtual activa y hace las transiciones | `Main Camera` |
| **`CinemachineCamera`** | La cámara virtual. Tiene un **Tracking Target** (qué sigue), un **Position Control** (cómo se coloca) y un **Rotation Control** (cómo se orienta) | `CM_FirstPerson`, `CM_ThirdPerson`, `CM_Follow2D` |
| **Position Control** | Comportamiento que calcula la posición: `Hard Lock To Target`, `Third Person Follow`, `Position Composer`, `Follow`, `Orbital Follow`... | Dentro de cada `CinemachineCamera` |
| **Rotation Control** | Comportamiento que calcula la rotación: `Rotate With Follow Target`, `Rotation Composer`, `Pan Tilt`... | Dentro de cada `CinemachineCamera` |
| **Extensiones** | Módulos que modifican el resultado final: `Confiner 2D`, `Deoccluder`, `Decollider`, `Impulse Listener`, `Camera Offset`... | Se añaden a una `CinemachineCamera` con *Add Extension* |
| **Priority** | Número que decide qué cámara virtual manda | Lo escribe `CameraRigSwitcher` |

### 2.3 Qué pasa en cada frame

```
1. Input System dispara eventos y actualiza InputReader.Look
2. Update: Mover3D, Jumper, Dasher...  → mueven al personaje
3. LateUpdate: LookRotator gira CameraPivot / CameraTarget con el input de mirar
4. LateUpdate: CinemachineBrain (Update Method: Smart Update)
     a) calcula la posición/rotación de la cámara virtual activa
     b) si hay cambio de cámara, mezcla entre la anterior y la nueva
     c) coloca la Main Camera
5. Unity renderiza
```

**Smart Update** significa que el Brain actualiza cada cámara virtual en el momento adecuado según **cómo se mueve su objetivo** (por ejemplo, en `Update` para un `CharacterController`, o ajustado a la interpolación del Rigidbody). Es el valor recomendado y conviene dejarlo así.

**El punto delicado es el paso 3 frente al 4:** `LookRotator` debe girar el pivote **antes** de que el Brain calcule la cámara. Si el orden se invierte, la cámara llega un frame tarde. Se arregla en la sección 6.1.

### 2.4 Quién es dueño de qué

| Dato | Lo escribe | Lo lee | Notas |
| --- | --- | --- | --- |
| `yaw` y `pitch` | `LookRotator` | `LookRotator`, `CameraRigSwitcher` | El ángulo "verdadero" de la cámara. Los transforms se derivan de él |
| Rotación de `CameraPivot` / `CameraTarget` | `LookRotator` | Cámaras virtuales | Solo `LookRotator` los gira |
| Rotación del Player raíz (1ª persona) | `LookRotator` | `Mover3D` (indirectamente por la cámara) | En 3ª persona **no** rota |
| `Priority` de cada cámara virtual | `CameraRigSwitcher` (y overrides) | `CinemachineBrain` | Nadie más debe escribirlo |
| Posición de la `Main Camera` | `CinemachineBrain` | Todos (`Mover3D` usa su `forward`) | **No la muevas a mano** |
| Estado del cursor | `CursorStateSwitcher` | Unity | Un solo dueño |

La regla es la misma que en movimiento: **un solo escritor por cada dato**.

---

## 3. Los componentes del módulo, uno por uno

### 3.1 `LookRotator`

**Qué hace:** convierte el input de mirar (`InputReader.Look`) en dos ángulos (`yaw` y `pitch`) y los aplica a uno o dos objetos.

**Lee:** `input.Look`, `input.LookFromGamepad`. **Escribe:** la rotación de `yawTarget` y `pitchTarget`.

**Los dos modos de uso:**

| Modo | `yawTarget` | `pitchTarget` | Qué ocurre |
| --- | --- | --- | --- |
| **1ª persona** | El **Player raíz** | `CameraPivot` (hijo, a la altura de la cabeza) | El cuerpo gira en horizontal y la "cabeza" en vertical. El movimiento (relativo a la cámara) sigue hacia donde miras |
| **3ª persona** | `CameraTarget` | `CameraTarget` (**el mismo**) | Un solo objeto orbita en los dos ejes. El Player raíz no gira |

**Se puede modificar:** sensibilidad (ratón y stick por separado), eje Y invertido, límites de pitch, suavizado del giro, y límites de yaw (cámaras que no pueden dar la vuelta completa).

**Cuidado:**

- Si `yawTarget` y `pitchTarget` son distintos pero el pitch gira un objeto que **no es hijo** del que gira en yaw, la cámara no se comporta como esperas. En 1ª persona, `CameraPivot` **tiene que ser hijo** del Player.
- En 3ª persona, `CameraTarget` debe colgar de un objeto que **no rote** (el Player raíz, no el `Visual`).
- La sensibilidad del ratón depende de los píxeles de delta, no del tiempo: **no la multipliques por `deltaTime`**.

### 3.2 `CameraRigSwitcher`

**Qué hace:** pone una prioridad alta (20) a la cámara virtual del modo elegido y 0 a las demás, activa solo el `LookRotator` de ese modo y oculta el modelo del jugador en 1ª persona.

**Lee:** el modo pedido (`Switch(modo)`). **Escribe:** `Priority` de las cámaras virtuales, `enabled` de los `LookRotator`, `SetActive` del modelo.

**Se puede modificar:** número y tipo de modos (apuntar, cinemática, lock-on), transferir la orientación entre modos (sección 6.2), publicar un evento al cambiar, y los tiempos de transición (en el Brain, no aquí).

**Cuidado:**

- No transfiere `yaw`/`pitch` (hallazgo 1).
- Usa prioridades 20 y 0: si añades otras cámaras con prioridades propias, mantén los rangos separados (sección 5.4).
- El modo `Follow2D` no tiene `LookRotator`: es normal que esos campos queden vacíos.

### 3.3 `CursorStateSwitcher`

**Qué hace:** bloquea el cursor y lo oculta cuando el input de gameplay está activo; lo libera cuando se desactiva (pausa, menú, diálogo).

**Lee:** el evento `GameplayInputChanged` (lo publica `InputReader`). **Escribe:** `Cursor.lockState` y `Cursor.visible`.

**Cuidado:**

- **No actúa hasta que llega el primer evento.** En una escena de prueba sin `GameFlow`, el cursor no se bloquea. Para probar, puedes llamar a `input.EnableGameplay()` desde un script de prueba.
- **Quirk del editor:** en el Editor de Unity, pulsar **Esc** libera el cursor por sí mismo. Haz clic de nuevo en la vista Game para recuperarlo. No es un fallo del código.
- Con el cursor bloqueado, la UI no recibe clics del ratón; por eso los menús y diálogos deben navegarse también con teclado/mando (`firstSelected`).

### 3.4 `CinemachineBrain` (en la `Main Camera`)

**Qué hace:** elige y mezcla las cámaras virtuales. Es el único que mueve la cámara real.

**Propiedades que importan:**

| Propiedad | Qué hace | Recomendación |
| --- | --- | --- |
| **Update Method** | Cuándo actualiza las cámaras virtuales | **Smart Update** (por defecto). No lo cambies sin motivo |
| **Blend Update Method** | Cuándo resuelve las mezclas | Déjalo por defecto. `Fixed Update` solo si usas `FixedUpdate` y ves tirones al mezclar |
| **Default Blend** | Cómo se mezcla entre dos cámaras si no hay otra regla | Ajústalo a algo corto (0.3 a 0.6 s) |
| **Custom Blends** | Un asset con mezclas específicas entre pares de cámaras | Útil para que 1ª↔3ª persona sea rápido y una cinemática sea lenta |
| **Ignore Time Scale** | Hace que las cámaras respondan en tiempo real aunque `timeScale` sea 0 o bajo | Actívalo si quieres cámara animada durante la pausa |

### 3.5 Los pivotes del Player

```
Player                  ← no rota en 3ª persona
├─ Visual               ← rota hacia donde camina (3ª persona)
├─ CameraTarget         ← 3ª persona: lo gira LookRotator (yaw y pitch en el mismo objeto)
└─ CameraPivot          ← 1ª persona: hijo del Player, a la altura de la cabeza
```

**Idea clave:** estos objetos son los **puntos de anclaje de las cámaras**, y solo `LookRotator` los gira. Si mañana quieres una cámara con otra altura (agacharse, montura), mueves el pivote, no la cámara.

---

## 4. Las cámaras implementadas

Hay tres rigs. Cada uno es una `CinemachineCamera` con un **Position Control** y un **Rotation Control**. Para cada uno: qué hace, cómo se monta, qué se puede ajustar y qué cuidar.

### 4.1 Rig 1: Primera persona (`CM_FirstPerson`)

**Idea:** la cámara está **pegada** a la cabeza del personaje y mira hacia donde mira el pivote. No hay suavizado: lo que gira el `LookRotator` es lo que se ve.

| Ajuste | Valor |
| --- | --- |
| **Tracking Target** | `CameraPivot` (hijo del Player, a ≈ 1.6 m) |
| **Position Control** | `Hard Lock To Target` (la cámara está exactamente en el pivote) |
| **Rotation Control** | `Rotate With Follow Target` (copia la rotación del pivote) |
| **Lens → Field of View** | 70 a 80 |
| `LookRotator` | **Yaw Target** = Player raíz; **Pitch Target** = `CameraPivot` |
| `Mover3D → Rotate Target` | Vacío, o el `Visual` (que estará oculto) |

**Cómo se comporta:**

- El **cuerpo** gira en horizontal (yaw sobre el Player raíz) y la **cabeza** en vertical (pitch sobre `CameraPivot`).
- `Mover3D` mueve relativo a la cámara real, que mira hacia donde mira el cuerpo, así que "adelante" es siempre hacia donde miras.

**Qué se puede ajustar:**

- **FOV:** más alto = más sensación de velocidad, pero distorsiona los bordes.
- **Altura de `CameraPivot`:** la altura de los ojos. Para agacharse, baja el pivote (con una interpolación, no de golpe).
- **Balanceo al caminar (head bob):** se hace moviendo `CameraPivot` en un componente aparte, o con una extensión de ruido.
- **Near Clip Plane:** si ves el interior del modelo o las paredes cortadas muy cerca, sube un poco el *Near* (0.1 a 0.3).

**Cuidado:**

- El `Visual` debe estar oculto (lo hace `CameraRigSwitcher`) o verás el interior del modelo.
- No hay colisión de cámara: con paredes muy cercanas el plano de corte puede atravesarlas. Se suaviza con el Near Clip y colliders algo más anchos.
- `CameraPivot` **debe ser hijo** del Player para que el yaw del cuerpo lo arrastre.

### 4.2 Rig 2: Tercera persona con colisión (`CM_ThirdPerson`)

**Idea:** la cámara está detrás y a un lado del personaje, a cierta distancia, orbitando el `CameraTarget`. El **Position Control** `Third Person Follow` hace de "mini-rig" con tres puntos (origen, hombro y mano) y la cámara colgada detrás de la mano; además trae su **propia resolución de colisiones**.

| Ajuste | Valor de partida |
| --- | --- |
| **Tracking Target** | `CameraTarget` (a ≈ 1.6 m, hijo del Player raíz) |
| **Position Control** | `Third Person Follow` |
| **Rotation Control** | `Rotate With Follow Target` |
| **Camera Distance** | 3.5 a 5 |
| **Shoulder Offset** | (0.5, -0.4, 0) |
| **Vertical Arm Length** | ≈ 0.4 |
| **Camera Side** | 1 (hombro derecho), 0 (izquierdo), 0.5 (centrada) |
| **Damping** | Pequeño en X/Y/Z (por ejemplo 0.1, 0.3, 0.2) |
| **Camera Collision Filter** | Todas las capas **menos** `Player` |
| **Camera Radius** | ≈ 0.2 |
| **Damping Into / From Collision** | 0.1 a 0.3 (entrar) / 0.5 a 1 (salir) |
| `LookRotator` | **Yaw Target** y **Pitch Target** = `CameraTarget` (**el mismo**) |
| `Mover3D → Rotate Target` | `Visual` |

**Qué hace cada ajuste:**

| Ajuste | Efecto |
| --- | --- |
| **Shoulder Offset** | Desplaza al personaje en el encuadre. X = hacia el lado, Y = arriba/abajo, Z = adelante/atrás |
| **Vertical Arm Length** | Cuánto "sube" el brazo desde el hombro: cambia la inclinación con la que la cámara ve al personaje |
| **Camera Side** | De qué lado del personaje está la cámara (0 a 1). Se puede cambiar por código para alternar de hombro |
| **Camera Distance** | A cuánta distancia del personaje queda |
| **Damping** | Qué tan "pesada" es la cámara al seguir. Cero = pegada; alto = con retraso |
| **Camera Collision Filter / Camera Radius** | Qué capas cuentan como pared y el grosor de la esfera con la que se comprueba |
| **Damping Into / From Collision** | Qué tan rápido se acerca cuando hay una pared y qué tan rápido vuelve a su sitio |

**Qué se puede ajustar o añadir:**

- **Hombro alternable:** cambiar `Camera Side` en ejecución con una pulsación (requiere referenciar el componente desde un script propio).
- **Cámara más estricta con las paredes:** añadir la extensión **Cinemachine Deoccluder** (mantiene la línea de visión al objetivo) o **Cinemachine Decollider** (saca a la cámara de dentro de los objetos). Ambas necesitan que los obstáculos tengan colliders y tienen un coste de rendimiento.
- **Distancia dinámica:** acercar la cámara en interiores, alejarla al correr.

**Cuidado:**

- La capa `Player` **debe quedar fuera** de `Camera Collision Filter`, o la cámara se choca con el propio personaje y se acerca sin motivo.
- `CameraTarget` debe colgar de un objeto que **no rote** (el Player raíz, no el `Visual`), o la cámara se arrastra al girar el modelo.
- Si los pivotes o el origen del Player no están en las alturas esperadas, el encuadre sale desplazado.

### 4.3 Rig 3: 2D con look-ahead (`CM_Follow2D`)

**Idea:** cámara ortográfica que sigue al jugador y **se adelanta un poco hacia donde se mueve**, con una zona muerta donde el jugador puede moverse sin que la cámara reaccione. Se limita al mapa con un `Confiner 2D`.

| Ajuste | Valor de partida |
| --- | --- |
| **Tracking Target** | El Player 2D |
| **Position Control** | `Position Composer` |
| **Rotation Control** | `None` |
| **Lookahead Time** | ≈ 0.3 s |
| **Lookahead Smoothing** | ≈ 10 |
| **Lookahead Ignore Y** | Activado en plataformas (la cámara no se adelanta al saltar) |
| **Damping** | Algo más alto en Y que en X |
| **Dead Zone** | Pequeña (0.1 a 0.2) |
| **Main Camera → Projection** | **Orthographic** |
| **Extensión** | `Cinemachine Confiner 2D` con un `PolygonCollider2D` como **Bounding Shape 2D** |

**Qué hace cada ajuste:**

| Ajuste | Efecto |
| --- | --- |
| **Lookahead Time** | Cinemachine estima dónde estará el objetivo dentro de esos segundos y se adelanta hacia ahí |
| **Lookahead Smoothing** | Qué tan suave es ese adelanto (más alto = menos nervioso) |
| **Dead Zone** | Región del encuadre donde el objetivo se mueve sin que la cámara reaccione |
| **Soft zone / Damping** | Si el objetivo entra en la zona blanda, la cámara lo devuelve a la zona muerta con el retraso del Damping |
| **Hard Limits** | Límite absoluto: el objetivo nunca sale de esa región |
| **Screen Position** | Dónde del encuadre se coloca el objetivo (por ejemplo, un poco por debajo del centro para ver más arriba) |
| **Confiner 2D** | Impide que la cámara enseñe fuera del área definida por el collider |

**Qué se puede ajustar o añadir:**

- **Orthographic Size** de la cámara: cuánta pantalla se ve.
- **Pixel-perfect:** si el juego es de píxeles, añade el componente de pixel perfect de la cámara 2D de Unity, y evita valores de damping que produzcan posiciones fraccionarias.
- **Zonas con encuadres distintos:** un `Confiner 2D` por sala, intercambiando cámaras (sección 6.5).
- **Zoom por situación:** cambiar el `Orthographic Size` con un componente similar a `CameraFov` (sección 6.4).

**Cuidado:**

- **El `Rigidbody2D` del jugador necesita `Interpolate`.** Sin interpolación la cámara tiembla, porque la física se actualiza a otra frecuencia que el render.
- Cuando cambie el `PolygonCollider2D` del `Confiner 2D` (o su forma en ejecución), la caché interna del confiner debe invalidarse. Búscalo en la API de tu versión (la propiedad suele llamarse `InvalidateBoundingShapeCache`).
- Usar `Lookahead` con un personaje que se mueve por `transform` o por `Rigidbody2D` funciona porque Cinemachine estima el movimiento del objetivo; si el objetivo se teletransporta, hay un salto de la estimación (ver sección 7).

### 4.4 Decisión de diseño: `LookRotator` propio o los controles de Cinemachine

Cinemachine trae su propia forma de mirar con el input: **Orbital Follow** (cámara en una esfera o en tres órbitas alrededor del objetivo) combinado con **Input Axis Controller** (lee un input y mueve los ejes de la cámara). Tu módulo usa un `LookRotator` propio. Comparación:

| Aspecto | `LookRotator` propio (lo actual) | Orbital Follow + Input Axis Controller |
| --- | --- | --- |
| Fuente de input | Tu `InputReader` (un solo wrapper para todo) | Una `InputActionReference` al asset de acciones, **fuera** de tu wrapper |
| Desactivar al pausar o en diálogos | Automático (el gameplay input se desactiva) | Hay que desactivar el componente a mano |
| Girar el cuerpo del jugador (1ª persona) | Sí, en el mismo script | No es su función: habría que copiar el yaw al cuerpo |
| Recentrado automático, ganancia por dispositivo | Hay que escribirlo | Viene incluido |
| Órbitas con radios distintos (arriba/medio/abajo) | Hay que escribirlo | Viene incluido |
| Dependencia | Código propio, fácil de entender | Más opciones, más cosas que aprender |
| Para jam | **Recomendado**: simple y coherente | Si quieres un orbital "de catálogo" rápido |

**Recomendación:** mantener el `LookRotator`, con las mejoras de la sección 6.1. Pasa a Orbital Follow solo si necesitas recentrado automático o órbitas de tres radios, y asume que tendrás que gestionar a mano la activación del input.

---

## 5. Cambiar entre cámaras

### 5.1 Cómo decide el Brain

El Brain activa la cámara virtual con mayor **Priority**. Cuando cambia la ganadora, **mezcla** entre la saliente y la entrante durante un tiempo.

```
Priority:  CM_ThirdPerson = 20,  CM_FirstPerson = 0
     ──► se pide primera persona: CM_FirstPerson = 20,  CM_ThirdPerson = 0
     ──► el Brain mezcla visualmente durante el tiempo del blend
```

### 5.2 El problema de la orientación (hallazgo 1)

Cada modo tiene su propio `LookRotator`, con sus propios `yaw` y `pitch`. Al cambiar:

1. Se desactiva el `LookRotator` saliente (conserva sus ángulos, pero ya no actúa).
2. Se activa el entrante, que **mantiene los ángulos que tenía la última vez** (o los iniciales).
3. La cámara virtual entrante apunta a un lugar distinto al que estabas mirando, y el jugador ve un giro brusco.

**Solución:** al cambiar, copiar `yaw` y `pitch` del saliente al entrante **antes** de activarlo. Está en las secciones 6.1 (`SetAngles`) y 6.2 (`CameraRigSwitcher` v2).

### 5.3 El tiempo de transición

El tiempo y la forma de la mezcla se configuran **en el Brain**, no en el `CameraRigSwitcher`:

- **Default Blend:** la mezcla por defecto entre cualquier par de cámaras. Suele venir lenta; ponla corta (0.3 a 0.6 s).
- **Custom Blends:** un asset (*Create Asset* desde el Brain) con reglas para pares concretos. Ejemplo:

| De | A | Estilo | Tiempo |
| --- | --- | --- | --- |
| Cualquiera | `CM_FirstPerson` | Ease In Out | 0.25 s |
| `CM_FirstPerson` | `CM_ThirdPerson` | Ease In Out | 0.4 s |
| Cualquiera | Cámara cinemática | Ease In Out | 1.5 s |
| Cinemática | Cualquiera | Cut (corte seco) | 0 s |

**Consejo:** un corte seco (`Cut`) funciona mejor que una mezcla corta cuando el cambio de cámara cambia también el control del jugador (por ejemplo, entrar en un diálogo con encuadre propio).

### 5.4 Reservar rangos de prioridad

Si vas a tener más cámaras (apuntar, zonas, cinemáticas), decide **rangos fijos** desde el principio:

| Rango | Uso | Quién lo escribe |
| --- | --- | --- |
| 0 | Cámaras inactivas | `CameraRigSwitcher` |
| 20 | Cámara del modo de juego activo | `CameraRigSwitcher` |
| 25 | Cámaras de zona (sección 6.5) | `CameraZone` |
| 30 | Overrides y cinemáticas (sección 6.6) | `CameraOverride` |

**Por qué:** si dos sistemas escriben prioridades en el mismo rango, el resultado depende del orden, y es difícil de depurar. Cada rango tiene **un dueño**.

---

## 6. Mejoras listas para añadir (con código)

Todas siguen el mismo patrón que el resto del framework: **un solo dueño por dato**, **eventos** entre módulos y **estado por dueño** cuando varios sistemas pueden actuar a la vez. Ninguna toca el sistema de movimiento.

### 6.1 `LookRotator` versión 2

Corrige los hallazgos 2, 3, 4 y 5.

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.CameraRig
{
    // Corre ANTES que el CinemachineBrain: la cámara usa el ángulo de este mismo frame
    [DefaultExecutionOrder(-100)]
    public class LookRotator : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] Transform yawTarget;     // gira en horizontal
        [SerializeField] Transform pitchTarget;   // gira en vertical (puede ser el mismo)
        [SerializeField] float mouseSensitivity = 0.12f;   // grados por unidad de delta
        [SerializeField] float stickSensitivity = 150f;    // grados por segundo
        [SerializeField] bool invertY;
        [SerializeField] float minPitch = -80f;
        [SerializeField] float maxPitch = 80f;

        float yaw;
        float pitch;

        public float Yaw => yaw;
        public float Pitch => pitch;

        // Para un menú de opciones: estas propiedades se pueden cambiar en ejecución
        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Max(0f, value);
        }

        public bool InvertY
        {
            get => invertY;
            set => invertY = value;
        }

        // Awake (y no Start): corre aunque el componente esté desactivado, y antes
        // de cualquier SetAngles que llegue desde CameraRigSwitcher
        void Awake()
        {
            yaw = yawTarget.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, pitchTarget.eulerAngles.x);
        }

        // Para transferir la orientación de otro LookRotator (cambio de cámara)
        public void SetAngles(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
            Apply();
        }

        void LateUpdate()
        {
            Vector2 look = input.Look;

            // unscaledDeltaTime: el stick no se frena en cámara lenta, igual que el ratón
            float scale = input.LookFromGamepad
                ? stickSensitivity * Time.unscaledDeltaTime
                : mouseSensitivity;

            float ySign = invertY ? 1f : -1f;

            yaw += look.x * scale;
            pitch = Mathf.Clamp(pitch + ySign * look.y * scale, minPitch, maxPitch);

            Apply();
        }

        void Apply()
        {
            if (yawTarget == pitchTarget)
            {
                // 3ª persona: un objeto orbita en los dos ejes
                yawTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            else
            {
                // 1ª persona: el cuerpo gira en horizontal, la cabeza en vertical
                yawTarget.rotation = Quaternion.Euler(0f, yaw, 0f);
                pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }
    }
}
```

| Cambio | Motivo |
| --- | --- |
| `[DefaultExecutionOrder(-100)]` | Un número menor corre antes. El pivote ya está girado cuando el Brain calcula la cámara (hallazgo 3) |
| `Awake` en lugar de `Start` | `Awake` corre una sola vez aunque el componente esté desactivado, y antes de que nadie llame a `SetAngles` |
| `SetAngles` + `Yaw`/`Pitch` públicos | Permiten pasar la orientación entre cámaras |
| `Time.unscaledDeltaTime` | El stick y el ratón se comportan igual con `timeScale` ≠ 1 (hallazgo 4) |
| `MouseSensitivity` e `InvertY` con propiedades | Un menú de opciones los puede cambiar. **Guárdalos como preferencia del jugador (`PlayerPrefs` o un `ISaveable`), no escribiendo en un ScriptableObject** |

> **Importante sobre los datos:** la sensibilidad que el jugador elige es **estado**, no configuración base. Vive en el componente (y se persiste aparte). El asset de configuración sigue siendo de solo lectura en ejecución.

### 6.2 `CameraRigSwitcher` versión 2

Corrige el hallazgo 1 y generaliza el sistema: una **lista de modos** en lugar de tres campos fijos, y un evento al cambiar.

```csharp
using System;
using System.Collections.Generic;
using Framework.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    // Añade modos NUEVOS siempre al final: si los insertas en medio, los valores
    // guardados en tus escenas cambian de significado
    public enum CameraMode
    {
        FirstPerson,
        ThirdPerson,
        Follow2D,
        Aim
    }

    [Serializable]
    public class RigEntry
    {
        public CameraMode mode;
        public CinemachineCamera camera;
        public LookRotator look;                 // vacío en 2D
        public bool showPlayerVisual = true;     // desmárcalo en 1ª persona
    }

    public readonly struct CameraModeChanged
    {
        public readonly CameraMode Previous;
        public readonly CameraMode Current;

        public CameraModeChanged(CameraMode previous, CameraMode current)
        {
            Previous = previous;
            Current = current;
        }
    }

    public class CameraRigSwitcher : MonoBehaviour
    {
        [SerializeField] List<RigEntry> rigs = new();
        [SerializeField] GameObject playerVisual;
        [SerializeField] CameraMode startMode = CameraMode.ThirdPerson;

        const int ActivePriority = 20;
        const int InactivePriority = 0;

        RigEntry current;

        public CameraMode Current => current != null ? current.mode : startMode;

        void Start() => Switch(startMode);

        public void Switch(CameraMode mode)
        {
            RigEntry next = rigs.Find(r => r.mode == mode);
            if (next == null)
            {
                Debug.LogWarning($"CameraRigSwitcher: no hay un rig para el modo {mode}.", this);
                return;
            }
            if (next == current) return;

            // Pasar la orientación del rig saliente al entrante (hallazgo 1)
            if (current != null && current.look != null && next.look != null)
                next.look.SetAngles(current.look.Yaw, current.look.Pitch);

            // Prioridades y LookRotators. Primero se apagan todos y luego se enciende el
            // del modo nuevo: dos rigs pueden compartir el mismo LookRotator
            foreach (RigEntry r in rigs)
            {
                SetPriority(r.camera, r == next);
                if (r.look != null) r.look.enabled = false;
            }
            if (next.look != null) next.look.enabled = true;

            if (playerVisual != null) playerVisual.SetActive(next.showPlayerVisual);

            CameraMode previous = current != null ? current.mode : mode;
            current = next;
            EventBus.Publish(new CameraModeChanged(previous, mode));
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
        [ContextMenu("Test: apuntar")]    void TestAim()   => Switch(CameraMode.Aim);
    }
}
```

**Cómo montarlo:** en `Rigs` pulsa **+** por cada modo y rellena:

| Modo | Camera | Look | Show Player Visual |
| --- | --- | --- | --- |
| `FirstPerson` | `CM_FirstPerson` | `LookRotator` de 1ª persona | **Desmarcado** |
| `ThirdPerson` | `CM_ThirdPerson` | `LookRotator` de 3ª persona | Marcado |
| `Follow2D` | `CM_Follow2D` | *(vacío)* | Marcado |
| `Aim` (opcional) | `CM_Aim` | El mismo `LookRotator` de 3ª persona | Marcado |

| Concepto | Explicación |
| --- | --- |
| `[Serializable] class RigEntry` | Una clase "de datos" que aparece como elemento editable en la lista del Inspector |
| `List<T>.Find(r => ...)` | Busca el primer elemento que cumpla la condición (lambda) |
| `readonly struct CameraModeChanged` | Evento por el `EventBus`. Otros módulos pueden escucharlo para ajustar efectos, sonido o UI |
| Nombre `RigEntry` y no `CameraRig` | Una clase con el mismo nombre que su namespace (`Framework.CameraRig`) causa ambigüedades |

### 6.3 Sacudida de cámara (Impulse)

Cinemachine trae un sistema de sacudidas en dos partes: una **fuente** (`Cinemachine Impulse Source`) que emite el impulso y un **oyente** (`Cinemachine Impulse Listener`, una extensión de la cámara virtual) que lo recibe y hace temblar la cámara.

**1. Evento en Core** (`Core/Events/CameraShakeRequested.cs`)

```csharp
namespace Framework.Core
{
    public readonly struct CameraShakeRequested
    {
        public readonly float Force;
        public CameraShakeRequested(float force) => Force = force;
    }
}
```

**2. Componente** (`CameraRig/CameraShaker.cs`)

```csharp
using Framework.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class CameraShaker : MonoBehaviour
    {
        CinemachineImpulseSource source;

        void Awake() => source = GetComponent<CinemachineImpulseSource>();

        void OnEnable()  => EventBus.Subscribe<CameraShakeRequested>(OnShake);
        void OnDisable() => EventBus.Unsubscribe<CameraShakeRequested>(OnShake);

        void OnShake(CameraShakeRequested e) => source.GenerateImpulse(e.Force);
    }
}
```

**3. Montaje:**

- Un objeto `CameraShaker` en la escena con los componentes `CinemachineImpulseSource` y `CameraShaker`. Colócalo cerca de la cámara o configura el tipo de impulso como **Uniform** (si tu versión muestra un selector de tipo), para que la distancia no atenúe el temblor.
- En **cada** `CinemachineCamera` que deba temblar: *Add Extension → Cinemachine Impulse Listener*.

**4. Uso desde cualquier sitio** (daño, aterrizaje, explosión):

```csharp
EventBus.Publish(new CameraShakeRequested(0.5f));
```

| Elemento | Qué hace |
| --- | --- |
| `GenerateImpulse(float force)` | Emite un impulso con esa fuerza. También existen versiones con un `Vector3` de velocidad, o con posición |
| Impulse Listener | Sin él, la cámara ignora el impulso. Es la causa más frecuente de "no tiembla" |
| Impulse Channel | Permite que ciertas fuentes afecten a ciertos oyentes y no a otros |

### 6.4 Cambios de FOV por dueño (correr, dash, apuntar)

Varios sistemas pueden querer cambiar el FOV a la vez. Se resuelve igual que los bloqueos del movimiento: **estado por dueño**.

**`CameraRig/CameraFov.cs`** (se añade a cada `CinemachineCamera` que lo necesite)

```csharp
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraFov : MonoBehaviour
    {
        [SerializeField] float smoothing = 12f;   // más alto = más rápido

        CinemachineCamera cam;
        float baseFov;
        float currentFov;
        readonly Dictionary<object, float> deltas = new();

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            baseFov = cam.Lens.FieldOfView;
            currentFov = baseFov;
        }

        // Cada fuente pone su propia variación (en grados) y la quita con su dueño
        public void Push(object source, float delta) => deltas[source] = delta;
        public void Pop(object source) => deltas.Remove(source);

        void LateUpdate()
        {
            float target = baseFov;
            foreach (float d in deltas.Values) target += d;

            // Suavizado independiente de los fps
            currentFov = Mathf.Lerp(currentFov, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));

            if (Mathf.Abs(cam.Lens.FieldOfView - currentFov) < 0.001f) return;

            LensSettings lens = cam.Lens;
            lens.FieldOfView = currentFov;
            cam.Lens = lens;
        }
    }
}
```

**Ejemplo de uso** (en `_Game/`, que sí puede ver `Movement` y `CameraRig`):

```csharp
using Framework.CameraRig;
using Framework.Movement;
using UnityEngine;

public class DashFovKick : MonoBehaviour
{
    [SerializeField] Dasher dasher;
    [SerializeField] CameraFov fov;
    [SerializeField] float kick = 12f;

    void Update()
    {
        if (dasher.IsDashing) fov.Push(this, kick);
        else fov.Pop(this);
    }
}
```

| Concepto | Explicación |
| --- | --- |
| `1f - Mathf.Exp(-k * dt)` | Factor de suavizado que da el mismo resultado a 30 o a 144 fps (un `Lerp` con un factor fijo no lo hace) |
| `LensSettings lens = cam.Lens; ...; cam.Lens = lens;` | `LensSettings` es un struct: se copia, se modifica y se reasigna. Funciona tanto si `Lens` es un campo como una propiedad |
| `Dictionary<object, float>` | Una variación por dueño. Dos fuentes a la vez suman; al quitarse una, la otra sigue |

Para cámaras **ortográficas** (2D) el equivalente es `Lens.OrthographicSize` en vez de `FieldOfView`.

### 6.5 Cámaras de zona

Cambia de encuadre al entrar en un volumen (una sala, un pasillo, un mirador).

```csharp
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    [RequireComponent(typeof(Collider))]
    public class CameraZone : MonoBehaviour
    {
        [SerializeField] CinemachineCamera zoneCamera;
        [SerializeField] string playerTag = "Player";

        const int ZonePriority = 25;     // por encima del modo normal (20)
        const int IdlePriority = 0;

        void Awake() => SetPriority(IdlePriority);

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(playerTag)) SetPriority(ZonePriority);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(playerTag)) SetPriority(IdlePriority);
        }

        void SetPriority(int value)
        {
            if (zoneCamera == null) return;
            zoneCamera.Priority = new PrioritySettings { Enabled = true, Value = value };
        }
    }
}
```

**Montaje:** un objeto con un `Collider` marcado **Is Trigger** (el volumen de la zona) y este script; una `CinemachineCamera` propia para esa zona (cámara fija, o con su propio seguimiento). El Player debe tener el tag `Player`.

**Cuidado:** si dos zonas se solapan, gana la de mayor prioridad, no la última en entrar. Si necesitas orden estricto, usa distintas prioridades (25, 26...) o un gestor que mantenga una pila de zonas.

### 6.6 Overrides y cámaras cinemáticas

Una cámara que toma el control mientras está activa y lo devuelve al desactivarse (una cinemática, un zoom a un objeto, una cámara de muerte).

```csharp
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    [RequireComponent(typeof(CinemachineCamera))]
    public class CameraOverride : MonoBehaviour
    {
        [SerializeField] int priority = 30;

        void OnEnable()
        {
            GetComponent<CinemachineCamera>().Priority =
                new PrioritySettings { Enabled = true, Value = priority };
        }

        void OnDisable()
        {
            GetComponent<CinemachineCamera>().Priority =
                new PrioritySettings { Enabled = true, Value = 0 };
        }
    }
}
```

**Uso:** deja el objeto de la cámara cinemática **desactivado**. Activarlo (`SetActive(true)`) la hace tomar el control con prioridad 30; desactivarlo devuelve la cámara al modo normal. La velocidad de entrada y salida se configura con **Custom Blends** en el Brain (sección 5.3).

**Combinado con el flujo del juego:** mientras dura una cinemática puedes llamar a `input.DisableGameplay()` al empezar y `input.EnableGameplay()` al terminar, igual que hace el diálogo. El cursor se libera solo.

### 6.7 Cámara de apuntado (opcional)

Un cuarto rig, parecido al de 3ª persona pero más cerca y con menos FOV, que se activa mientras mantienes un botón.

**1. Input.** En `GameInput.inputactions` (mapa `Gameplay`) añade la acción `Aim` (Button) con **Right Button \[Mouse\]** y **Left Trigger \[Gamepad\]**. En `InputReader` añade:

```csharp
public event Action AimPressed;
public event Action AimReleased;

public void OnAim(InputAction.CallbackContext ctx)
{
    if (ctx.started) AimPressed?.Invoke();
    else if (ctx.canceled) AimReleased?.Invoke();
}
```

**2. Cámara `CM_Aim`.** Copia de `CM_ThirdPerson` con **Camera Distance** menor (≈ 1.5 a 2.5), **Shoulder Offset** mayor en X (≈ 0.7), **FOV** menor (≈ 50) y el mismo `Tracking Target` (`CameraTarget`). Añádela a la lista del `CameraRigSwitcher` con modo `Aim` y **el mismo** `LookRotator` que 3ª persona.

**3. Componente** (`CameraRig/AimCameraToggle.cs`)

```csharp
using Framework.Input;
using UnityEngine;

namespace Framework.CameraRig
{
    public class AimCameraToggle : MonoBehaviour
    {
        [SerializeField] InputReader input;
        [SerializeField] CameraRigSwitcher switcher;

        CameraMode returnMode;

        void OnEnable()
        {
            input.AimPressed += OnAimPressed;
            input.AimReleased += OnAimReleased;
        }

        void OnDisable()
        {
            input.AimPressed -= OnAimPressed;
            input.AimReleased -= OnAimReleased;
        }

        void OnAimPressed()
        {
            if (switcher.Current == CameraMode.Aim) return;
            returnMode = switcher.Current;
            switcher.Switch(CameraMode.Aim);
        }

        void OnAimReleased()
        {
            if (switcher.Current == CameraMode.Aim)
                switcher.Switch(returnMode);
        }
    }
}
```

**4. Que el modelo mire hacia donde apuntas.** `Mover3D` gira el `Visual` hacia donde camina; al apuntar debe girar hacia donde mira la cámara. Dos sistemas escribiendo la misma rotación se pisarían, así que `Mover3D` debe poder "cederla". Cambio en `Mover3D`:

```csharp
public bool FaceMovement { get; set; } = true;   // nuevo

// en Update, donde antes comprobaba solo rotateTarget != null:
if (FaceMovement && rotateTarget != null && dir.sqrMagnitude > 0.01f)
{
    // ... el giro hacia la dirección de movimiento, igual que antes
}
```

Y un componente en `_Game/` (necesita ver `Movement` y `CameraRig`):

```csharp
using Framework.CameraRig;
using Framework.Core;
using Framework.Movement;
using UnityEngine;

public class AimFacing : MonoBehaviour
{
    [SerializeField] Mover3D mover;
    [SerializeField] Transform visual;
    [SerializeField] Transform cameraTarget;
    [SerializeField] float turnSpeed = 1080f;

    bool aiming;

    void OnEnable()  => EventBus.Subscribe<CameraModeChanged>(OnModeChanged);
    void OnDisable() => EventBus.Unsubscribe<CameraModeChanged>(OnModeChanged);

    void OnModeChanged(CameraModeChanged e)
    {
        aiming = e.Current == CameraMode.Aim;
        mover.FaceMovement = !aiming;
    }

    void LateUpdate()
    {
        if (!aiming) return;

        Quaternion target = Quaternion.Euler(0f, cameraTarget.eulerAngles.y, 0f);
        visual.rotation = Quaternion.RotateTowards(visual.rotation, target, turnSpeed * Time.deltaTime);
    }
}
```

---

## 7. Mejoras futuras y qué se puede modificar

### 7.1 Hoja de ruta sugerida

| Prioridad | Mejora | Esfuerzo | Valor |
| --- | --- | --- | --- |
| **1** | Pasar la orientación al cambiar de cámara (6.2) | Bajo | Alto: elimina un salto visible |
| **1** | `LookRotator` v2: orden de ejecución, `unscaledDeltaTime`, eje Y y sensibilidad (6.1) | Bajo | Alto |
| **1** | Ajustar el `Default Blend` del Brain (5.3) | Muy bajo | Alto |
| **2** | Sacudida de cámara por eventos (6.3) | Bajo | Alto en la sensación de impacto |
| **2** | FOV por dueño: correr, dash, apuntar (6.4) | Bajo | Medio-alto |
| **2** | Cámara de apuntado (6.7) | Medio | Depende del género |
| **3** | Cámaras de zona (6.5) y overrides cinemáticos (6.6) | Medio | Alto en juegos con niveles diseñados |
| **3** | Lock-on (fijar enemigo) con un **Target Group** y un **Rotation Composer** | Medio | Alto en combate |
| **3** | Sombra del modelo en 1ª persona (ver 7.3) | Bajo | Estético |
| **4** | Orbital Follow + Input Axis Controller en lugar de `LookRotator` (4.4) | Medio | Solo si necesitas recentrado automático |
| **4** | Selección automática de la mejor cámara (**ClearShot**, **State-Driven Camera**) | Medio | Cámaras de estilo cinematográfico |
| **4** | Pantalla dividida, minimapa, cámara de espectador | Alto | Casos específicos |

### 7.2 Qué se cambia dónde

| Quiero cambiar... | Dónde se hace | ¿Código? |
| --- | --- | --- |
| Distancia, hombro, altura, amortiguación de la 3ª persona | Inspector de `CM_ThirdPerson` (`Third Person Follow`) | No |
| FOV de cada modo | Lens de la `CinemachineCamera` | No |
| Qué pared bloquea a la cámara | `Camera Collision Filter` (3ª persona) o `Collide Against` (Deoccluder/Decollider) | No |
| Look-ahead, zona muerta y límites del rig 2D | `Position Composer` y `Confiner 2D` | No |
| Velocidad y estilo de las transiciones | `Default Blend` y `Custom Blends` del Brain | No |
| Sensibilidad, inversión, límites de pitch | `LookRotator` | No (Inspector) o código (menú de opciones) |
| Qué cámara se activa y cuándo | `CameraRigSwitcher`, `CameraZone`, `CameraOverride` | Sí |
| Efectos puntuales (temblor, FOV) | `CameraShaker`, `CameraFov` | Sí (publicar el evento) |
| Hombro izquierdo/derecho en ejecución | `Camera Side` de `Third Person Follow`, desde un script | Sí |
| Cámara durante la pausa | `Ignore Time Scale` del Brain | No |

### 7.3 Detalles para tener en cuenta

- **Sombra del modelo en 1ª persona.** Ocultar con `SetActive(false)` quita también la sombra. Para conservarla, en lugar de desactivar el objeto, pon los `Renderer` del modelo en modo de sombras solamente:

  ```csharp
  foreach (var r in playerVisual.GetComponentsInChildren<Renderer>())
      r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
  ```

  Y vuelve a `On` en 3ª persona.
- **Teletransporte y cargar partida.** Cuando el objetivo salta de un punto a otro (como en `TransformSaver.Restore`), la cámara con amortiguación hace un barrido largo hasta llegar. Cinemachine tiene una forma de avisar a la cámara de que el objetivo se "teletransportó" (busca `OnTargetObjectWarped` en la API de `CinemachineCamera` de tu versión) para que se coloque directamente.
- **Pausa con cámara viva.** Si en el menú de pausa quieres una cámara que se mueva (por ejemplo, rotar alrededor del personaje), activa **Ignore Time Scale** en el Brain y mueve esa cámara con tiempo sin escalar.
- **Varias `Main Camera`.** Solo debe haber una cámara con `CinemachineBrain` activa por vista. Con varias vistas (pantalla dividida) cada una necesita su Brain y su filtro de capas de Cinemachine.
- **Colisiones: cuál usar.** `Third Person Follow` ya trae su colisión simple. **Deoccluder** conserva la línea de visión al objetivo (necesita un *Look At* target). **Decollider** solo saca a la cámara de dentro de los objetos. Para una jam, la colisión incluida suele bastar.

---

## 8. Los puntos que hay que entender (y no olvidar)

1. **El jugador no mueve la cámara; mueve un pivote.** Cinemachine sigue al pivote. Por eso cambiar de cámara no toca el movimiento ni el input.
2. **Solo el Brain mueve la cámara real.** Nunca escribas la posición o rotación de la `Main Camera` desde tus scripts.
3. **Prioridad = quién manda.** El Brain elige la mayor. Reserva **rangos por dueño** (0, 20, 25, 30) y cada rango lo escribe un solo sistema.
4. **El tiempo de transición no vive en el switcher:** está en el Brain (`Default Blend` y `Custom Blends`).
5. **Cada `LookRotator` guarda su propio ángulo.** Al cambiar de cámara hay que **transferirlo**, o la vista da un salto.
6. **Orden de ejecución.** El pivote tiene que girarse **antes** de que el Brain calcule la cámara. Si algo parece ir "un frame tarde", empieza por ahí.
7. **Smart Update y la interpolación.** Deja el `Update Method` del Brain en Smart Update. Con Rigidbody activa siempre **Interpolate**, o la cámara tiembla.
8. **Los pivotes cuelgan de objetos que no giran** (3ª persona) o del cuerpo que gira (1ª persona). Lo contrario arrastra o desfasa la cámara.
9. **El mismo patrón de siempre:** un dueño por dato, estado por dueño (FOV, prioridades), eventos entre módulos (`CameraShakeRequested`, `CameraModeChanged`), y todo se limpia en `OnDisable`.
10. **El cursor sigue al estado del input.** `CursorStateSwitcher` reacciona a `GameplayInputChanged`; cualquier sistema que desactive el gameplay libera el cursor sin saberlo.
11. **Los ajustes del jugador son estado, no configuración.** La sensibilidad se guarda como preferencia, no escribiendo en un ScriptableObject.
12. **Las extensiones de Cinemachine se añaden por cámara.** El `Impulse Listener`, el `Confiner 2D` o el `Deoccluder` solo afectan a la cámara virtual donde los pongas.

---

## 9. Pruebas y depuración

### 9.1 Panel de depuración

**`CameraRig/CameraDebugHUD.cs`**

```csharp
using Unity.Cinemachine;
using UnityEngine;

namespace Framework.CameraRig
{
    public class CameraDebugHUD : MonoBehaviour
    {
        CinemachineBrain brain;

        void Start() => brain = FindFirstObjectByType<CinemachineBrain>();

        void OnGUI()
        {
            if (brain == null) return;

            ICinemachineCamera live = brain.ActiveVirtualCamera;

            GUILayout.BeginArea(new Rect(Screen.width - 340, 10, 330, 90), GUI.skin.box);
            GUILayout.Label($"Cámara activa:  {(live != null ? live.Name : "ninguna")}");
            GUILayout.Label($"Mezclando:  {brain.IsBlending}");
            GUILayout.Label($"Cursor:  {Cursor.lockState}");
            GUILayout.EndArea();
        }
    }
}
```

| Elemento | Qué es |
| --- | --- |
| `FindFirstObjectByType<T>()` | Busca el primer objeto de ese tipo en la escena (el nombre actual en Unity 6; sustituye a `FindObjectOfType`) |
| `brain.ActiveVirtualCamera` | La cámara virtual que está en directo ahora |
| `brain.IsBlending` | `true` mientras se mezcla entre dos cámaras |

Úsalo para saber **qué cámara está mandando** y si el cursor está bloqueado. Es lo primero que conviene mirar cuando "la cámara hace algo raro".

### 9.2 Lista de pruebas

| # | Prueba | Resultado esperado | Si falla, mirar |
| --- | --- | --- | --- |
| 1 | Entrar en Play | Una sola cámara activa en el HUD, imagen correcta | `CinemachineBrain` en la `Main Camera`; prioridades |
| 2 | Cambiar 1ª ↔ 3ª persona | La vista **no salta**: mira hacia donde mirabas | `SetAngles` en el switcher v2; modo y `Look` de cada entrada |
| 3 | Mirar arriba y abajo al máximo | Se detiene en ±80°, no da la vuelta | `minPitch` / `maxPitch` |
| 4 | Ratón y stick | Sensibilidades comparables | `mouseSensitivity` y `stickSensitivity` |
| 5 | Eje Y invertido | Invierte arriba/abajo | `InvertY` |
| 6 | 3ª persona contra una pared | La cámara se acerca sin atravesarla y vuelve suave | `Camera Collision Filter`, colliders, `Camera Radius` |
| 7 | 3ª persona en un rincón | Sin ver el interior de la pared | `Camera Radius`, Near Clip |
| 8 | 1ª persona pegado a una pared | No se ve el interior | Near Clip Plane |
| 9 | Pausa | Cursor visible, la cámara no gira, al reanudar no hay giro brusco | `GameplayInputChanged`, `CursorStateSwitcher` |
| 10 | Diálogo | Cursor visible y cámara quieta | `DialogueRunner` desactiva el gameplay |
| 11 | 2D: saltar y cambiar de dirección | El look-ahead es suave; la cámara no se adelanta en vertical | `Lookahead Ignore Y`, `Lookahead Smoothing` |
| 12 | 2D: moverse sin temblor | Sin vibración | **Interpolate** en el `Rigidbody2D` |
| 13 | 2D: llegar al borde del mapa | La cámara no enseña fuera del confiner | `Bounding Shape 2D` |
| 14 | Cargar partida (teletransporte) | La cámara se coloca sin un barrido largo | Sección 7.3 |
| 15 | Publicar `CameraShakeRequested` | La cámara tiembla un momento y para | `Impulse Listener` en la cámara activa |
| 16 | Hacer dash | El FOV sube y vuelve suave | `CameraFov` en la cámara activa |
| 17 | Entrar y salir de una zona | La cámara cambia y vuelve | Tag `Player`, trigger, prioridades |
| 18 | Activar una cámara cinemática | Toma el control y lo devuelve | Prioridad 30, `Custom Blends` |
| 19 | Cámara lenta (`timeScale` 0.3) | Ratón y stick con la misma sensación | `unscaledDeltaTime` |

### 9.3 Errores frecuentes

| Síntoma | Causa probable |
| --- | --- |
| La cámara no se mueve | Falta el `CinemachineBrain`, o todas las virtuales tienen prioridad 0 |
| La imagen se queda en la posición inicial | La `CinemachineCamera` no tiene **Tracking Target** |
| Salto brusco al cambiar de modo | `CameraRigSwitcher` v1 (no transfiere el ángulo) |
| La cámara tiembla | Falta **Interpolate** en el Rigidbody; el `Update Method` del Brain no está en Smart Update; el pivote se gira después del Brain |
| La cámara va un frame tarde | El orden de ejecución de `LookRotator` (usa `[DefaultExecutionOrder(-100)]`) |
| En 3ª persona atraviesa paredes | `Camera Collision Filter` mal, la pared sin collider, o falta la capa en el filtro |
| En 3ª persona se acerca sin motivo | La capa `Player` está **dentro** del filtro de colisión |
| El modelo gira con la cámara en 3ª persona | `CameraTarget` cuelga de un objeto que rota (debe colgar del Player raíz) |
| La cámara 2D no respeta los límites | El `Confiner 2D` no tiene **Bounding Shape 2D**, o no se invalidó la caché al cambiar la forma |
| La cámara no tiembla con el impulso | Falta el **Impulse Listener** en la cámara activa, o la fuente atenúa por distancia |
| `PrioritySettings` no se encuentra | Falta `Unity.Cinemachine` en las referencias de `Framework.CameraRig`, o tienes Cinemachine 2 |
| El cursor no se bloquea | No llega `GameplayInputChanged` (escena sin `GameFlow`), o pulsaste Esc en el Editor |
| Las mezclas son demasiado lentas | `Default Blend` del Brain |
| `Unity.Cinemachine` no existe | Cinemachine no está instalado o es la versión 2 (namespace `Cinemachine`) |

---

## 10. Afinado: valores de partida

Son **puntos de partida**. Cambia los valores en Play y observa.

| Parámetro | Acción 3ª persona | Aventura 3ª persona | FPS | Plataformas 2D |
| --- | --- | --- | --- | --- |
| **FOV** (ortográfica: Orthographic Size) | 55 | 50 | 80 a 90 | Ortho Size 5 a 6 |
| **Camera Distance** | 4 | 5 | (no aplica) | (no aplica) |
| **Shoulder Offset** | (0.6, -0.3, 0) | (0.4, -0.4, 0) | (no aplica) | (no aplica) |
| **Damping (follow)** | (0.1, 0.3, 0.2) | (0.2, 0.5, 0.3) | 0 (hard lock) | X 0.3, Y 0.6 |
| **Lookahead Time** | (no aplica) | (no aplica) | (no aplica) | 0.25 a 0.35 |
| **Dead Zone** | (no aplica) | (no aplica) | (no aplica) | 0.1 a 0.2 |
| **Default Blend** | 0.4 s | 0.6 s | 0.25 s | 0.3 s |
| **Sensibilidad ratón** (`mouseSensitivity`) | 0.12 | 0.10 | 0.08 a 0.12 | (no aplica) |
| **Sensibilidad stick** (`stickSensitivity`) | 150 | 130 | 180 | (no aplica) |
| **Límites de pitch** | -60 / 75 | -50 / 70 | -85 / 85 | (no aplica) |

**Orden de afinado recomendado:**

1. **FOV y distancia:** definen el "tamaño" del mundo.
2. **Hombro y altura:** cómo se encuadra al personaje.
3. **Damping:** lo "pesada" que se siente. Empieza bajo y sube.
4. **Colisión:** radio y amortiguaciones, probando contra paredes y rincones.
5. **Sensibilidad y límites de pitch.**
6. **Blends** entre cámaras.
7. **Efectos** (temblor, FOV) al final.

---

## Anexo A: archivos del módulo tras las mejoras

```
_Framework/Core/
  Events/CameraShakeRequested.cs          (nuevo)

_Framework/Input/
  InputReader.cs                          (+ AimPressed / AimReleased, opcional)

_Framework/CameraRig/                     (refs: Framework.Core, Framework.Input, Unity.Cinemachine)
  LookRotator.cs                          (versión 2)
  CameraRigSwitcher.cs                    (versión 2: lista de modos + evento)
  CursorStateSwitcher.cs                  (sin cambios)
  CameraShaker.cs                         (nuevo)
  CameraFov.cs                            (nuevo)
  CameraZone.cs                           (nuevo)
  CameraOverride.cs                       (nuevo)
  AimCameraToggle.cs                      (nuevo, opcional)
  CameraDebugHUD.cs                       (nuevo, opcional)

_Framework/Movement/3D/
  Mover3D.cs                              (+ propiedad FaceMovement, solo si usas Aim)

_Game/
  DashFovKick.cs                          (ejemplo)
  AimFacing.cs                            (ejemplo, solo si usas Aim)
```

**Referencias de assembly:** el módulo `CameraRig` no necesita nuevas. Los componentes que mezclan `Movement` y `CameraRig` (`DashFovKick`, `AimFacing`) viven en `_Game/`, que ve los dos módulos. Es el mismo motivo por el que `StunnedState` vive allí: `_Game` es la capa que junta piezas que no se conocen entre sí.

## Anexo B: elementos que aparecen en este documento

| Elemento | Qué es |
| --- | --- |
| `CinemachineBrain` | Componente de la cámara real. Elige y mezcla las cámaras virtuales |
| `CinemachineCamera` | La cámara virtual (Cinemachine 3) |
| `Tracking Target` | Qué objeto sigue la cámara virtual |
| Position Control / Rotation Control | Comportamientos que calculan posición y rotación de la cámara virtual |
| `Hard Lock To Target` / `Rotate With Follow Target` | Pegarse a la posición / copiar la rotación del objetivo (1ª persona) |
| `Third Person Follow` | Position Control con hombro, brazo y distancia, y colisión incluida |
| `Position Composer` / `Rotation Composer` | Mantienen al objetivo en una zona del encuadre, con zona muerta, amortiguación y look-ahead |
| `Confiner 2D` | Extensión que limita la cámara a un área 2D |
| `Deoccluder` / `Decollider` | Extensiones: mantener la línea de visión / sacar la cámara de dentro de objetos |
| `Impulse Source` / `Impulse Listener` | Emisor de sacudidas / extensión que hace temblar la cámara |
| `PrioritySettings` | Struct con `Enabled` y `Value` para la prioridad |
| `LensSettings` | Struct con FOV, tamaño ortográfico y planos de corte |
| Default Blend / Custom Blends | Tiempo y forma de las transiciones, por defecto y por pares de cámaras |
| `[DefaultExecutionOrder(n)]` | Orden de ejecución entre scripts: menor corre antes |
| `Time.unscaledDeltaTime` | Tiempo real entre frames, ignora `timeScale` |
| `Mathf.Exp` | Exponencial. En `1 - Exp(-k·dt)` da un suavizado independiente de los fps |
| `FindFirstObjectByType<T>()` | Busca el primer objeto de ese tipo (Unity 6) |
| `ShadowCastingMode.ShadowsOnly` | El `Renderer` no se ve pero proyecta sombra |

## Anexo C: lista de comprobación antes de dar por buenas las cámaras

- [ ] Hay un solo `CinemachineBrain` activo y el HUD muestra la cámara virtual correcta.
- [ ] El cambio 1ª ↔ 3ª persona no produce saltos de orientación.
- [ ] `LookRotator` v2 y `CameraRigSwitcher` v2 compilan; los `Rigs` están rellenados.
- [ ] La capa `Player` está fuera de todos los filtros de colisión de cámara.
- [ ] El `Rigidbody` o `Rigidbody2D` del jugador tiene **Interpolate**.
- [ ] Cada rango de prioridad (0, 20, 25, 30) tiene un solo dueño.
- [ ] Todo lo que se suscribe a un evento (`CameraShaker`, `AimFacing`) se desuscribe en `OnDisable`.
- [ ] Las pruebas de la sección 9.2 pasan.
- [ ] Sabes explicar, con tus palabras, por qué el jugador mueve un pivote y no la cámara.