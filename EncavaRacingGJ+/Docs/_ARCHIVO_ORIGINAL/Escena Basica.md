Perdón: el documento de movimiento ya estaba en el chat desde tu primer mensaje y me equivoqué al pedírtelo. Aquí va la escena con **`Motor3D` (CharacterController)** como motor, que es el recomendado por defecto en la guía. Al final te digo qué cambiar si prefieres Rigidbody.

## Paso 0: corregir 2 errores del documento

Al leer los scripts encontré dos cosas que te van a fallar:

1. **Namespace del Input.** El módulo 1 define `namespace Framework.Inputs` (con *s*), pero `Mover3D`, `Jumper`, `Dasher` y `LookRotator` tienen `using Framework.Input;`. Cámbialo a `using Framework.Inputs;` en todos.
2. **`Jumper` nunca asigna el motor.** Tiene `void Awake() => GetComponent<IMotor3D>();`, que no guarda nada y da `NullReferenceException`. Debe ser:
```csharp
void Awake() => motor = GetComponent<IMotor3D>();
```

## Paso 1: archivos y asmdef

Crea `_Framework/Movement/` con `Framework.Movement.asmdef` (refs: `Framework.Core`, `Framework.Input`) y estos scripts:

- `IMotor3D.cs`, `LockSet.cs`, `MovementConfig.cs`
- `GroundCheck.cs`, `Motor3D.cs`, `Mover3D.cs`, `Jumper.cs`, `Dasher.cs`
- `MovementModifiers.cs`: `Mover3D` lo referencia, así que debe existir aunque no lo uses.
- `KnockbackReceiver.cs` (más `IKnockbackable.cs` en `Core/`), `CharacterPusher.cs` y `MovementDebugHUD.cs`.

Crea también `_Framework/CameraRig/` con `Framework.CameraRig.asmdef` (refs: `Framework.Core`, `Framework.Input`, `Unity.Cinemachine`) y `LookRotator.cs`, `CursorStateSwitcher.cs`, `CameraRigSwitcher.cs`.

Para la escena de prueba: `_Samples/Movement3D_Demo/` con un asmdef que referencie `Framework.Core`, `Framework.Input`, `Framework.Movement`, `Framework.CameraRig` y `Framework.StateMachine`. Ahí van `GameFlow` y `GameStateLogger`, igual que en el módulo 2. Espera a que compile sin errores antes de seguir.

## Paso 2: capas

*Edit → Project Settings → Tags and Layers*: crea las capas `Player` y `Ground`.

## Paso 3: assets

- *Create → Framework → Input Reader* → `InputReader` (si ya lo tienes del módulo 1, úsalo).
- *Create → Framework → Movement Config* → `PlayerMovement`. En **Ground Mask** deja marcada solo `Ground` (así excluyes `Player`). Valores de partida: los del asset por defecto o la columna "Aventura 3ª persona" de la tabla del módulo.

## Paso 4: el escenario de pruebas

Todos en capa `Ground`:

- **Suelo:** Cube, posición (0, -0.5, 0), escala (40, 1, 40). La superficie queda en y = 0.
- **Rampa 30°:** Cube rotado 30° en X. Debe poder subirse y quedarse quieto encima.
- **Rampa 55°:** otro cubo a 55°. No debe poder subirse.
- **Techo bajo:** un cubo flotando a ~2 m de altura, para la prueba 7 (saltar bajo techo).
- **Escalón y plataforma:** cubos de 0.3 m y 1.2 m de alto.
- **Caja empujable:** Cube con `Rigidbody` y masa 1 (para `CharacterPusher`). Déjala en una capa que no sea `Ground`, o el `GroundCheck` la tomará como suelo.

## Paso 5: el Player

**Jerarquía** (el origen del Player va **en los pies**, posición (0, 0, 0)):

```
Player            ← capa Player
  ├─ Visual           (Capsule, pos (0,0.9,0), SIN collider)
  ├─ CameraTarget     (vacío, pos (0, 1.5, 0))
  └─ CameraPivot      (vacío, pos (0, 1.6, 0))
```

**CharacterController** en `Player`: Height 1.8, Radius 0.4, Center (0, 0.9, 0), Slope Limit 45, Step Offset 0.3.

**Añade los componentes en este orden.** `Motor3D` tiene un método `Reset()` (Unity lo llama solo al añadir el componente en el editor) que busca el `GroundCheck`; si `GroundCheck` ya existe, se rellena solo.

