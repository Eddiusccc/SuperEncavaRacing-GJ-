# Ampliación de la guía: correcciones y escena de pruebas integrada

Este documento reúne lo que hay que añadir o corregir en los módulos 0, 2, 3 y 5 después de integrar movimiento 3D, cámaras, UI/HUD, zonas de daño y reaparición en una sola escena. Al final hay una **escena de pruebas completa** y una plantilla para pedir escenas nuevas a partir de cualquier módulo.

## 1. Cómo usar este documento

| Sección | Dónde pegarla |
| --- | --- |
| 2. Correcciones | Revisa cada módulo y aplica el cambio indicado |
| 3.1 a 3.4 | Al final del módulo indicado, como "Ampliación" |
| 4. Escena integrada | Como un módulo nuevo (por ejemplo "Módulo 9: Escena de integración") |
| 5. Errores comunes | Añadir a las tablas de errores de cada módulo |
| 6. Plantilla | Para pedir escenas de prueba de otros módulos |

## 2. Correcciones a los módulos existentes

| Módulo | Problema | Corrección |
| --- | --- | --- |
| 1 y resto | El módulo 1 define `namespace Framework.Inputs` (con *s*), pero los módulos 3 y 7 usan `using Framework.Input;` y los módulos 2, 4 y 7 usan `using Framework.Inputs;` | Elige **uno** (el que coincida con tu `InputReader`) y úsalo en todos los scripts: `Mover3D`, `Jumper`, `Dasher`, `LookRotator`, `GameFlow`, `Interactor`, `DialogueRunner` |
| 3 | `Jumper`: la línea `void Awake() => GetComponent<IMotor3D>();` no guarda el resultado y da `NullReferenceException` | Debe ser `void Awake() => motor = GetComponent<IMotor3D>();` |
| 3 | `Mover3D` referencia `MovementModifiers`, pero se presenta como "opcional" | Si no existe el script, `Mover3D` no compila. Crea siempre `MovementModifiers.cs` aunque no lo uses |
| 3 | `LookRotator` en primera persona: es fácil olvidar la línea del pitch y la cámara solo gira en horizontal | La rama `else` debe llevar las **dos** líneas: `yawTarget.rotation = Quaternion.Euler(0f, yaw, 0f);` y `pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);` |
| 3 | Las referencias internas apuntan a secciones con otro número ("sección 5.2" para los bloqueos, "sección 5.7" para `MovementModifiers`, "sección 7" para plataformas) | Los bloqueos están en el apartado 2 (`LockSet`), `MovementModifiers` en 3.9 y las plataformas en 7.2 |
| 3 | El Rig de tercera persona dice "Camera Collision Filter" y "Camera Radius" en el mismo componente, pero no se ven | Se muestran al **marcar `Avoid Obstacles`** en `Cinemachine Third Person Follow` |
| 2 | `GameFlow` vuelve a `Playing` con Reintentar pero no reinicia nada | Añadir `PlayerRespawner` (apartado 3.2) |
| 5 | `ScreenManager` falla si una pantalla está desactivada en el editor | Activarlas en `Awake` (apartado 3.3) |
| Todos | Al autocompletar, el IDE a veces añade `using UnityEditor;` o `using Unity.Multiplayer.PlayMode;` | Bórralos: compilan en el editor pero **rompen la build** |

## 3. Ampliaciones por módulo

### 3.1 Fundamentos (Módulo 0): `Health` con reinicio

Añade este método público a `Health.cs`. Al llamar a `Publish()`, la barra del HUD se actualiza sola.

```csharp
public void ResetToMax()
{
    current = config.maxHealth;
    Publish();
}
```

### 3.2 Máquina de estados (Módulo 2): reaparecer al empezar una partida

**Problema:** el estado `GameOver` solo pone `timeScale = 0` y apaga el input. Reintentar vuelve a `Playing` sin tocar al jugador, que conserva su posición, su velocidad de caída y su vida.

**Idea:** `GameFlow` ya publica `GameStateChanged`. Un componente en el jugador lo escucha y se reinicia. Así `GameFlow` no conoce al jugador.

