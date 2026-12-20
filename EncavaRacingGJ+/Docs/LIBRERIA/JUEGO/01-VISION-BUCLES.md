# 👁️ 01 — Visión y bucles de juego

> Estado real de Super Bus Racing: qué hace cada sistema, cómo se relacionan y qué está implementado hoy. Corregido respecto a afirmaciones obsoletas ("no hay UI de perks", "el guardado no se usa", "AudioManager vacío", etc.).

## 🎯 De qué trata el juego

Conduces un bus por la ciudad de Valencia, recoges pasajeros en paradas, los llevas a destino dentro del `parTime`, ganas dinero y reputación, subes de nivel en paradas, eliges perks al cumplir condiciones de entrega, compras mejoras en la tienda y buscas la puntuación más alta en el leaderboard antes de que se agote el tiempo.

## 🔄 Bucle principal (estado real)

```
Menú principal → Jugar (Running, timer 200 s)
    → Recoger pasajeros (parada, velocidad ≤ maxEnterSpeed, dwell 0.5 s)
    → Llevar a destino (entrega: +tiempo, +dinero, +reputación)
    → Condiciones de entrega cumplidas → Selección de perk (3 ofertas de no activos)
    → Opcional: Tienda (comprar mejoras con dinero)
    → Timer se agota → Game Over → Puntuación (RunScore) → Leaderboard → Guardar
    → Nuevo juego (RunResetter reinicia bus, rutas, perks, timer, etc.)
```

## 📊 Estado real por sistema (tabla verificable)

| Sistema | Implementado | Detalle real |
|---------|--------------|--------------|
| Conducción / bus | Sí | `BusMotor`, `BusConfig.asset` (maxSpeed 22, boostSpeed 38), bicicleta, boost, auto-righting |
| Rutas y paradas | Sí | 8 paradas en escena, índices 1-based, `CityRouteManager` |
| Pasajeros visuales | Sí | `PassengerHandler`, pool 30, `Passenger.prefab`, `Billboard` |
| Tarifas y entregas | Sí | `FareBoard` (capacidad 10, bonus 4 s), `FareCalculator` |
| Reputación | Sí | `ReputationService`, 100 pts/nivel, +25 a tiempo, -15 tarde, `ISaveable` |
| Economía / dinero | Sí | `Wallet` (start 500), `MoneyChanged` |
| Mejoras | Sí | 6 assets (`UD - Accel/Capacity/VEL/Brake/Handling/Time`), `UpgradeService` |
| Perks | Sí | 7 assets, 6 cableados en escena (`HandlingBoost` falta), selección de 3 ofertas |
| Flujo de juego | Sí | `GameFlow` (Menu/Playing/Paused/GameOver/Shop/PerkSelection) |
| Timer | Sí | `RunTimer` escena 200 s, crashPenalty 0 |
| Scoring / objetivos | Sí | `RunScore`, 4 objetivos base, `RunResult` |
| Leaderboard | Sí | `LeaderboardService` (clave `SuperBusRacing_Leaderboard_v1`, 10 entradas en escena) |
| Guardado | Sí | `SaveController`, `game.wallet`, `game.upgrades`, `ISaveable` |
| Audio | Sí | `AudioManager` (14 canciones, 12 cues, pool 16 SFX, motor 0.8–1.65), `AudioSettingsManager`, `OptionsMenu` |
| Día / noche | Sí | `DayNightCycle` en `Directional Light`, 5:00→19:30, 90 s, `DayNightProfile.asset` |
| UI / pantallas | Sí | `UIFlowController`, 6 pantallas, HUD con 7 widgets |
| Splines / carretera | Sí | `SplineRoadBuilder`, `SplineJunction`, `RoadStreamer`, `SplineSpawnSelector` (12 entradas) |
| Diálogo | Sí (framework) | `DialogueRunner`, `DialogueUI`, `NpcDialogue` |
| Cámara | Sí | `CameraRigSwitcher`, `LookRotator`, `CursorStateSwitcher` |

## 🧩 Afirmaciones obsoletas eliminadas

- ❌ "No hay UI de perks" → falso: `PerkSeleccionScreen` + `PerkButton` funcionan.
- ❌ "El guardado no se usa" → falso: `SaveController` guarda en Game Over, tienda, salida y pausa-en-second-plano.
- ❌ "AudioManager sin sonidos" → falso: 14 canciones, 12 cues, SFX pool y motor.
- ❌ "RunFinished/RunResult sin verificar" → falso: implementados y usados.
- ❌ Selector de splines de 8 entradas → falso: son 12 entradas en escena.
- ❌ `boostSpeed 20 < maxSpeed 50` (bug viejo) → corregido: asset actual `maxSpeed 22`, `boostSpeed 38`.

## 🔗 Lectura recomendada a continuación

`JUEGO/02-ARQUITECTURA-ESCENA.md` → `JUEGO/03-MODULO-FLUJO.md` → módulos específicos según interés.