1. `GroundCheck` → Config: `PlayerMovement`.
2. `Motor3D` → Config: `PlayerMovement`; Ground: verifica que esté asignado.
3. `Mover3D` → Config, Input (`InputReader`), Camera Transform (la `Main Camera`), Rotate Target: `Visual`.
4. `Jumper` → Config, Input.
5. `Dasher` → Config, Input, Facing: `Visual`.
6. `MovementModifiers`, `KnockbackReceiver`, `CharacterPusher` y `MovementDebugHUD`.
7. Dos `LookRotator`, ambos con el `InputReader`:
   - **Tercera persona:** Yaw Target = `CameraTarget`, Pitch Target = `CameraTarget` (el mismo objeto).
   - **Primera persona:** Yaw Target = `Player`, Pitch Target = `CameraPivot`.

## Paso 6: cámaras

1. `Main Camera`: asegúrate de que tenga el tag `MainCamera` y añade **CinemachineBrain**.
2. `CM_ThirdPerson` (*GameObject → Cinemachine → Cinemachine Camera*): Tracking Target = `CameraTarget`; Position Control = `Third Person Follow` (Camera Distance ~4, Shoulder Offset (0.5, -0.4, 0), Camera Collision Filter = todas menos `Player`, Radius 0.2); Rotation Control = `Rotate With Follow Target`.
3. `CM_FirstPerson`: Tracking Target = `CameraPivot`; Position = `Hard Lock To Target`; Rotation = `Rotate With Follow Target`; FOV 70-80.
4. Objeto vacío `CameraRig` con `CameraRigSwitcher` (arrastra las dos cámaras virtuales, los dos `LookRotator`, `Visual` como Player Visual) y `CursorStateSwitcher`.

## Paso 7: el flujo del juego

Objeto vacío `Flow` con `GameFlow` (arrastra el `InputReader`) y `GameStateLogger`. Importante: `GameFlow` arranca en Menu, que **desactiva el input de gameplay**, así que el personaje no se mueve hasta entrar en Playing.

## Paso 8: probar

1. Play. Clic derecho en `GameFlow` → **Test: Start**. El cursor se bloquea (lo hace `CursorStateSwitcher` al recibir `GameplayInputChanged`) y ya puedes moverte.
2. Mira el HUD: en suelo plano debe marcar `Grounded: True`, Vertical ≈ -2, sin temblor.
3. Recorre la lista de pruebas de la sección 9.2 del módulo 3: rampas, techo bajo, coyote, buffer, dash (≈ 3.2 m), pausa con Escape.
4. Para cambiar de cámara: clic derecho en `CameraRigSwitcher` → **Test: 1ª persona / 3ª persona**.

## Qué hacer con la ampliación

Primero deja funcionando todo lo anterior. Después aplica la sección 7 una por una (doble salto en `Jumper`, plataformas móviles con `MovingPlatform` + `GroundCollider` en `GroundCheck` + suma en `Motor3D`), probando cada cambio.

## Si prefieres Rigidbody

Quita `CharacterController` y `Motor3D`, y añade `Rigidbody` + `CapsuleCollider` (Height 1.8, Radius 0.4, Center (0, 0.9, 0)) con un Physic Material de fricción 0 y Friction Combine = Minimum, más `RigidbodyMotor3D`. El resto de componentes no cambia. Además `CharacterPusher` deja de hacer falta.

## Funciones y atributos de Unity que aparecen en el montaje

| Elemento | Qué hace |
| --- | --- |
| `Reset()` | Unity la llama al añadir el componente por primera vez (o con *Reset* en el menú del componente). Sirve para autocompletar referencias |
| `[DefaultExecutionOrder(100)]` | Hace que el `Update` de `Motor3D` corra después de los scripts con orden menor (el valor por defecto es 0), para usar la intención más reciente |
| `OnDrawGizmosSelected()` | Dibuja ayudas en la Scene solo cuando el objeto está seleccionado. Así ves la esfera del `GroundCheck` en verde o rojo |
| `TryGetComponent(out T x)` | Como `GetComponent`, pero devuelve `bool` y no da error si no existe |
| `OnControllerColliderHit` | Mensaje de Unity que recibe el objeto con `CharacterController` cuando choca al moverse |
| **Skin Width** (CharacterController) | Margen de colisión; si es muy pequeño el personaje tiembla, si es muy grande se atasca |

Cuando termines, dime en qué prueba falla algo (con lo que marca el HUD) y lo depuramos.