| Transición | ¿Reiniciar? |
| --- | --- |
| Menu → Playing | Sí (partida nueva) |
| GameOver → Playing (Reintentar) | Sí |
| Paused → Playing (Reanudar) | **No**, solo reanuda |

**`_Game/Player/PlayerRespawner.cs`**

```csharp
using Framework.Core;
using Framework.Movement;
using UnityEngine;

public class PlayerRespawner : MonoBehaviour
{
    [SerializeField] Transform spawnPoint;   // opcional: si es null usa la posición inicial

    Vector3 startPosition;
    CharacterController controller;
    Rigidbody rb;
    IMotor3D motor;
    Health health;
    Dasher dasher;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        motor = GetComponent<IMotor3D>();
        health = GetComponent<Health>();
        dasher = GetComponent<Dasher>();
        startPosition = transform.position;
    }

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);

    void OnStateChanged(GameStateChanged e)
    {
        // Entrar a Playing desde Menu o GameOver = partida nueva.
        // Desde Paused solo estamos reanudando.
        if (e.Current == GameState.Playing && e.Previous != GameState.Paused)
            Respawn();
    }

    public void Respawn()
    {
        Vector3 target = spawnPoint != null ? spawnPoint.position : startPosition;

        if (dasher != null) dasher.Cancel();

        // El CharacterController revierte los cambios de posición si está activo
        if (controller != null) controller.enabled = false;
        transform.position = target;
        if (controller != null) controller.enabled = true;

        // Variante con Rigidbody
        if (rb != null)
        {
            rb.position = target;
            rb.linearVelocity = Vector3.zero;
        }

        // Borra la velocidad de caída acumulada: sin esto reaparece y sigue cayendo
        if (motor != null)
        {
            motor.PlanarVelocity = Vector3.zero;
            motor.VerticalVelocity = 0f;
        }

        if (health != null) health.ResetToMax();
    }
}
```

**Punto de reaparición:** un objeto vacío `SpawnPoint` sobre el suelo (a \~0.1 m), **no** hijo del Player y fuera de zonas de daño o de caída. Arrástralo al campo *Spawn Point*.

| Elemento | Qué hace |
| --- | --- |
| `e.Previous != GameState.Paused` | Usa el dato `Previous` del evento para distinguir "reanudar" de "empezar de nuevo" |
| `rb.position` | Mueve el Rigidbody sin pasar por la física (forma correcta de teletransportarlo) |
| `VerticalVelocity = 0` | El motor acumula la gravedad; si no se borra, el personaje reaparece con la velocidad de caída que llevaba |

**Limitación:** esto reinicia al jugador, no el mundo (objetos recogidos, puertas abiertas). El reinicio completo llega con el módulo de Guardado o con recargar la escena.

### 3.3 UI (Módulo 5): pantallas desactivadas en el editor

**Problema:** si desactivas un panel `UIScreen` para editar mejor, Unity no ejecuta su `Awake`, `group` queda `null` y `Show()` lanza `NullReferenceException`.

**Solución:** que el `ScreenManager` (que sí está activo) las active al arrancar. Al activarse, cada pantalla ejecuta su `Awake` y se oculta con `CanvasGroup`.

```csharp
void Awake()
{
    foreach (var screen in screens)
    {
        if (screen == null) continue;

        // Si estaba desactivada en el editor, esto dispara su Awake
        screen.gameObject.SetActive(true);

        byType[screen.GetType()] = screen;
    }
}
```

Reglas: desactiva solo los **paneles**, no el padre `Screens`; `UIRoot` y el Canvas deben estar activos; deja el **HUD** activo para que sus widgets reciban el evento inicial.

**Refuerzo opcional en `UIScreen`:** carga perezosa del `CanvasGroup`, para no depender del orden de ejecución.

