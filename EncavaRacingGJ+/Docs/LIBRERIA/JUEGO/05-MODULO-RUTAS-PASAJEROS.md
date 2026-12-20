# 🛣️ 05 — Módulo: Rutas y pasajeros

> `CityRouteManager`, `BusStop`, `FareBoard`, tarifas, reputación y eventos de rutas, con **valores reales de escena**.

## 🗺️ CityRouteManager

**Archivo:** `_GameEncava/Routes/CityRouteManager.cs`

### Valores de escena

| Campo | Valor en escena | Default script |
|-------|-----------------|----------------|
| Paradas cableadas | 8 (en orden) | — |
| `initialActiveCalls` | 2 | 6 |
| `maxActiveCalls` | 3 | 6 |
| `parSpeed` | 16 m/s | — |
| `minPassengers` | 1 | — |
| `maxPassengers` | 4 | — |
| `spawnIntervalRange` | (3, 8) s | — |
| `difficultyInterval` | 60 s | — |
| `fareBoard`, `bus` | cableados | — |

### Cómo funciona

- Asigna índices de parada **1-based** (`i + 1` sobre el índice del array).
- Mantiene hasta `maxActiveCalls` paradas activas con pasajeros esperando.
- Selección de destino con reintentos y fallback: dropoff más cercano si hay pasajeros a bordo; si no, pickup más cercano; si no, `"Sin Ruta"`.
- Calcula distancia con factor `× 1.3` y `parTime` a partir de `parSpeed`.
- Publica `TargetDestinationChanged` para el `WaypointArrow` (`Objective_Arrow`).
- `InitCityRoutes` se ejecuta al iniciar run y también al recibir `GameStateChanged` → **doble inicialización** (bug B-12 relacionado, ver JUEGO/12).

## 🛑 BusStop

**Archivo:** `_GameEncava/Routes/BusStop.cs` (`[RequireComponent(typeof(Collider))]`)

- Trigger que solo reacciona a la capa `Player` con `BusMotor` en el padre.
- `maxEnterSpeed = 8 m/s`: el bus debe ir por debajo para contar la parada.
- `dwell = 0.5 s`: tiempo mínimo detenido para completar la llegada.
- Campos `stopIndex` y `stopName` (ver B-08 sobre inconsistencia).
- Publica `BusArrivedAtStop(stopIndex)` al llegar.
- Controla indicadores visuales de recogida y bajada.
- Método `PlayStopArrivalAt`.

> Prefab `Route_Parada.prefab` muestra `stopIndex 0`, `stopName "Calle del Hambre"`; `Parada Plantilla.prefab` muestra "Terminal Gran Bajo"; overrides de escena: "Avenida Lara"/7, "Cumaco"/3, "Factoria"/8, e instancia renombrada "Parada Terminal". `Parada Terminal.prefab` **no existe**.

## 💰 FareBoard

**Archivo:** `_GameEncava/Routes/FareBoard.cs`

### Valores de escena

| Campo | Valor en escena |
|-------|-----------------|
| `baseCapacity` | 10 |
| `baseBonusTime` | 4 s |
| `reputation` | cableado |

### Comportamiento

- Listas `waiting` y `onboard` de `Fare`.
- `Capacity = bus != null && bus.Stats != null ? RoundToInt(bus.Stats.Get(Capacity, baseCapacity)) : baseCapacity`.
- `OnboardCount` = cantidad a bordo.
- En cada llegada (`BusArrivedAtStop`): **primero baja** pasajeros (dropoff), luego sube (boarding) respetando capacidad.
- `OnPerkApplied` refresca la capacidad cuando cambian las mejoras.
- Publica `FaresChanged(onboard, capacity)` y eventos de conteo de paradas (`PickupStopsCountChanged`, `DropoffStopsCountChanged`) para los widgets HUD.
- `Clear()` limpia listas.

## 🧮 Fare y FareCalculator

