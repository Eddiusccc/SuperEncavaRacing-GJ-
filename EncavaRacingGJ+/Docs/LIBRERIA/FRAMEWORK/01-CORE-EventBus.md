# 📡 FRAMEWORK / 01 — Core: EventBus y catálogo de eventos

**Archivo principal:** `_Frameworks/Core/EventBus.cs`  
**Namespace:** `Framework.Core`  
**Tipo:** clase `static EventBus`  
**Restricción:** `Subscribe<T>(Action<T> handler) where T : struct`

## ¿Qué es?

`EventBus` es una central de publicación y suscripción de eventos desacoplada. Permite que cualquier sistema se comunique sin referencias directas entre objetos: un publicador lanza un evento y todos los suscriptores de ese tipo lo reciben.

## Cómo funciona

```csharp
public static class EventBus
{
    static readonly Dictionary<Type, Delegate> handlers = new();

    public static void Subscribe<T>(Action<T> handler) where T : struct
    public static void Unsubscribe<T>(Action<T> handler) where T : struct
    public static void Publish<T>(T evt) where T : struct
}
```

- `Subscribe<T>` combina el callback en el diccionario de handlers por `typeof(T)`.
- `Unsubscribe<T>` lo elimina (responsabilidad del suscriptor, normalmente en `OnDisable`).
- `Publish<T>` invoca a todos los callbacks registrados para `T`.
- Los eventos son `struct` por la restricción `where T : struct`, lo que evita comparaciones de referencia y allocations innecesarias.
- **No hay desuscripción automática:** si un objeto se suscribe en `OnEnable`, debe desuscribirse en `OnDisable`, o el callback seguirá referenciando al objeto aunque esté inactivo.

## Eventos reales del framework (`_Frameworks/Core/Events/`)

| Evento | Namespace | Campos | Quién lo publica (síntesis real) |
|--------|-----------|--------|----------------------------------|
| `GameStateChanged` | `Framework.Core` | `GameState Previous`, `GameState Current` | `GameFlow` del juego (y `HealthChanged` en documentación del struct) |
| `ScoreChanged` | `Framework.Core` | `int Score` | `RunScore` |
| `TimeChanged` | `Framework.Core` | `float Time` | `RunTimer` |
| `MoneyChanged` | `Framework.Core` | `int Money` | `Wallet` |
| `HealthChanged` | `Framework.Core` | `int Current`, `int Max` | sistemas de vida/salud |
| `DayTimeChanged` | `Framework.Core` | `float Hours`, `int Hour24`, `int Minute` | `DayNightCycle` |
| `InteractPromptChanged` | `Framework.Core` | `string Prompt` | `Interactor` |
| `GameplayInputChanged` | `Framework.Core` | `bool Enable` | `GameFlow` (al activar/desactivar input de gameplay) |
| `SaveEvents.GameSaved` | `Framework.Core` | `int Slot` | `SaveController` |
| `SaveEvents.GameLoaded` | `Framework.Core` | `int Slot` | `SaveController` |

> `HealthChanged` existe como evento estructurado, aunque la documentación del struct `GameStateChanged` hace referencia a él; revisar su uso exacto en el código si se amplía.

### Evento duplicado fuera del framework

Existe `_Frameworks/Core/Events/CityCallsUpdated.cs` (sin namespace) con un struct **mutable** `CityCallsUpdated { int ActiveCalls }`. Es distinto del evento del juego en `_GameEncava/Routes/RouteEvents.cs` (ver JUEGO/05 y JUEGO/12, bug B-23): dos eventos con nombres similares y semántica parecida pero sin unificación.

## Ejemplo de uso

```csharp
// Suscribirse
void OnEnable()  => EventBus.Subscribe<ScoreChanged>(OnScoreChanged);
void OnDisable() => EventBus.Unsubscribe<ScoreChanged>(OnScoreChanged);

void OnScoreChanged(ScoreChanged e) => Debug.Log($"Nueva puntuación: {e.Score}");

// Publicar
EventBus.Publish(new ScoreChanged(1250));
```

## Problemas conocidos

- La falta de desuscripción automática puede dejar callbacks colgados si un suscriptor olvida `OnDisable`.
- `CityCallsUpdated` en `Core/Events/` no tiene namespace y es mutable, rompiendo el patrón `readonly struct` del resto de eventos.

---

*Enlace a `JUEGO/02-ARQUITECTURA-ESCENA.md` para el catálogo completo de eventos consumidos por el juego.*
