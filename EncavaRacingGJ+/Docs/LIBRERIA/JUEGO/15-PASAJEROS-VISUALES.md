# 👥 15 — Pasajeros visuales

> `PassengerHandler`, `PoolFactory`, `Passenger` y `Billboard`, con la configuración real de escena.

## 🎭 PassengerHandler

**Archivo:** `_GameEncava/Passenger/PassengerHandler.cs`  
**Objeto en escena:** `PassengerHandler` (sobre el objeto correspondiente de rutas)

Gestiona los peatones visuales que aparecen en las paradas y se mueven hacia el bus.

### Valores de escena

| Campo | Valor |
|-------|-------|
| `pass_prefab` | `_GameEncava/Routes/Passenger.prefab` |
| `initialPoolSize` | 30 |
| `activePassengers` | lista vacía al inicio |

### `PoolFactory` (dentro de `PassengerHandler`)

Creado en `Awake`: `new PoolFactory(pass_prefab, initialPoolSize, transform)` si el prefab está asignado. Gestiona instanciado/retorno de pasajeros al pool.

### Comportamiento

- `Awake`: busca `BusMotor` (`FindFirstObjectByType`) y crea el pool.
- `OnBusArrived` (suscripto a `BusArrivedAtStop`): genera peatones visuales en la posición de la parada mediante `SpawnVisualPassengersAtStop(stopPosition, count)`.
- Los pasajeros se mueven hacia el bus cuando es necesario.
- `OnEnable`/`OnDisable` se suscriben/desuscriben del evento de llegada.

## 🚶 Passenger

**Archivo:** `_GameEncava/Passenger/Passenger.cs`  
**Prefab:** `_GameEncava/Routes/Passenger.prefab`

- `sphereCollider`: colisionador del pasajero (se auto-asigna si está vacío).
- `MoveTowardsBus(busPosition, speed = 4f, onArrived)`: mueve al pasajero hacia el bus con `Vector3.MoveTowards` (umbral 0.5f) mediante coroutine; `StopAllCoroutines` antes de iniciar una nueva.

## 🖼️ Billboard

**Archivo:** `_GameEncava/Visual25D/Billboard.cs`

Visual 2.5D que orienta al pasajero (u otros sprites) hacia la cámara, para que siempre se vean de frente.

## 🔄 Flujo de pasajeros visuales

1. El bus llega a una parada → `BusStop` publica `BusArrivedAtStop`.
2. `PassengerHandler.OnBusArrived` spawn peatones visuales en la parada (`SpawnVisualPassengersAtStop`).
3. Los pasajeros se mueven hacia el bus (`Passenger.MoveTowardsBus`).
4. Al terminar la entrega, los pasajeros regresan al pool o se desactivan (ver código exacto de retorno al pool).

## ⚠️ Notas

- Los pasajeros son **visuales**: la lógica de tarifas y capacidad está en `FareBoard`/`CityRouteManager`, no en `PassengerHandler`.
- Si `pass_prefab` es null, no se crea el pool y no se spawn nada (sin error crítico).
- `PoolFactory` crece si se piden más pasajeros del tamaño inicial (verificar implementación exacta en el archivo).

---

*Véase `JUEGO/05-MODULO-RUTAS-PASAJEROS.md` (paradas y tarifas), `JUEGO/11-GUIA-MONTAJE.md`, `JUEGO/12-PENDIENTES-BUGS.md`.*
