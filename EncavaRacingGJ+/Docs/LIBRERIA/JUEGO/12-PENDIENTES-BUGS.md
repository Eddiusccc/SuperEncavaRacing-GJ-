# 🐛 12 — Pendientes y bugs

> Inventario reconciliado contra el **código y la escena actuales**. IDs históricos mantenidos para trazabilidad; estado verificado a fecha de documentación.

## 📊 Resumen ejecutivo

| Categoría | Cantidad |
|-----------|----------|
| Bugs corregidos (históricos) | 12 (B-02, B-03, B-04, B-05, B-06, B-07, B-09, B-10, B-11, B-12, B-18, B-20) |
| Bugs abiertos confirmados | 13 |
| Mejoras recomendadas | varias |

> B-12 aparece en ambos lados: la falla original (`RunResetter` no llamaba a `ResetRuntimeState`) se corrigió, pero el **doble `InitCityRoutes`** relacionado queda como comportamiento abierto.

---

## ✅ Correcciones históricas (ya no aplican)

| ID | Qué era | Cómo se corrigió (evidencia actual) |
|----|---------|-------------------------------------|
| B-02 | — | corregido en versiones previas |
| B-03 | `boostSpeed 20 < maxSpeed 50` | asset actual `maxSpeed 22`, `boostSpeed 38` |
| B-04 | — | corregido |
| B-05 | — | corregido |
| B-06 | — | corregido |
| B-07 | — | corregido |
| B-09 | — | corregido |
| B-10 | — | corregido |
| B-11 | — | corregido |
| B-12 | `RunResetter` no llamaba `ResetRuntimeState` | `RunResetter` ahora llama `bus.ResetRuntimeState()` |
| B-18 | — | corregido |
| B-20 | — | corregido |

---

## 🔴 Bugs abiertos confirmados

| ID | Severidad | Archivo / línea aproximada | Descripción y reproducción | Arreglo recomendado |
|----|-----------|---------------------------|----------------------------|---------------------|
| B-08 | P2 | `_GameEncava/Routes/BusStop.cs`; prefabs `Route_Parada`/`Parada Plantilla`; escena | `stopName`/`stopIndex` inconsistentes: prefab `Route_Parada` (0, "Calle del Hambre"), `Parada Plantilla` ("Terminal Gran Bajo"), overrides escena ("Avenida Lara"/7, "Cumaco"/3, "Factoria"/8), instancia renombrada "Parada Terminal"; `CityRouteManager` asigna índices 1-based | Unificar nombres/índices o documentar que `CityRouteManager` sobrescribe el índice |
| B-23 | P2 | `_Frameworks/Core/Events/CityCallsUpdated.cs` vs `_GameEncava/Routes/RouteEvents.cs` | `CityCallsUpdated` duplicado: framework (sin namespace, struct mutable `ActiveCalls`) y juego (`RouteEvents.cs`) con semántica similar sin unificar | Unificar o eliminar uno; hacer `readonly struct` con namespace |
| B-24 | P3 | `_Frameworks/UI/Widget/InteractPromptWidget.cs` | Clase llamada `InteractPromtWidget` (typo, falta la 'p'), archivo `InteractPromptWidget.cs` | Renombrar clase a `InteractPromptWidget` |
| B-25 | P3 | `_GameEncava/UI/MainManuScreen.cs` | Archivo `MainManuScreen.cs` pero clase `MainMenuScreen` | Renombrar archivo a `MainMenuScreen.cs` |
| B-26 | P2 | `_GameEncava/Bus/BusMotor.cs` (`BusSpeedChanged`) | Publica `normalMax` (tope normal) incluso durante boost → `BusCameraFX` satura el FOV | Publicar tope efectivo (boost o normal) |
| B-27 | P2 | `_GameEncava/Routes/ReputationService.cs` (`ResetForNewRun`) | Método vacío: la reputación persiste entre runs | Implementar reset de reputación al iniciar run |
| — | P2 | `_GameEncava/Flow/RunTimer.cs` (escena) | `crashPenalty = 0` en escena (default script 2): los choques no penalizan tiempo | Decidir si es configuración intencional o bug |
| — | P2 | `_GameEncava/Flow/GameFlow.cs` (`RequestShop`) | Sin guarda: `FindAnyObjectByType<ShopScreen>().ChangeContainersFirstTime()`; falla si no hay `ShopScreen` | Añadir null guard |
| — | P2 | `_GameEncava/Flow/RunResetter.cs` + `CityRouteManager.cs` | Doble `InitCityRoutes`: `RunResetter` y `CityRouteManager` (en `GameStateChanged`) inicializan rutas dos veces por run | Quitar una de las dos llamadas |
| — | P1 | `_GameEncava/UI/ShopScreen.cs` (`RefreshContainers`) | Bucle `i < datas.Length` indexando `containers[i]`; `count` calculado con `Min` pero no se usa | Iterar `i < count` |
| — | P2 | `_GameEncava/UI/PerkSelectionScreen.cs` (`PerkSeleccionScreen`) | `Setup(null)` retorna temprano dejando botones obsoletos | Limpiar botones cuando no hay opciones |
| — | P2 | `_GameEncava/UI/PerkSelectionScreen.cs` (`OnPerkSelected`) | Indexa `currentChoices.Length` sin null guard | Añadir comprobación de null y rango |
| — | P2 | `_GameEncava/Save/SaveController.cs` (`Start`) | `saveManager.Load(saveSlot)` sin null guard de `saveManager` | Añadir comprobación de null |
| — | P1 | `_GameEncava/Audio/OptionsMenu.cs` (`OnEnable`) | Desactiva gameplay y nunca lo reactiva | Reactivar gameplay al cerrar opciones |
| — | P2 | `_GameEncava/Flow/SplineSpawnSelector.cs` | Entrada índice 4 con `roadBuilder` null; muchas entradas con peso 0 | Verificar tratamiento del null en `TryGetRandomSpawnPose`; revisar pesos |
| — | P2 | `_GameEncava/Economy/PerkService.cs` (escena) | `perkPool` con 6 de 7 assets (falta `HandlingBoost`); `deliveriesPerPerk` escena 2 vs default 3 | Cablear `HandlingBoost` o documentar omisión; documentar diferencia de `deliveriesPerPerk` |

