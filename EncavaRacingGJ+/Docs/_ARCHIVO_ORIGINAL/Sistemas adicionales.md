El siguiente módulo más interesante sería un **sistema de interacción contextual**. Encaja muy bien con lo que ya tienes —`InputReader`, `EventBus`, UI, inventario y diálogo— y permite crear rápidamente muchas mecánicas: recoger objetos, abrir cofres, hablar, activar palancas, leer carteles o usar estaciones.

## 1. Sistema de interacción contextual

### Objetivo

Permitir que el jugador detecte objetos cercanos y ejecute una acción con un botón:

```text
Jugador mira o se acerca a una puerta
        ↓
Aparece: "[E] Abrir"
        ↓
El jugador pulsa E
        ↓
La puerta se abre o requiere una llave
```

### Piezas principales

```text
_Framework/Interaction/
  IInteractable.cs
  InteractionDetector.cs
  InteractionContext.cs
  InteractionPromptChanged.cs
  InteractableObject.cs

_Game/Interaction/
  DoorInteractable.cs
  ChestInteractable.cs
  DialogueInteractable.cs
  PickupInteractable.cs
  LeverInteractable.cs
```

La interfaz podría ser algo así:

```csharp
public interface IInteractable
{
    string Prompt { get; }
    bool CanInteract(GameObject interactor);
    void Interact(GameObject interactor);
}
```

Y cada objeto tendría una implementación distinta:

```csharp
public class DoorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] bool locked;
    [SerializeField] ItemData requiredKey;

    public string Prompt => locked ? "Puerta cerrada" : "Abrir puerta";

    public bool CanInteract(GameObject interactor)
    {
        if (!locked) return true;

        var inventory = interactor.GetComponent<InventoryHolder>();
        return inventory != null && inventory.Inventory.Has(requiredKey);
    }

    public void Interact(GameObject interactor)
    {
        if (locked)
        {
            var inventory = interactor.GetComponent<InventoryHolder>();

            if (inventory == null || !inventory.Inventory.Remove(requiredKey, 1))
                return;

            locked = false;
        }

        // Abrir puerta, reproducir animación, emitir sonido, etc.
    }
}
```

Lo importante es que el detector no necesite conocer puertas, cofres o NPCs. Solo debería buscar un `IInteractable` y llamar a `Interact`.

### Qué aprenderías

- Interfaces.
- Detección mediante `Raycast`, `OverlapCircle` o `Trigger`.
- Prioridad entre varios objetos interactuables.
- Comunicación entre sistemas.
- Diseño desacoplado.
- Uso del inventario como requisito de gameplay.
- Actualización de la UI mediante eventos.
- Separación entre detectar, mostrar y ejecutar.

Este módulo puede reutilizar directamente tu `InteractPromptWidget`, que actualmente ya parece preparado para escuchar un evento `InteractPromptChanged`.

---

# Orden recomendado de módulos

## 2. Combate y daño

Después desarrollaría un sistema de **combate sencillo**, porque es uno de los sistemas que más enseña sobre diseño de gameplay.

```text
Health
Damage
Hitbox
Hurtbox
Attack
Damageable
Death
Knockback
Invulnerability
```

Una estructura sencilla podría ser:

```csharp
public interface IDamageable
{
    void TakeDamage(DamageInfo damage);
}
```

```csharp
public readonly struct DamageInfo
{
    public readonly int Amount;
    public readonly Vector2 Direction;
    public readonly GameObject Source;

    public DamageInfo(int amount, Vector2 direction, GameObject source)
    {
        Amount = amount;
        Direction = direction;
        Source = source;
    }
}
```

Una primera versión para una jam podría limitarse a:

- Ataque cuerpo a cuerpo.
- Un ataque a distancia.
- Vida.
- Invulnerabilidad temporal.
- Retroceso.
- Muerte.
- Un enemigo básico.

No intentaría empezar con combos, parrys, árboles de habilidades o múltiples tipos de daño. Eso puede venir después.

### Por qué es buen módulo

Porque conecta movimiento, animaciones, audio, partículas, UI, enemigos, puntuación y Game Over. Es una mecánica central muy reutilizable.

---

## 3. Enemigos con máquina de estados

El siguiente paso natural sería una IA pequeña:

```text
Idle
Patrol
Chase
Attack
Hurt
Dead
```

En lugar de comenzar con navegación compleja, usaría enemigos con comportamiento limitado:

```text
Si ve al jugador → perseguir
Si está cerca → atacar
Si pierde al jugador → volver a patrullar
Si recibe daño → retroceder
Si muere → desaparecer
```

Un enemigo básico ya permite hacer juegos como:

- Arena survival.
- Beat’em up sencillo.
- Dungeon crawler.
- Plataformas con enemigos.
- Juego de sigilo básico.
- Tower defense muy simple.

Lo interesante aquí no es únicamente la IA, sino aprender a combinar:

- Percepción.
- Distancias.
- Estados.
- Temporizadores.
- Ataques.
- Transiciones.
- Animaciones.

---

## 4. Objetivos y misiones