**Archivos:** `_GameEncava/Routes/Fare.cs`, `_GameEncava/Routes/FareCalculator.cs` (`static class`)

`Fare` guarda `OriginStop`, `DestinationStop`, `Passengers`, `Distance`, `ParTime`, `PickedAt`.

`FareCalculator.Reward(f, now, stats, reputationMultiplier = 1f)`:

```
elapsed = max(now - PickedAt, 0.01)
timeRatio = ParTime / elapsed
timeFactor = clamp(timeRatio, 0.4, 1.6)
basePay = Distance * Passengers * 0.1   // RatePerMeterPerPassenger = 0.1
statMult = stats.Get(FareMultiplier, 1f)
reward = basePay * timeFactor * statMult * reputationMultiplier
```

- Llegar antes del parTime da `timeFactor > 1`; llegar tarde lo reduce (mínimo 0.4).
- `CalculateTimeRatio(f, now)` devuelve el ratio sin clamping.

## 🏅 ReputationService

**Archivo:** `_GameEncava/Routes/ReputationService.cs` (`ISaveable`)

### Valores de escena

| Campo | Valor |
|-------|-------|
| `pointsPerLevel` | 100 |
| `onTimeReputationGain` | 25 |
| `lateReputationLoss` | 15 |

### Comportamiento

- 100 puntos para subir un nivel de parada.
- Entrega a tiempo: `+25 × clamp(ratio, 1, 1.5)` (ratio = parTime / elapsed).
- Entrega tardía: `-15 × (1 - ratio)`.
- Persiste niveles y puntos por índice de parada (`ISaveable`, save por parada).
- `ResetForNewRun()` está **vacío**: la reputación persiste entre runs (bug B-27).

## 📡 Eventos de rutas (`RouteEvents.cs`)

**Archivo:** `_GameEncava/Routes/RouteEvents.cs`

| Struct | Campos |
|--------|--------|
| `BusArrivedAtStop` | `int StopIndex` |
| `FareDelivered` | `OriginStop`, `DestinationStop`, `Passengers`, `Reward`, `BonusTime`, `TimeRatio` |
| `FaresChanged` | `int Onboard`, `int Capacity` |
| (otros eventos de ruta definidos en el archivo) | — |

### Duplicado conocido (B-23)

Existe `_Frameworks/Core/Events/CityCallsUpdated.cs` (sin namespace, struct **mutable** con `ActiveCalls`) con semántica similar a eventos de ruta del juego. No están unificados.

## 🔄 Flujo: llegada → entrega → recompensa

1. El bus llega a una parada bajo `maxEnterSpeed` durante el dwell → `BusStop` publica `BusArrivedAtStop`.
2. `CityRouteManager` actualiza destino activo; `FareBoard` baja/subida pasajeros; `PassengerHandler` spawn visuales; `RunScore` registra parada visitada.
3. Al entregar (`FareDelivered`): `RunTimer` suma bonus tiempo, `Wallet` suma dinero, `RunScore` suma puntuación, `ReputationService` ajusta reputación, `PerkService` cuenta entrega para ofrecer perk, `AudioManager` reproduce sonido de entrega (con dedup por frame).
4. `FaresChanged` actualiza `PassengersWidget`; conteos de paradas actualizan `CityStopsWidget`.

## ⚠️ Problemas conocidos

| ID | Problema |
|----|----------|
| B-08 | Inconsistencia `stopName`/`stopIndex` entre prefabs y overrides de escena |
| B-23 | `CityCallsUpdated` duplicado (framework mutable sin namespace vs juego) |
| B-27 | `ReputationService.ResetForNewRun()` vacío (reputación persiste entre runs) |

---

*Véase `JUEGO/15-PASAJEROS-VISUALES.md` para `PassengerHandler`/`Passenger`, `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md` para perks y mejoras, `JUEGO/12-PENDIENTES-BUGS.md`.*