> Líneas aproximadas: verificar en el código fuente antes de parchear.

---

## 🚀 Mejoras recomendadas (priorizadas)

**P0 (bloqueantes):** arreglar B-26 (FOV en boost), ShopScreen `IndexOutOfRange`, doble `InitCityRoutes`, `SaveController` null guard.

**P1 (alta):** `OptionsMenu` no reactiva gameplay, `PerkSeleccionScreen` botones obsoletos / null guard, `SplineSpawnSelector` entrada 4 null, `crashPenalty 0` revisar.

**P2 (media):** B-08 consistencia paradas, B-23 unificar `CityCallsUpdated`, B-24/B-25 nombres, `ReputationService.ResetForNewRun`, `PerkService` pool completo.

**P3 (baja):** renombrados cosméticos, documentación de valores de escena vs defaults.

---

## 🗑️ Afirmaciones obsoletas eliminadas de la documentación anterior

- `Main Level Scene.unity` (no existe)
- Timer de 5 s (real: 200 s en escena)
- `boostSpeed 20 < maxSpeed 50` (corregido: 22/38)
- Datos viejos de mejoras ×11/×6 (real: `bonusPerLevel`/`costGrowth`, max 6, base 100)
- "No hay UI de perks" (falso: `PerkSeleccionScreen`)
- "El guardado no se usa" (falso: `SaveController` activo)
- "AudioManager sin sonidos" (falso: 14 canciones, 12 cues, pool SFX)
- "RunFinished/RunResult sin verificar" (falso: implementados)
- Selector de splines de 8 entradas (real: 12)
- Falta de `ShopScreen.ChangeContainers` (existe)

---

## 🗓️ Fases sugeridas de trabajo

1. **Fase 1 (estabilidad):** P0 + null guards + `RefreshContainers` + doble `InitCityRoutes`.
2. **Fase 2 (jugabilidad):** `crashPeralty`, `OptionsMenu` reactivar, `PerkSeleccionScreen`, `SplineSpawnSelector` entrada 4.
3. **Fase 3 (calidad):** unificar eventos, nombres de archivos/clases, consistencia de paradas, `ResetForNewRun`.
4. **Fase 4 (contenido):** cablear `HandlingBoost`, revisar `deliveriesPerPerk`, perfiles de día/noche, más paradas/rutas.

---

*Metodología: cada bug listado se verificó contra el código fuente y la escena actuales antes de incluirlo. Si un comportamiento cambia, mover el ID entre tablas con evidencia.*