Como ya tienes inventario, diálogo y guardado, un sistema de **objetivos** sería muy útil:

```text
Quest
Objective
QuestState
QuestManager
ObjectiveCompleted
```

Ejemplos:

```text
- Recoge 3 monedas.
- Habla con el NPC.
- Abre la puerta.
- Derrota al jefe.
- Llega a la salida.
- Activa dos interruptores.
```

Conviene que los objetivos no estén demasiado ligados a una escena concreta:

```csharp
public interface IObjective
{
    bool IsCompleted { get; }
    string Description { get; }
}
```

Para una jam, incluso podría bastar con un sistema de objetivos lineales:

```text
Objetivo 1 → Objetivo 2 → Objetivo 3 → Final
```

Esto enseña a construir una progresión de juego sin convertirse todavía en un RPG completo.

---

## 5. Sistema de habilidades

Un sistema de habilidades es muy interesante para aprender a construir mecánicas variadas:

```text
Ability
AbilityContext
Cooldown
Cost
Targeting
Effect
```

Ejemplos:

- Dash.
- Curación.
- Bola de fuego.
- Escudo temporal.
- Ataque en área.
- Gancho.
- Congelar enemigos.
- Crear una plataforma.
- Teletransportarse.

La clave sería diseñar las habilidades con datos configurables, por ejemplo mediante `ScriptableObject`:

```csharp
public abstract class AbilityData : ScriptableObject
{
    public float Cooldown;
    public abstract void Execute(GameObject user);
}
```

Esto permite crear distintas habilidades sin llenar el código de condicionales:

```text
FireballAbility
DashAbility
HealAbility
FreezeAbility
```

Es especialmente útil para jams porque una mecánica base puede producir muchas variaciones.

---

## 6. Sistema de feedback

Este módulo suele subestimarse, pero mejora muchísimo la sensación del juego:

```text
_Feedback/
  ScreenShake.cs
  FlashEffect.cs
  HitStop.cs
  FloatingText.cs
  SoundEffectPlayer.cs
  ParticleEffectPlayer.cs
```

Un golpe debería poder provocar varias respuestas:

```text
Daño
 ├─ Sonido
 ├─ Flash blanco
 ├─ Partículas
 ├─ Sacudida de cámara
 ├─ Hit stop
 ├─ Texto flotante
 └─ Knockback
```

En una jam, este tipo de sistema suele dar más resultado visual que añadir diez mecánicas nuevas.

Priorizaría:

1. Hit stop.
2. Sacudida de cámara.
3. Flash de daño.
4. Partículas.
5. Sonidos.
6. Texto flotante.

Además, aprenderías a trabajar con eventos sin hacer que el sistema de combate dependa directamente de la cámara o del audio.

---

## 7. Spawning y oleadas

Para juegos de arena o supervivencia, un sistema de spawn es un módulo muy útil:

```text
SpawnPoint
Spawner
WaveDefinition
WaveManager
EnemyFactory
```

Funcionalidades iniciales:

- Crear enemigos en puntos concretos.
- Lanzar oleadas.
- Esperar hasta que todos mueran.
- Aumentar dificultad.
- Crear enemigos con probabilidades distintas.
- Mostrar el número de oleada en la UI.

Esto puede convertirse rápidamente en un prototipo completo:

```text
Oleada 1 → descanso → Oleada 2 → mejora → Oleada 3 → jefe
```

También te obliga a pensar en fábricas, configuración mediante assets y ciclo de vida de objetos.

---

# Mi recomendación concreta

Yo desarrollaría los módulos en este orden:

```text
1. Interacción contextual
2. Combate y daño
3. Enemigos con máquina de estados
4. Feedback de gameplay
5. Objetivos y misiones
6. Habilidades
7. Spawning y oleadas
```

Con los tres primeros ya podrías construir un pequeño juego completo:

> Un personaje explora una habitación, recoge una llave, abre una puerta, combate contra un enemigo y llega a la salida.

Con feedback:

> El enemigo recibe daño, retrocede, muestra partículas, hace hit stop, suena un golpe y la cámara tiembla.

Y con objetivos:

> Un NPC pide conseguir la llave, el jugador la encuentra, abre la puerta y derrota al guardián.

Ese tipo de proyecto sería bastante mejor para aprender que desarrollar diez sistemas aislados.

## Proyecto de práctica recomendado

Un buen proyecto para poner a prueba todo sería:

### **Mini dungeon de una habitación**

Sistemas utilizados:

- Movimiento 2D o top-down.
- Interacción.
- Inventario.
- Llaves y puertas.
- Diálogo.
- Combate.
- Un enemigo con estados.
- Vida y Game Over.
- Objetivo principal.
- Guardado.
- UI.
- Feedback de golpes.
- Pantalla de victoria.

Alcance aproximado:

```text
1 personaje
1 habitación grande
1 NPC
1 llave
1 puerta cerrada
2 tipos de enemigos
1 ataque
1 objeto curativo
1 objetivo
1 pantalla de victoria
```

Es suficientemente pequeño para una jam, pero contiene casi todos los problemas importantes del desarrollo de gameplay.