```csharp
CanvasGroup group;
CanvasGroup Group => group != null ? group : (group = GetComponent<CanvasGroup>());

protected virtual void Awake() => SetVisible(false);

void SetVisible(bool visible)
{
    IsVisible = visible;
    Group.alpha = visible ? 1f : 0f;
    Group.interactable = visible;
    Group.blocksRaycasts = visible;
}
```

**Alternativa sin código:** el icono del ojo de la Hierarchy (*Scene Visibility*) oculta un objeto solo en la Scene view, sin desactivarlo.

### 3.4 Zonas de prueba y scripts de apoyo (`_Game/`)&#32;&#32;&#32;&#32;

Todos van en `_Game/` **sin asmdef**, para que se compilen en `Assembly-CSharp`, que ve todos los asmdef automáticamente.

**`Level/DamageZone.cs`**: quita vida mientras el jugador esté encima.

```csharp
using Framework.Core;
using UnityEngine;

public class DamageZone : MonoBehaviour
{
    [SerializeField] int damage = 10;
    [SerializeField] float cooldown = 0.5f;

    float nextHit;

    void OnTriggerStay(Collider other)
    {
        if (Time.time < nextHit) return;
        if (other.TryGetComponent(out IDamageable target))
        {
            target.TakeDamage(damage);
            nextHit = Time.time + cooldown;
        }
    }
}
```

**`Level/GameOverZone.cs`**: zona de caída al vacío.

```csharp
using UnityEngine;

public class GameOverZone : MonoBehaviour
{
    [SerializeField] GameFlow flow;

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out Health _)) flow.RequestGameOver();
    }
}
```

**`Flow/DeathWatcher.cs`**: pasa a Game Over cuando la vida llega a 0.

```csharp
using Framework.Core;
using UnityEngine;

public class DeathWatcher : MonoBehaviour
{
    [SerializeField] GameFlow flow;

    void OnEnable()  => EventBus.Subscribe<HealthChanged>(OnHealth);
    void OnDisable() => EventBus.Unsubscribe<HealthChanged>(OnHealth);

    void OnHealth(HealthChanged e)
    {
        if (e.Current <= 0) flow.RequestGameOver();
    }
}
```

**`UI/UITestPublisher.cs`**: publica puntos y prompts a mano, porque en esta escena nada genera `ScoreChanged` ni `InteractPromptChanged`.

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

    [ContextMenu("Test: mostrar prompt")]
    void ShowPrompt() => EventBus.Publish(new InteractPromptChanged("Abrir puerta"));

    [ContextMenu("Test: ocultar prompt")]
    void HidePrompt() => EventBus.Publish(new InteractPromptChanged(null));
}
```

| Elemento | Qué hace |
| --- | --- |
| `OnTriggerStay` | Se repite en cada paso de física mientras otro collider está dentro del trigger. `OnTriggerEnter` solo salta al entrar |
| `Time.time` | Segundos de juego; con `timeScale = 0` no avanza, así que el cooldown se detiene en pausa |
| `TryGetComponent(out Health _)` | El `_` descarta el valor: solo interesa saber si el componente existe |

## 4. Módulo 9: escena de integración

**Objetivo:** una sola escena donde se prueban juntos Input, máquina de estados, movimiento 3D, cámaras, UI/HUD, daño, caída y reaparición.

### 4.1 Capas, tags y assets

| Qué | Valor |
| --- | --- |
| Capas | `Player`, `Ground` |
| Assets | `InputReader`, `PlayerMovement` (MovementConfig; Ground Mask = solo `Ground`), `PlayerHealth` (HealthConfig, Max Health 100) |
| Importar | *TMP Essentials* la primera vez que se crea un texto TMP |

### 4.2 Jerarquía completa

```
Scene
 ├─ Environment
 │   ├─ Ground            (Cube 40x1x40, capa Ground)
 │   ├─ Ramp30            (rotado 30°, capa Ground)
 │   ├─ Ramp55            (rotado 55°, capa Ground: no debe poder subirse)
 │   ├─ LowCeiling        (cubo flotando a ~2 m, capa Ground)
 │   ├─ Step / Platform   (0.3 m y 1.2 m de alto, capa Ground)
 │   ├─ PushBox           (Cube + Rigidbody, NO capa Ground)
 │   ├─ Spikes            (cubo rojo, Is Trigger + DamageZone)
 │   └─ VoidZone          (cubo enorme y plano a y = -15, Is Trigger + GameOverZone)
 ├─ SpawnPoint            (vacío sobre el suelo, no hijo del Player)
 ├─ Player                (capa Player)
 │   ├─ Visual / CameraTarget / CameraPivot
 │   └─ componentes: CharacterController, GroundCheck, Motor3D, Mover3D, Jumper,
 │        Dasher, MovementModifiers, KnockbackReceiver, CharacterPusher,
 │        MovementDebugHUD, Health, PlayerRespawner, 2 LookRotator
 ├─ Main Camera           (tag MainCamera + CinemachineBrain)
 ├─ CM_ThirdPerson / CM_FirstPerson
 ├─ CameraRig             (CameraRigSwitcher + CursorStateSwitcher)
 ├─ Flow                  (GameFlow + GameStateLogger + DeathWatcher)
 ├─ UITest                (UITestPublisher)
 ├─ Canvas
 │   ├─ HUD               (CanvasGroup)
 │   │   ├─ HealthSlider  (Slider + HealthWidget, Interactable desmarcado)
 │   │   ├─ ScoreLabel    (TMP + ScoreWidget, texto inicial "Puntos: 0")
 │   │   └─ InteractPrompt(TMP + InteractPromptWidget, texto vacío)
 │   └─ Screens
 │       └─ MainMenuScreen / PauseScreen / GameOverScreen (Panel + script de la pantalla)
 ├─ EventSystem           (InputSystemUIInputModule)
 └─ UIRoot                (ScreenManager + UIFlowController)
