# 🛣️ 18 — Integración externa: Unity Splines

> Documentación de integración del framework externo **Unity Splines** en Super Bus Racing. No describe el paquete en sí, solo cómo se usa en el proyecto.

**Uso en SBR:** `SplineRoadBuilder`, `SplineJunction`, `SplineSpawnSelector`, `SplineContener`, `ViaSpline.prefab`

**Archivos:** `_GameEncava/SplineRoadBuilder/SplineRoadBuilder.cs`, `SplineJunction.cs`, `_GameEncava/Flow/SplineSpawnSelector.cs`

## 1. Cómo se usa en el proyecto

- `SplineRoadBuilder` genera una vía a partir de un spline de Unity (`Splines`). Define carril, anchura, waypoints y el índice de spline dentro del contenedor.
- `SplineJunction` conecta extremos de splines entre sí (juniones de vía, cruces de tráfico).
- `SplineContener` en escena es el contenedor de vías/splines.
- `SplineSpawnSelector` elige una posición y rotación aleatoria sobre una lista configurada de splines para spawnear el bus al inicio de cada run.
- `ViaSpline.prefab` es el prefab de referencia de una vía.

## 2. Componentes y campos clave

| Componente | Campo clave | Uso |
|------------|-------------|-----|
| `SplineRoadBuilder` | `SplineContainer`, `SplineIndex` | Vía y índice dentro del contenedor |
| `SplineJunction` | — | Conexión de extremos de splines |
| `SplineSpawnSelector.SpawnSplineEntry` | `roadBuilder`, `splineContainer`, `splineIndex`, `weight`, `tRange`, `heightOffset`, `snapToGround`, `groundMask`, `minDistanceFromStops`, `maxAttempts` | Entrada de spawn ponderada |

## 3. Valores reales de `SplineSpawnSelector` en escena

- 12 entradas, todas con `splineContainer {864161803}`, `tRange {0,0}`, `allowReverseDirection 1`.
- Pesos por índice 0..11: `2, 1, 0.01, 1, 2, 0, 0, 0, 0, 0, 0, 0`.
- Entrada índice 4 tiene `roadBuilder` null (bug pendiente).
- Solo las 4 primeras entradas participan realmente en el sorteo (peso > 0).

## 4. Cómo crear una vía nueva

1. Crear un `SplineContainer` en escena (Unity → Splines → Create Spline Container).
2. Dibujar el trazado con puntos de control.
3. Añadir un `SplineRoadBuilder` al GameObject de la vía y asignar el `SplineContainer` e índice.
4. Para cruces, añadir `SplineJunction` y conectar extremos de splines.
5. Para usar la vía como spawn, añadir una entrada en `SplineSpawnSelector` con `roadBuilder` o `splineContainer` y un peso.

---

*Véase `JUEGO/13-SPLINES-CARRETERA.md` (splines y carretera de SBR), `JUEGO/03-MODULO-FLUJO.md` (`RunResetter` usa el selector).*
