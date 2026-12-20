## 2. Fundamentos (lo que ya practicaste)

Esta sección deja por escrito los ladrillos básicos. Si ya los tienes funcionando, verifica que tus archivos coinciden con estos.

### 2.1 Archivos base de Core

**`Core/Events/HealthChanged.cs`**

```csharp
namespace Framework.Core
{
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

**`Core/EventBus.cs`**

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

**Conceptos clave de este archivo:**

| Concepto | Qué es |
| --- | --- |
| `static class` | Clase que no se instancia. Se usa como `EventBus.Publish(...)` desde cualquier sitio |
| `<T>` y `where T : struct` | Genéricos: el mismo código sirve para cualquier tipo de evento, pero solo structs |
| `struct` / `readonly` | Tipo por valor sin basura de memoria; `readonly` impide modificarlo después de crearlo |
| `Action<T>` | Variable que guarda una función que recibe un `T` y no devuelve nada |
| `Delegate.Combine / Remove` | Añaden o quitan una función de la lista de oyentes |
| `TryGetValue(key, out x)` | Busca en el diccionario sin lanzar error si no existe |
| `?.Invoke()` | Llama a la función solo si no es `null` |
| `[RuntimeInitializeOnLoadMethod]` | Unity ejecuta ese método automáticamente al iniciar el Play |

**`Core/IDamageable.cs`**

```csharp
namespace Framework.Core
{
    public interface IDamageable
    {
        void TakeDamage(int amount);
    }
}
```

**`Core/IHealable.cs`**

```csharp
namespace Framework.Core
{
    public interface IHealable
    {
        void Heal(int amount);
    }
}
```

**`Core/IInteractable.cs`**

```csharp
using UnityEngine;

namespace Framework.Core
{
    public interface IInteractable
    {
        string Prompt { get; }              // texto: "Abrir puerta"
        void Interact(GameObject who);      // quién interactúa
    }
}
```

> `ISaveable` lo creamos en el módulo de Guardado. No lo adelantes.

### 2.2 Datos: ScriptableObject

Un **ScriptableObject** (SO) es una clase que guarda datos como **asset** del proyecto (como un material), no como componente de un GameObject.

**`_Game/Health/HealthConfig.cs`** (o en la demo mientras practicas)

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "HealthConfig", menuName = "Framework/Health Config")]
public class HealthConfig : ScriptableObject
{
    public int maxHealth = 100;
}
```

- `: ScriptableObject`: se hereda de esto en vez de `MonoBehaviour`.
- `[CreateAssetMenu]`: añade la opción al menú de clic derecho (*Create → Framework → Health Config*).

**Regla que nunca debes romper:** un SO es **una sola copia compartida**. No lo modifiques en ejecución. Lo que cambia (vida actual, velocidad temporal de un power-up) vive en el componente.

### 2.3 Composición: el componente `Health`

**`_Game/Health/Health.cs`** (versión final, implementa también `IHealable`)

```csharp
using Framework.Core;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable, IHealable
{
    [SerializeField] HealthConfig config;
    [SerializeField] int current;

    void Awake() => current = config.maxHealth;

    void Start() => Publish();

    public void TakeDamage(int amount)
    {
        // Se escoge el maximo para que la vida no baje de 0
        current = Mathf.Max(current - amount, 0);
        Publish();
    }

    public void Heal(int amount)
    {
        // Se escoge el minimo para que la vida no se pase del maximo
        current = Mathf.Min(current + amount, config.maxHealth);
        Publish();
    }

    public void ResetToMax()
    {
        current = config.maxHealth;
        Publish();
    }

    void Publish() => EventBus.Publish(new HealthChanged(current, config.maxHealth));


    // ejemplo de uso
    [ContextMenu("Test: recibir 10 de daño")]
    void TestDamage() => TakeDamage(10);
    [ContextMenu("Test: curar 10")]
    void TestHeal() => Heal(10);
}
```

| Función | Qué hace |
| --- | --- |
| `Awake()` | Unity la llama una vez al crearse el objeto. Para inicializar datos propios |
| `Start()` | Una vez, antes del primer frame. Para anunciar el estado inicial |
| `[SerializeField]` | Muestra una variable privada en el Inspector |
| `Mathf.Max(a, b)` / `Mathf.Min(a, b)` | Devuelve el mayor / menor. Sirven para no pasar de 0 ni del máximo |
| `[ContextMenu("...")]` | Añade una opción al menú del componente para probar sin escribir input |

### 2.4 Dónde va cada evento (regla definitiva)

| Situación | Dónde se define el evento |
| --- | --- |
| Lo escuchan módulos distintos que **no se ven entre sí** (`HealthChanged`, `GameStateChanged`, `ScoreChanged`) | `Core/Events/` |
| Es propio de un módulo (`InventoryChanged`, `DialogueEnded`) | En ese módulo. Quien lo escuche **referencia ese módulo** (hacia abajo) |

El EventBus vive en Core y es genérico: no necesita conocer los tipos de evento de los demás módulos.

### 2.5 Checkpoint de fundamentos

- [x] `Framework.Core` compila sin referencias.
- [x] La barra de vida baja con *Test: recibir 10 de daño* y sube con *Test: curar 10*.
- [x] Puedes explicar por qué `HealthBar` no referencia a `Health`.