```

### 4.3 Referencias del Inspector que hay que arrastrar

| Componente | Campo | Valor |
| --- | --- | --- |
| `Mover3D`, `Jumper`, `Dasher`, `GroundCheck`, `Motor3D` | Config | `PlayerMovement` |
| `Mover3D`, `Jumper`, `Dasher`, `LookRotator`, `GameFlow` | Input | `InputReader` |
| `Mover3D` | Camera Transform / Rotate Target | `Main Camera` / `Visual` |
| `Dasher` | Facing | `Visual` |
| `Motor3D` | Ground | el `GroundCheck` del Player |
| `Health` | Config | `PlayerHealth` |
| `PlayerRespawner` | Spawn Point | `SpawnPoint` |
| `LookRotator` (3ª persona) | Yaw / Pitch Target | `CameraTarget` (el mismo objeto) |
| `LookRotator` (1ª persona) | Yaw / Pitch Target | `Player` / `CameraPivot` |
| `CM_ThirdPerson` | Tracking Target | `CameraTarget` (activar `Avoid Obstacles`, filtro = todas menos `Player`, radio 0.2) |
| `CM_FirstPerson` | Tracking Target | `CameraPivot` (Hard Lock To Target + Rotate With Follow Target) |
| `CameraRigSwitcher` | cámaras, 2 `LookRotator`, Player Visual | las dos virtuales, cada `LookRotator`, `Visual` |
| `DeathWatcher`, `GameOverZone` | Flow | el objeto `Flow` |
| `ScreenManager` | Screens | los 3 paneles |
| `UIFlowController` | Screens / Hud | `ScreenManager` / `CanvasGroup` del HUD |
| Cada `UIScreen` | First Selected | su botón principal |
| Botones | On Click | objeto `Flow` → `RequestStart` (Jugar, Reintentar), `RequestPauseToggle` (Reanudar), `RequestMenu` (Menú) |

**Cámara en primera persona:** el `CameraTarget` solo lo gira el `LookRotator` de tercera persona; el `CameraPivot` es el punto de la cabeza que sigue la cámara de primera persona. Los dos son vacíos hijos del Player.

### 4.4 Orden de creación recomendado

1. Scripts y asmdef; esperar a que compile sin errores.
2. Capas y assets.
3. Escenario de pruebas.
4. Player (componentes en este orden: `GroundCheck`, `Motor3D`, `Mover3D`, `Jumper`, `Dasher`, resto).
5. Cámaras y `CameraRig`.
6. `Flow` y comprobar con *Test: Start* que te mueves.
7. Canvas, HUD, pantallas, `UIRoot` y botones.
8. Zonas de daño, caída y `SpawnPoint`.

### 4.5 Lista de pruebas

| # | Acción | Resultado esperado |
| --- | --- | --- |
| 1 | Play | Menú visible, HUD oculto, cursor libre, el Player no responde |
| 2 | **Jugar** | Desaparece el menú, aparece el HUD, el cursor se bloquea, ya te mueves |
| 3 | Quieto en suelo plano (HUD de depuración) | `Grounded = True`, Vertical ≈ -2, sin temblor |
| 4 | Rampa 30° y 55° | La de 30° se sube y no resbala; la de 55° no |
| 5 | Saltar bajo el techo | Cae enseguida, no se pega |
| 6 | Cambiar de cámara (`CameraRigSwitcher`) | La cámara gira en ambos ejes en las dos vistas |
| 7 | `Health` → *Test: recibir 10 de daño* | La barra baja y marca `90 / 100` |
| 8 | Pisar los pinchos | La barra baja cada 0.5 s |
| 9 | `UITest` → *+10 puntos* / *mostrar prompt* | Cambia el marcador / aparece `[E] Abrir puerta` |
| 10 | **Escape** y **Reanudar** | Pausa con cursor libre; al reanudar sigue donde estaba, sin reaparecer |
| 11 | Caer al vacío | Game Over |
| 12 | **Reintentar** | Reaparece en `SpawnPoint`, vida llena, sin seguir cayendo |
| 13 | Vida a 0 con los pinchos | Game Over; al reintentar, posición y vida restauradas |
| 14 | Game Over → **Menú** → **Jugar** | También reaparece |

## 5. Errores comunes nuevos

| Síntoma | Causa |
| --- | --- |
| Tras reintentar sigue cayendo | Falta `PlayerRespawner` o no se borra `VerticalVelocity` |
| Reaparece al reanudar la pausa | La condición no excluye `Previous == Paused` |
| Cámara en primera persona solo gira en horizontal | Falta la línea del pitch en `LookRotator` o `Rotation Control` incorrecto en `CM_FirstPerson` |
| La cámara de primera persona no gira nada | `CM_FirstPerson` sigue a `CameraTarget` en vez de `CameraPivot`, o el `LookRotator` equivocado está activo |
| No aparecen "Camera Collision Filter" y "Camera Radius" | Falta marcar `Avoid Obstacles` |
| `NullReferenceException` en `UIScreen` al hacer `Push` | Panel desactivado en el editor: aplicar 3.3 |
| Error de compilación al hacer build | `using UnityEditor;` o `using Unity.Multiplayer.PlayMode;` sobrantes |
| `DamageZone` o `GameOverZone` no compilan | Están en una carpeta con asmdef que no ve `Assembly-CSharp` |
| Los botones no responden | Falta `EventSystem` con `InputSystemUIInputModule` o falta `CursorStateSwitcher` |

## 6. Plantilla para pedir escenas de prueba

Cuando pases un módulo para que arme su escena, incluye:

| Dato | Ejemplo |
| --- | --- |
| Módulo(s) a probar | "Inventario + Interacción" |
| Motor del jugador | `Motor3D` (CharacterController) o `RigidbodyMotor3D` |
| ¿Ampliar la escena actual o crear una nueva? | "Ampliar la escena de integración" |
| Qué ya tienes montado | Player, cámaras, UI, `Flow` |
| Versión de Unity y paquetes | Unity 6.3 LTS, Input System, Cinemachine 3, uGUI + TMP |

Con eso se entrega siempre: scripts nuevos (en `_Game/` sin asmdef), jerarquía, referencias del Inspector, orden de creación y lista de pruebas con resultado esperado, como en el apartado 4.
