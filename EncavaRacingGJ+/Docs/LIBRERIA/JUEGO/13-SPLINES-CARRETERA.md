# 🛣️ 13 — Splines y carretera

> `SplineRoadBuilder`, `SplineJunction`, `RoadStreamer` y `SplineSpawnSelector`, con la **configuración real de escena** (12 entradas del selector, pesos, entrada 4 null).

## 🛣️ SplineRoadBuilder

**Archivo:** `_GameEncava/SplineRoadBuilder/SplineRoadBuilder.cs`  
**Editor:** `SplineRoadBuilderEditor.cs` (`SplineRoadBuilder\Editor\`)  
**Prefabs:** `ViaSpline.prefab`; escena usa `SplineContener`

Genera una vía a partir de un spline de Unity (`Splines`). Define el carril, anchura, waypoints y el índice de spline dentro del contenedor. El editor permite crear/editar splines y visualizarlos con gizmos. Se usa para trazar las calles por las que circula el bus y el tráfico.

## 🔀 SplineJunction

**Archivo:** `_GameEncava/SplineRoadBuilder/SplineJunction.cs`  
**Editor:** `SplineJunctionEditor.cs`

Conecta extremos de splines entre sí (juniones de vía). Permite definir cómo se unen los segmentos y el flujo de tráfico en cruces.

## 🚛 RoadStreamer

**Archivo:** `_GameEncava/Track/RoadStreamer.cs`

Genera la carretera por **segmentos** al frente del bus y gestiona el pool de tráfico.

| Campo | Valor real (escena/código) |
|-------|----------------------------|
| `roadSegmentPrefab` | prefab de segmento de carretera |
| `totalSegments` | 6 |
| `segmentLength` | 60 m |
| `busStopPrefab` | prefab de parada de bus |
| `stopSpacing` | 300 m |
| `parSpeed` | 20 m/s (base para calcular `ParTime`) |
| `trafficCarPrefab` | prefab de coche de tráfico |
| `trafficPoolSize` | 15 |
| `trafficSpawnInterval` | 2.5 s |
| `trafficSpawnDistance` | 150 m |
| `lanePositionsX` | `-3.5, 0, 3.5` |

Mantiene `activeSegments` y `trafficPool`. Expone `InitRoad` y lógica de reset usada por `RunResetter`.

## 🎲 SplineSpawnSelector

**Archivo:** `_GameEncava/Flow/SplineSpawnSelector.cs`  
**Objeto en escena:** `SplineSpawnSelector`

Selecciona una posición y rotación aleatoria sobre una lista de splines para spawnear el bus al inicio de cada run.

### `SpawnSplineEntry` (campos)

| Campo | Descripción |
|-------|-------------|
| `roadBuilder` | `SplineRoadBuilder` de la vía (si se asigna, se usa su `SplineContainer` y `SplineIndex`) |
| `splineContainer` | alternativa directa al `SplineContainer` |
| `splineIndex` | índice del spline dentro del contenedor (solo si no hay `SplineRoadBuilder`) |
| `weight` | peso relativo (`Min 0.01`) |
| `tRange` | rango normalizado (0..1) del spline donde puede aparecer |
| `allowReverseDirection` | si permite dirección inversa |
| `heightOffset` | desplazamiento en altura |
| `maxLateralOffset` | desplazamiento lateral máximo |
| `snapToGround` | si ajusta al suelo |
| `groundMask` | máscara de colisión del suelo |
| `alignPitchToSpline` | si alinea el pitch al spline |
| `minDistanceFromStops` | distancia mínima a paradas |
| `maxAttempts` | intentos máximos de spawn |

### Valores reales de escena (12 entradas)

Todas las entradas comparten:
- `splineContainer {864161803}`, `tRange {0,0}`, `allowReverseDirection 1`
- `heightOffset 0.6`, `maxLateralOffset 0`, `snapToGround 1`, `groundMask 4294967295`, `alignPitchToSpline 0`
- `minDistanceFromStops 12`, `maxAttempts 12`

Pesos por `splineIndex` 0..11:
`2, 1, 0.01, 1, 2, 0, 0, 0, 0, 0, 0, 0`

Solo las primeras 4 tienen peso no nulo (índice 4 tiene peso 2 pero `roadBuilder` **null** → `{fileID: 0}`; las demás entradas tienen `roadBuilder` cableado).

### Cómo se elige el spawn

`TryGetRandomSpawnPose()` elige una entrada ponderada por `weight` y devuelve posición/rotación sobre el spline. `RunResetter` lo usa al iniciar la run; si falla, cae a `startPosition (-80.91, 7.89, -194.5)`.

### Bug conocido

Entrada índice 4 con `roadBuilder` null: verificar qué hace el código al seleccionarla (si usa `splineContainer` directamente o falla). Además, 8 de las 12 entradas tienen peso 0, así que solo las 4 primeras participan realmente en el sorteo.

---

*Véase `JUEGO/03-MODULO-FLUJO.md` (`RunResetter`), `JUEGO/04-MODULO-BUS-CONDUCCION.md` (bus), `JUEGO/12-PENDIENTES-BUGS.md`.*
