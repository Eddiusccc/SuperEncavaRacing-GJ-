# Super Bus Racing: pendientes, bugs y mejoras

*Documento complementario de `Super Bus Racing diseño y guía técnica.md`. Analiza el estado real de `Main Level Scene`, los scripts de `Assets/_GameEncava` y los assets serializados a fecha del 22 de octubre de 2026.*

> **Alcance:** este documento no repite la guía de montaje ni todos los valores actuales; para eso está el documento técnico. Aquí se concentran las decisiones que faltan, los sistemas incompletos, los errores detectados y un orden de trabajo recomendado.
>
> **Importante:** los hallazgos salen de leer la escena, los scripts y los assets. No se ejecutó una partida completa en Unity para este análisis. Antes de dar un bug por confirmado en runtime, reproducirlo en el editor y revisar la consola.

---

## 1. Resumen ejecutivo

- El **núcleo jugable está montado**: bus físico, cámara, paradas, viajes, recompensas, tienda, HUD y playlist existen y están conectados por el `EventBus`.
- La **run actual no se puede jugar como se diseñó** porque `RunTimer.startTime` está en **5 segundos** en la escena.
- El **boost está invertido**: `BusConfig.boostSpeed = 20` es menor que `maxSpeed = 50`, así que activar el nitro baja el tope de velocidad.
- La **economía está descalibrada**: las mejoras usan multiplicadores como `1 + bonus × nivel`, con bonus de `10`, `5`, `4` o `1.1`. Comprar una mejora puede multiplicar una stat por 11 o por 6.
- **Tres sistemas están montados pero no se pueden usar de punta a punta:** perks (no hay UI de selección), guardado (nadie llama a `Save()`/`Load()`) y reputación (no hay feedback visual).
- **Falta presentación de juego:** no hay SFX, no hay resumen de resultados, el marcador no recibe puntaje real y varias pantallas/botones no existen.
- **Recomendación inmediata:** corregir los P0, hacer una pasada de valores, montar la selección de perks y activar el guardado. No añadir tráfico, carretera infinita ni personalización antes de cerrar el bucle principal.

---

## 2. Cómo leer este documento

### 2.1 Prioridades

| Prioridad | Significado | Cuándo se atiende |
| --- | --- | --- |
| **P0** | Rompe la demo, impide jugar o genera una excepción en el flujo principal. | Antes de cualquier playtest. |
| **P1** | El sistema existe pero no funciona como se diseñó, o falta una pieza esencial para el bucle. | Antes del vertical slice. |
| **P2** | Pulido, consistencia, feedback y deuda técnica que no bloquea la partida. | Durante el pulido o la jam si sobra tiempo. |
| **P3** | Contenido futuro, sistemas opcionales o ideas post-jam. | Después de cerrar el alcance. |

### 2.2 Convenciones

- **Verificado:** se comprobó en la escena, el script o el asset.
- **Riesgo:** el código permite el fallo, pero no se confirmó en ejecución.
- **Decisión pendiente:** no es un bug; falta definir la regla de diseño.
- Las rutas de script son relativas a `EncavaRacingGJ+/Assets/`.
- Las líneas citadas corresponden a los scripts actuales; si se editan, pueden desplazarse.

---

## 3. Bugs y ajustes P0

### B-01. La run dura 5 segundos

**Qué pasa:** `RunTimer` arranca con `startTime = 5` en la escena. El valor por defecto del script es 90, pero el override de la escena manda.

**Evidencia:** `_GameEncava/Flow/RunTimer.cs:7` define `90f`; la instancia de `GameManager` en `Main Level Scene` tiene `5`.

**Impacto:** al pulsar Jugar, el reloj llega a cero casi de inmediato y `RequestGameOver()` se dispara antes de que el jugador pueda recoger pasajeros. Todo el bucle de rutas queda inutilizado.

**Arreglo:** poner `startTime` en **90** (o en el valor de diseño que se elija) en el Inspector de `GameManager`. No basta con cambiar el script si la escena conserva el override.

**Aceptación:** al iniciar una run, el HUD muestra `01:30` y el jugador tiene tiempo suficiente para completar al menos un viaje.

---

### B-02. `AudioManager.instance` puede ser nulo en el arranque

**Qué pasa:** `GameFlow.Awake()` llama a `AudioManager.instance.StartPlaylist()` sin comprobar si la instancia existe. Unity no garantiza el orden de `Awake` entre objetos.

**Evidencia:** `_GameEncava/Flow/GameFlow.cs:73`; `_GameEncava/Ed/AudioManager.cs:15-18`.

**Impacto:** si `SoundManager` despierta después de `GameManager`, se lanza una `NullReferenceException` durante `Awake`. La música no arranca y la consola queda con un error que puede ocultar fallos posteriores.

**Arreglo:** añadir un `null` check y, si hace falta, un evento o una inicialización diferida:

```csharp
if (AudioManager.instance != null)
    AudioManager.instance.StartPlaylist();
```

Además, `AudioManager.StartPlaylist` debería validar que `playlist` no esté vacío y que el índice exista.

**Aceptación:** al entrar al menú no hay excepciones y suena la primera canción; si se elimina `SoundManager`, el juego sigue arrancando sin música.

---

## 4. Bugs y ajustes P1

### B-03. El boost reduce la velocidad máxima

**Qué pasa:** durante el boost, `BusMotor` usa `Stats.Get(BoostSpeed, config.boostSpeed)` como tope. En el asset, `boostSpeed = 20` y `maxSpeed = 50`.

**Evidencia:** `_GameEncava/Bus/BusMotor.cs:152-153`; `_GameEncava/Bus/BusConfig.asset`.

**Impacto:** al pulsar `LeftShift` el bus deja de poder superar 20 m/s, es decir, frena en lugar de acelerar. El nitro se siente como un castigo.

**Arreglo recomendado:**

1. Subir `boostSpeed` por encima de `maxSpeed` (por ejemplo, **65–70** si `maxSpeed` se queda en 50; o **35–40** si se baja `maxSpeed` a 30).
2. Añadir una salvaguarda en código para que el tope de boost nunca sea menor que el normal:

```csharp
float boostMax = Stats.Get(StatType.BoostSpeed, config.boostSpeed);
float max = IsBoosting ? Mathf.Max(normalMax, boostMax) : normalMax;
```

3. Decidir si `BoostSpeed` significa “tope absoluto” o “incremento sobre el tope normal”. Hoy el nombre y el uso no coinciden.

**Aceptación:** al activar el boost, la velocidad sube por encima del tope normal durante 1.5 s y luego vuelve suavemente al tope normal.

---

### B-04. Las mejoras multiplican las stats de forma absurda

**Qué pasa:** `UpgradeData.MultiplierFor(level) = 1 + bonusPerLevel × level`. Los assets tienen bonus muy altos: `UD - VEL = 10`, `UD - Capacity = 5`, `UD- Handling = 4`, `UD- Time = 3`, `UD - Accel = 1`, `UD- Brake = 1.1`.

**Evidencia:** `_GameEncava/Economy/UpgradeData.cs:15-16`; assets `UD - *.asset`.

**Impacto:**

- `UD - VEL` nivel 1: multiplicador 11 → 50 m/s pasa a 550 m/s.
- `UD - Capacity` nivel 1: multiplicador 6 → capacidad 10 pasa a 60.
- `UD- Time` nivel 1: multiplicador 4 → bonus de 4 s pasa a 16 s.
- `UD - Accel` nivel 1: multiplicador 2 → el doble de aceleración.
- `UD- Handling` nivel 1: multiplicador 5 → cinco veces el agarre.

El bus se vuelve incontrolable, la economía pierde sentido y la tienda deja de ser una progresión para convertirse en un interruptor de cheat.

**Arreglo recomendado:**

1. Cambiar la semántica a **porcentaje por nivel**: `bonusPerLevel` entre `0.08` y `0.15`.
2. O mantener los bonus actuales, pero cambiar la fórmula a algo como `1 + bonusPerLevel × level / 100` y documentarlo.
3. Revisar cada asset con una tabla de progresión antes de tocar código.
4. Añadir un tope o una curva de rendimiento decreciente si se quieren niveles altos.

**Valores de partida sugeridos:**

| Mejora | Stat | Bonus por nivel | Efecto a nivel 6 |
| --- | --- | --- | --- |
| Aceleración | `Acceleration` | `0.10` | ×1.60 |
| Capacidad | `Capacity` | `0.10` | ×1.60 (10 → 16) |
| Velocidad | `MaxSpeed` | `0.08` | ×1.48 (30 → 44) |
| Freno | `BrakeForce` | `0.12` | ×1.72 |
| Manejo | `Handling` | `0.10` | ×1.60 |
| Tiempo | `TimeBonus` | `0.15` | ×1.90 (4 s → 7.6 s) |

**Aceptación:** después de comprar una mejora, la stat sube de forma perceptible pero el bus sigue siendo controlable y la tienda muestra un porcentaje comprensible.

---

### B-05. Los perks no se pueden elegir

**Qué pasa:** `PerkService` publica `PerkOffered` cada 3 entregas y `SelectPerk` aplica el multiplicador, pero no hay ningún suscriptor de `PerkOffered` ni una pantalla que llame a `SelectPerk`.

**Evidencia:** `_GameEncava/Economy/PerkService.cs:64-90`.

**Impacto:** el sistema roguelite no existe en la práctica. El jugador nunca ve una elección, no se pausa el juego y el único perk (`Perk - SpeedBoost`) nunca se aplica. Además, el pool tiene un solo perk, así que no hay variedad real.

**Arreglo recomendado:**

1. Crear un panel `PerkSelectionScreen` con 3 botones.
2. Suscribirse a `PerkOffered` en `OnEnable` y desuscribirse en `OnDisable`.
3. Al recibir la oferta, pausar el flujo (`GameFlow.RequestPause()` o un estado dedicado) y mostrar las opciones.
4. Al pulsar, llamar a `PerkService.SelectPerk(choice)` y cerrar el panel.
5. Evitar que se ofrezcan perks ya activos o repetidos si el diseño no permite stack.
6. Añadir al menos 4–6 `PerkData` para que la elección tenga sentido.

**Aceptación:** a la tercera entrega aparece una elección de perks, el tiempo se detiene, elegir uno aplica el efecto y el panel no vuelve a aparecer hasta la siguiente oferta.

---

### B-06. El guardado está montado pero nunca se usa

**Qué pasa:** `Wallet`, `UpgradeService` y `ReputationService` implementan `ISaveable` y se registran en `SaveRegistry`, pero ninguna parte del proyecto llama a `SaveManager.Save()` ni a `SaveManager.Load()`.

**Evidencia:** `_Frameworks/Save/SaveManager.cs:56-118`; búsqueda de `Save(`/`Load(` sin llamadas desde gameplay.

**Impacto:** al cerrar el juego se pierden dinero, mejoras y reputación. Durante una misma sesión se mantienen porque la escena no se recarga, pero no hay progreso real entre partidas.

**Arreglo recomendado:**

1. Crear un `SaveController` en `GameManager` o añadir la lógica a `GameFlow`.
2. En `Start`, esperar a que todos los `OnEnable` se hayan registrado y llamar a `SaveManager.Instance.Load()`.
3. Guardar al entrar en `GameOver` o `Shop`, y al salir del juego (`OnApplicationQuit`/`OnApplicationPause`).
4. Añadir un botón de “Borrar progreso” con confirmación si se quiere permitir reiniciar la meta.
5. Decidir qué se guarda: dinero, mejoras y reputación sí; timer, viajes y perks de la run no.

**Aceptación:** comprar una mejora, cerrar el juego, abrirlo y comprobar que el dinero y el nivel de la mejora se conservan.

---

### B-07. La reputación se aplica a la parada de origen, no a la de destino

**Qué pasa:** `ReputationService` usa `e.OriginStop` para sumar o restar puntos. `FareBoard` también usa `f.Origin` para calcular el multiplicador de recompensa y para elegir la reputación del viaje.

**Evidencia:** `_GameEncava/Routes/ReputationService.cs:76-109`; `_GameEncava/Routes/FareBoard.cs:54`.

**Impacto:** la reputación de una parada sube cuando el jugador **recoge** pasajeros allí, no cuando los **entrega**. Además, el pago de un viaje depende de la reputación del origen, no del destino. Esto premia repetir recogidas en la misma parada y hace que la reputación del destino no importe.

**Arreglo recomendado:**

- Si la reputación representa “calidad del servicio en una parada”, lo natural es que suba/baje en el **destino**.
- Cambiar `e.OriginStop` por `e.DestinationStop` en `ReputationService`.
- Cambiar `reputation.GetReputationMultiplier(f.Origin)` por `f.Destination` en `FareBoard`.
- Si se decide mantener el origen, documentarlo explícitamente y renombrar la UI para que el jugador entienda que la reputación es de la parada de recogida.

**Aceptación:** después de entregar pasajeros en una parada, el nivel de esa parada cambia y el siguiente viaje hacia ella usa el multiplicador actualizado.

---

### B-08. Las cinco paradas se llaman igual

**Qué pasa:** las cinco instancias de `Parada Terminal.prefab` conservan `stopName = "Calle del Hambre"`. `CityRouteManager` les asigna índices en runtime, pero no les cambia el nombre.

**Evidencia:** prefab `_GameEncava/Routes/Parada Terminal.prefab`; instancias en `Main Level Scene`.

**Impacto:** la flecha y cualquier futuro panel de destino muestran siempre el mismo nombre. El jugador no puede distinguir paradas ni aprender la ciudad.

**Arreglo recomendado:** asignar nombres únicos en el Inspector de cada instancia (`Terminal`, `Mercado`, `Plaza`, `Barrio`, `Mirador`) o añadir un `stopDisplayName` por instancia. Si se generan paradas en runtime, asignar el nombre desde una tabla de datos.

**Aceptación:** cada parada tiene un nombre distinto y la flecha muestra el nombre correcto al cambiar de objetivo.

---

### B-09. La tienda no valida referencias ni cantidad de contenedores

**Qué pasa:** `ShopScreen.RefreshContainers` recorre `datas.Length` y escribe en `containers[i]` sin comprobar que `containers` tenga suficientes elementos. `Awake` usa `refreshButton.onClick` sin comprobar que `refreshButton` no sea nulo. `GameFlow.RequestShop` hace `FindAnyObjectByType<ShopScreen>().ChangeContainersFirstTime()` sin comprobar el resultado.

**Evidencia:** `_GameEncava/UI/ShopScreen.cs:24-41`, `:53-62`; `_GameEncava/Flow/GameFlow.cs:145-149`.

**Impacto:** si falta una referencia, se desactiva la pantalla o se cambia el número de contenedores, aparecen `NullReferenceException` o `IndexOutOfRangeException` al abrir/refrescar la tienda.

**Arreglo recomendado:**

1. Validar `refreshButton`, `wallet`, `upgradeService`, `containers` y cada contenedor en `Awake`/`OnValidate`.
2. Limitar el bucle a `Mathf.Min(datas.Length, containers.Length)`.
3. En `RequestShop`, cachear la referencia a `ShopScreen` y comprobar `null` antes de llamar.
4. Quitar el `Debug.Log(datas.Length)` de producción.
5. Evitar refrescar si no hay opciones válidas o si el catálogo está vacío.

**Aceptación:** abrir y refrescar la tienda no genera errores aunque falte un contenedor o una referencia opcional.

---

### B-10. El refresco de tienda puede repetir o vender mejoras al máximo

**Qué pasa:** `UpgradeService.ReturnRandomUpgradeDataArray` elige mejoras al azar y solo intenta evitar duplicados 10 veces por hueco. No filtra mejoras que ya están al nivel máximo ni comprueba que el catálogo tenga al menos 3 elementos.

**Evidencia:** `_GameEncava/Economy/UpgradeService.cs:35-71`.

**Impacto:** la tienda puede mostrar la misma mejora dos o tres veces. También puede ofrecer una mejora que el jugador ya no puede comprar, desperdiciando una de las tres opciones. Si el catálogo está vacío, `Random.Range(0, 0)` puede lanzar un error al indexar.

**Arreglo recomendado:**

```text
1. Construir una lista de candidatos válidos:
   - no nulos
   - con id no vacío
   - con Level(u) < u.maxLevel
2. Barajar esa lista una sola vez.
3. Tomar Mathf.Min(quant, candidatos.Count).
4. Si no hay candidatos, no cobrar refresco y mostrar un mensaje.
```

**Aceptación:** con 3 o más mejoras disponibles, la tienda nunca repite una opción; las mejoras al máximo no aparecen; refrescar sin candidatos no cobra.

---

## 5. Bugs y deuda técnica P2/P3

| ID | Prioridad | Problema | Evidencia | Impacto | Arreglo sugerido |
| --- | --- | --- | --- | --- | --- |
| B-11 | P2 | `RunResetter` no resetea la rotación del bus | `_GameEncava/Flow/RunResetter.cs:42-43` | Si la run termina con el bus girado o volcado, la siguiente empieza mirando a cualquier lado. | Asignar `rb.rotation = startRotation` (o `Quaternion.identity`) y añadir un `startRotation` serializado. |
| B-12 | P2 | `RunResetter` no limpia el estado interno del bus | `_GameEncava/Bus/BusMotor.cs:58`, `:134-138` | Un boost activo, el steer o el cooldown pueden sobrevivir al reinicio. | Añadir `BusMotor.ResetRuntimeState()` y llamarlo desde `RunResetter`. |
| B-13 | P2 | `CityRouteManager` se inicializa dos veces en el primer arranque | `_GameEncava/Routes/CityRouteManager.cs:82-93` | `Start()` genera llamadas y el primer `Playing` vuelve a llamar `InitCityRoutes()`. No acumula porque `FareBoard.ClearAll()`, pero es trabajo duplicado y puede mostrar indicadores en el menú. | Quitar `Start()` o usar un flag `initialized`; inicializar rutas solo al entrar en `Playing`. |
| B-14 | P2 | La flecha apunta a la primera parada de bajada, no a la más cercana | `_GameEncava/Routes/CityRouteManager.cs:294-307` | El jugador puede recibir una ruta mucho más larga que otra disponible. | Elegir la parada de bajada con menor distancia al bus (o la de mayor prioridad de diseño). |
| B-15 | P2 | Los viajes esperando no caducan | `_GameEncava/Routes/FareBoard.cs:33-36`, `:64-75` | La ciudad se llena de viajes antiguos; no hay presión por atender una parada. | Añadir paciencia/timeout por `Fare` o un máximo de viajes por parada. |
| B-16 | P2 | La playlist puede tener clips duplicados o vacíos | `_GameEncava/Ed/AudioManager.cs:58-67`; asset de escena | `latin1` y `latin2` usan el mismo `AudioClip`. Si `playlist` está vacía, `StartPlaylist()` falla al indexar. | Validar longitud e índice; asignar clips distintos; mostrar advertencia si un clip es nulo. |
| B-17 | P2 | No hay SFX de gameplay | `_GameEncava/Ed/AudioManager.cs:130-156`; `sounds` vacío en escena | Choques, entregas, boost y UI no tienen sonido. | Rellenar `sounds` y llamar a `PlaySFX` desde los eventos (`BusCrashed`, `FareDelivered`, `UpgradeBought`, botones). |
| B-18 | P2 | `ScoreWidget` no recibe puntaje real | `_GameEncava/UI/UITestPublisher.cs:12` | El HUD muestra “Puntos” solo si se usa el publicador de pruebas; no representa la partida. | Implementar un `ScoreService` o eliminar el widget hasta definirlo. |
| B-19 | P2 | `CityStopsWidget` no está montado | `_GameEncava/UI/CityStopsWidget.cs` | Los eventos de conteo se publican, pero no se muestran. | Añadirlo al HUD y asignar sus etiquetas. |
| B-20 | P2 | `GameOverScreen` está vacío y no se usa | `_GameEncava/UI/GameOverScreen.cs` | La pantalla de fin de run no muestra resumen, puntaje ni progreso. | Implementar resumen o eliminar la clase y usar `UIScreen` base. |
| B-21 | P2 | `MediaPlayer` no valida botones | `_GameEncava/Ed/MediaPlayer.cs:11-15` | Si falta un botón, `Awake` lanza excepción. | Añadir `null` checks o validación en `OnValidate`. |
| B-22 | P2 | `BusStat.asset` está huérfano y el sistema legacy no está conectado | `Assets/Data/Bus/BusStat.asset`, `Assets/Scripts/Upgrades/BusStatSO.cs`, `UpgradeHandler.cs` | El asset y `BusStatSO` existen y el GUID coincide, pero `UpgradeHandler` no está montado y el flujo activo usa `_GameEncava/Economy/UpgradeService`. | Borrar el asset legacy o montar/conectar `UpgradeHandler` si se quiere recuperar ese sistema. |
| B-23 | P2 | `CityCallsUpdated` está duplicado | `_Frameworks/Core/Events/CityCallsUpdated.cs:4` y `_GameEncava/Routes/RouteEvents.cs:105` | Dos structs globales con el mismo nombre en ensamblados distintos; confunde y puede provocar errores al añadir suscriptores. | Dejar una sola definición (preferiblemente en el Framework) o eliminar la copia sin uso. |
| B-24 | P2 | Hay dos `InteractPromtWidget` con las mismas referencias | `Main Level Scene` | Actualizaciones duplicadas y jerarquía confusa. | Quitar uno o separar sus etiquetas si se quieren dos prompts distintos. |
| B-25 | P2 | El nombre del archivo `MainManuScreen.cs` tiene un typo | `_GameEncava/UI/MainManuScreen.cs` | La clase se llama `MainMenuScreen`; el archivo no. No rompe la compilación, pero confunde. | Renombrar el archivo a `MainMenuScreen.cs`. |
| B-26 | P2 | El evento `BusSpeedChanged` publica el máximo normal durante el boost | `_GameEncava/Bus/BusMotor.cs:242` | `BusCameraFX` calcula el ratio contra `normalMax` aunque el bus vaya más rápido; el FOV se satura. | Publicar el tope actual (`max`) o añadir un campo `IsBoosting`. |
| B-27 | P3 | `ResetForNewRun` de reputación está vacío | `_GameEncava/Routes/ReputationService.cs:115-118` | La reputación persiste entre runs sin una decisión explícita. | Decidir si es meta-progresión (dejarlo) o reinicio de run (implementarlo). |
| B-28 | P3 | El pitch tiene escapes literales de Markdown | `DocsYisus/Pitch SuperBusRacing.md` | Se ven `\#` y `\*\*` al presentar el documento; conviene revisar también la codificación. | Limpiar los escapes y guardarlo en UTF-8. |

---

## 6. Información que falta o está sin decidir

### 6.1 Promesas del pitch frente al estado actual

| Promesa del pitch | Estado actual | Decisión pendiente |
| --- | --- | --- |
| Roguelite con ventajas/perks | Un solo perk, sin UI de selección | Definir cuántos perks, cada cuántas entregas, si se acumulan y cuántos se ofrecen. |
| Puntos y puntuaciones altas | Solo dinero; `ScoreWidget` sin fuente real | Definir fórmula de score, récord y pantalla de resultados. |
| Rutas alternativas | Viajes aleatorios entre paradas; no hay elección de ruta | Decidir si el jugador elige destino, si hay rutas óptimas o si todo es aleatorio. |
| Explorar lugares icónicos | Ciudad estática con 5 paradas sin nombres únicos | Definir nombres, zonas y puntos de interés. |
| Personalización de buses | No implementada | Decidir si entra en la jam o queda como post-lanzamiento. |
| Más mapas, habilidades y desafíos | No implementado | Priorizar después del vertical slice. |
| Competencia entre buses | No hay IA ni oponente | Aclarar si “Racing” es solo tono o si habrá carrera. |
| Esencia musical latinoamericana | Playlist montada, sin SFX ni créditos visibles | Definir licencias, créditos y si la música reacciona al gameplay. |
| Localización | Solo español | Dejar para post-lanzamiento, pero evitar textos hardcodeados en exceso. |

### 6.2 Reglas que faltan definir

1. **Condición de victoria:** ¿la run termina solo por tiempo o hay una meta de entregas/dinero/reputación?
2. **Duración objetivo:** 90 s, 3 minutos, 5 minutos. Afecta al timer, al spawn y a la economía.
3. **Score:** qué suma (entregas, rapidez, pasajeros, reputación, combo) y dónde se muestra.
4. **Reputación:** ¿es de origen o destino? ¿Persiste entre runs? ¿Se guarda? ¿Cómo la ve el jugador?
5. **Pasajeros:** ¿esperan para siempre? ¿Se enfadan? ¿Bajan si el bus tarda?
6. **Mejoras:** ¿son permanentes o de run? ¿Hay rarezas? ¿Se pueden vender/reembolsar?
7. **Perks:** ¿se eligen cada 3 entregas? ¿Se pueden repetir? ¿Máximo de perks activos?
8. **Ruta:** ¿el jugador elige la próxima parada o el sistema impone la primera?
9. **Guardado:** ¿solo meta-progresión o también estado de run? ¿Autosave o manual?
10. **Plataforma/input:** PC con teclado/mando; decidir si se aspira a móvil o consola.
11. **Contenido:** cuántas paradas, cuántos viajes por run y cuántas mejoras debe haber como mínimo.
12. **Audio:** licencias, créditos y mezcla música/SFX.

---

## 7. Sistemas no implementados o parciales

| Sistema | Estado | Qué falta | Prioridad |
| --- | --- | --- | --- |
| Selección de perks | Parcial | Panel de 3 opciones, pausa, llamada a `SelectPerk`, más perks. | P1 |
| Guardado/carga | Montado, inactivo | Llamar a `Save()`/`Load()`, decidir autosave y borrado. | P1 |
| Reputación en UI | Parcial | Widget o feedback al cambiar `StopReputationChanged`. | P2 |
| Conteo de paradas | Parcial | Montar `CityStopsWidget` en el HUD. | P2 |
| Score y resultados | Parcial | Fuente de score, resumen de run, récord. | P2 |
| SFX de gameplay | No integrado | Entradas en `sounds` y llamadas desde eventos. | P2 |
| Pasajeros visuales | Parcial | Llamar a `SpawnVisualPassengersAtStop`, gestionar pool y limpieza. | P2 |
| Pantalla de Game Over | Parcial | Resumen, botones Menú/Salir, datos de run. | P2 |
| Botones Menú/Salir | Parcial | Añadir en GameOver y Shop; cablear `RequestMenu` y quit. | P2 |
| Tutorial/onboarding | No integrado | Explicar frenar en parada, capacidad, boost y timer. | P2 |
| Tráfico | No integrado | Prefab, spawner, reglas de colisión y rendimiento. | P3 |
| Carretera infinita | No integrado | `RoadStreamer` desactivado y sin referencias; la ciudad ya es fija. | P3 |
| Diálogo | Montado, sin contenido | NPC, `DialogueRequested`, datos y UI contextual. | P3 |
| Interacción | Montado, desactivado | Activar `Interactor`, capa `Interact`, `IInteractable`. | P3 |
| 2.5D/billboards | No integrado | `Billboard`, sprites, sorting y arte. | P3 |
| Personalización | No implementado | Sistema de skins, tienda y guardado. | P3 |
| Leaderboard/récords | No implementado | Persistencia, UI y anti-cheat básico. | P3 |
| Localización | No implementado | Extracción de textos y tablas. | P3 |

### 7.1 Orden recomendado para cerrar sistemas

1. **Perks:** UI + pausa + selección + 4–6 datos.
2. **Guardado:** carga al inicio, guardado en GameOver/Shop/quit.
3. **Feedback:** reputación, conteo de paradas, timer bajo, entrega y choque.
4. **Resultados:** score, resumen y récord.
5. **Presentación:** SFX, VFX y música.
6. **Contenido:** nombres de paradas, más variedad de viajes y perks.
7. **Opcionales:** tráfico, diálogo, personalización.

---

## 8. Mejoras recomendadas

### 8.1 Gameplay

- **Elección de destino:** permitir al jugador elegir entre 2–3 viajes activos en una parada, en lugar de imponer el primero. Aumenta la agencia y el riesgo.
- **Paciencia de pasajeros:** cada grupo espera un tiempo limitado; si se agota, se pierde la tarifa o baja la reputación. Crea presión sin depender solo del timer.
- **Racha de entregas:** multiplicador por entregas consecutivas a tiempo; se rompe al chocar o llegar tarde.
- **Riesgo/recompensa:** bonus por entregar con poco tiempo restante o por recoger grupos grandes.
- **Daño visual:** abolladuras, humo o chispas tras choques fuertes; no tiene que afectar a la física.
- **Feedback de choque:** screen shake, flash, SFX y texto flotante con el tiempo perdido.
- **Recompensa por precisión:** bonus por detenerse cerca del centro de la parada o por no chocar en el trayecto.

### 8.2 Economía y progresión

- **Rarezas de mejora:** común, rara, épica; afecta a probabilidad y precio.
- **Refresco con costo creciente:** hoy cuesta 3 $ siempre; puede subir por uso dentro de la misma tienda.
- **Reembolso/venta:** permitir deshacer una compra con penalización, útil para experimentar.
- **Mejoras de run vs meta:** separar lo permanente (dinero/mejoras) de lo temporal (perks).
- **Curva de costos:** validar que el jugador puede comprar algo tras 2–3 runs, no tras 20.
- **Transparencia:** mostrar “+10%” y el valor antes/después, no el multiplicador bruto.

### 8.3 UI/UX

- **Minimapa o lista de paradas:** la flecha sola no basta para planificar.
- **Nombre y distancia del destino:** asignar `labelStopName` y `labelDistance` en `WaypointArrow`.
- **Aviso de timer bajo:** cambiar color y reproducir un latido por debajo de 10 s.
- **Resumen de run:** entregas, pasajeros, dinero ganado, mejor tiempo, reputación y récord.
- **Tutorial contextual:** un cartel al inicio que explique “frena en la parada”, “recoge pasajeros”, “mejora el bus”.
- **Accesibilidad:** no depender solo del color para pickup/dropoff; añadir iconos y texto.
- **Pausa con opciones:** volumen de música/SFX, sensibilidad, calidad.
- **Confirmación de salida:** evitar cerrar el juego por accidente.
- **Botones faltantes:** Menú desde GameOver/Shop y Salir del juego.

### 8.4 Presentación y audio

- **SFX mínimos:** crash, pickup, delivery, boost, click de UI, timer bajo, compra.
- **Motor y ambiente:** loop de motor con pitch según velocidad; ambiente de ciudad.
- **Música:** evitar clips duplicados, hacer fade correcto y añadir créditos.
- **VFX:** líneas de velocidad, polvo, chispas y humo.
- **Feedback de pasajeros:** animación de subida/bajada y sonido de puerta.

### 8.5 Técnica

- **Validación de datos:** `OnValidate` en `BusConfig`, `UpgradeData` y `PerkData` para evitar valores imposibles (`boostSpeed < maxSpeed`, bonus negativos, costos 0).
- **Cachear referencias:** no llamar a `FindAnyObjectByType` en cada click o cambio de estado.
- **EventBus depurable:** un panel o log con toggle para ver eventos publicados.
- **Tests de fórmulas:** `FareCalculator`, `UpgradeData.CostFor/MultiplierFor` y `ReputationService` son candidatos ideales para pruebas puras.
- **Guardado versionado:** añadir `version` al `SaveContainer` y migraciones.
- **Pooling:** reutilizar pasajeros, textos flotantes y SFX.
- **Perfilado:** medir `FixedUpdate` del bus, raycasts, UI y física antes de añadir tráfico.
- **Limpieza:** eliminar assets/scripts legacy que no se usan o marcarlos claramente.

### 8.6 Contenido

- **Paradas con identidad:** nombres, carteles, colores y zonas de la ciudad.
- **Más variedad de viajes:** grupos grandes, viajes largos, pasajeros con bonus.
- **Eventos de ciudad:** hora punta, lluvia, mercado, manifestación; modifican spawn o tráfico.
- **Buses desbloqueables:** velocidad, capacidad, manejo y estética.
- **Logros:** primera entrega, 10 pasajeros, run sin choques, etc.

---

## 9. Consejos prácticos para la jam

1. **No añadas tráfico, carretera infinita ni diálogo** hasta que el bucle de recoger → entregar → cobrar → mejorar → repetir sea divertido durante 3 minutos.
2. **Arregla primero el timer y el boost.** Son dos cambios de una línea que transforman la experiencia.
3. **No confíes en los valores por defecto del script.** La escena puede tener overrides; revisa siempre el Inspector del objeto.
4. **Haz una tabla de economía** con distancia, pasajeros, tiempo y recompensa antes de tocar assets.
5. **Un solo cambio de balance por prueba.** Si cambias timer, velocidad y precios a la vez, no sabrás qué funcionó.
6. **Prueba en build, no solo en editor.** El input, la escena de build y el guardado se comportan distinto.
7. **Mira la consola antes de cada playtest.** Un `NullReferenceException` en `Awake` puede desactivar sistemas sin que se note.
8. **Deja el legacy desactivado y señalizado.** `RoadStreamer`, `TrafficCar`, `Billboard` y `Interactor` no deberían confundir al equipo.
9. **Usa nombres únicos en las paradas** antes de mostrar la flecha en una demo.
10. **Si el tiempo aprieta, recorta contenido, no claridad.** Es mejor 5 paradas que se entiendan que 20 que se confundan.

---

## 10. Roadmap sugerido

### Fase 0 — Desbloquear la demo (1–2 horas)

- [ ] `RunTimer.startTime = 90`.
- [ ] `BusConfig.boostSpeed > maxSpeed` y guarda en código.
- [ ] `null` check en `AudioManager.instance` y en `ShopScreen`/`refreshButton`.
- [ ] Nombres únicos de las 5 paradas.
- [ ] Revisar consola al arrancar.

**Salida:** se puede jugar una run completa sin errores críticos.

### Fase 1 — Demo jugable (1–2 días)

- [ ] Rebalancear mejoras a porcentajes.
- [ ] Montar `labelStopName`, `labelDistance` y `arrowRenderer` en `WaypointArrow`.
- [ ] Añadir SFX mínimos de choque, entrega y boost.
- [ ] Ocultar o conectar `ScoreWidget`/`CityStopsWidget`.
- [ ] Quitar `Debug.Log` y referencias duplicadas.
- [ ] Prueba de 5 minutos con alguien que no conozca el juego.

**Salida:** una persona nueva entiende qué hacer y completa varios viajes.

### Fase 2 — Vertical slice (3–5 días)

- [ ] UI de selección de perks con pausa.
- [ ] Guardado/carga y botón de borrar progreso.
- [ ] Reputación visible y decidida (origen o destino).
- [ ] Resumen de Game Over con score y récord.
- [ ] Botones Menú/Salir.
- [ ] Al menos 4 perks y 6 mejoras equilibradas.
- [ ] Pruebas de economía para 3 runs seguidas.

**Salida:** el bucle roguelite se entiende y deja progresión.

### Fase 3 — Pulido (1–2 semanas)

- [ ] VFX y feedback de impacto.
- [ ] Tutorial contextual.
- [ ] Ajustes de cámara, FOV y velocidad.
- [ ] Optimización y perfilado.
- [ ] Más contenido de paradas/viajes.
- [ ] Build de entrega y pruebas en máquina limpia.

### Fase 4 — Post-jam

- Tráfico, personalización, más mapas, localización, leaderboard, logros y Steam.

---

## 11. Plan de pruebas

### Arranque

- [ ] El juego abre en `Menu` sin excepciones.
- [ ] La música empieza y se puede pausar/cambiar.
- [ ] `Wallet` muestra 500 $.
- [ ] El HUD no se ve en el menú.
- [ ] La consola no muestra errores de assets rotos.

### Inicio de run

- [ ] `RequestStart` entra en `Playing` con `timeScale = 1`.
- [ ] El timer muestra 01:30 (o el valor elegido).
- [ ] El bus aparece en la posición inicial y mira en una dirección segura.
- [ ] Hay 2 viajes iniciales.
- [ ] El HUD muestra velocidad, dinero, tiempo y pasajeros.

### Conducción

- [ ] Acelerar, frenar, girar y reversa funcionan.
- [ ] El bus sube rampas y no atraviesa el suelo.
- [ ] El boost acelera por encima del tope normal y respeta el cooldown.
- [ ] Un choque fuerte resta tiempo una sola vez.
- [ ] El FOV no se vuelve loco a alta velocidad.

### Rutas y pasajeros

- [ ] Frenar dentro de una parada la sirve.
- [ ] Los pasajeros suben si caben y bajan en su destino.
- [ ] El dinero, el bonus de tiempo y la reputación cambian.
- [ ] La flecha apunta a la parada correcta y muestra su nombre.
- [ ] Los indicadores de pickup/dropoff se actualizan.
- [ ] `CityStopsWidget` muestra los conteos (si se monta).

### Economía

- [ ] La tienda muestra 3 mejoras y el dinero actual.
- [ ] Comprar resta dinero, sube nivel y aplica la stat.
- [ ] Una mejora al máximo no se puede volver a comprar.
- [ ] Refrescar cuesta lo indicado y no repite opciones.
- [ ] El texto muestra porcentajes comprensibles.
- [ ] La progresión sigue siendo justa tras 3 runs.

### Perks

- [ ] A la tercera entrega se publica `PerkOffered`.
- [ ] El juego se pausa y aparece la elección.
- [ ] Elegir un perk lo aplica y cierra el panel.
- [ ] El perk se limpia al reiniciar la run.
- [ ] No se ofrecen perks duplicados si no se permite stack.

### Guardado

- [ ] Al comprar y salir, el dinero y la mejora se conservan.
- [ ] Al reiniciar, la reputación se conserva o se reinicia según la decisión.
- [ ] `ClearSave` borra el progreso.
- [ ] Cargar una partida no deja valores por defecto pisando los guardados.

### UI y audio

- [ ] Pausa/reanudar no reinicia el timer.
- [ ] GameOver permite reintentar y abrir la tienda.
- [ ] GameOver/Shop permiten volver al menú y salir.
- [ ] No hay botones duplicados ni referencias vacías.
- [ ] Los SFX de choque, entrega y boost suenan.
- [ ] La playlist no repite el mismo clip con otro nombre.

### Build

- [ ] `Main Level Scene` es la única escena de build necesaria.
- [ ] `AudioScene` y `UpgradeScene` no se añaden por accidente.
- [ ] El juego funciona en una build limpia, no solo en el editor.
- [ ] La escena principal y sus `.meta` están versionados en git.

---

## 12. Valores de partida recomendados

Estos valores son un punto de partida para probar, no una verdad absoluta. Ajustar con playtests.

| Parámetro | Actual | Recomendado | Motivo |
| --- | --- | --- | --- |
| `RunTimer.startTime` | 5 | 90–120 | Permite completar varios viajes. |
| `RunTimer.crashPenalty` | 2 | 2–3 | Castiga sin arruinar la run. |
| `BusConfig.maxSpeed` | 50 | 28–35 | 50 m/s es 180 km/h; difícil de controlar en ciudad. |
| `BusConfig.boostSpeed` | 20 | 60–70 (si max 50) o 38–42 (si max 32) | Debe superar el tope normal. |
| `BusConfig.acceleration` | 10 | 8–12 | Mantener respuesta arcade. |
| `BusConfig.crashImpactThreshold` | 6 | 5–8 | Ajustar según sensación de choque. |
| `FareBoard.baseCapacity` | 10 | 10–12 | Permite 2–3 grupos sin trivializar. |
| `FareBoard.baseBonusTime` | 4 | 3–5 | Recompensa sin hacer el timer infinito. |
| `CityRouteManager.initialActiveCalls` | 2 | 2 | Buen inicio. |
| `CityRouteManager.maxActiveCalls` | 3 | 4–6 | Más variedad y decisiones. |
| `CityRouteManager.difficultyInterval` | 60 | 30–45 | La dificultad sube antes. |
| `CityRouteManager.spawnIntervalRange` | 3–8 | 2–6 | Más ritmo si el timer es corto. |
| `ReputationService.pointsPerLevel` | 100 | 80–120 | Ajustar a la duración de run. |
| `ReputationService.onTimeReputationGain` | 25 | 20–30 | Que subir nivel sea alcanzable. |
| `ReputationService.lateReputationLoss` | 15 | 10–20 | Castigo visible pero no fatal. |
| `UpgradeData.bonusPerLevel` | 1–10 | 0.08–0.15 | Progresión porcentual. |
| `UpgradeData.baseCost` | 100 | 75–150 | Primera compra alcanzable. |
| `UpgradeData.costGrowth` | 2–3 | 1.5–2.0 | Curva más suave. |
| `PerkService.deliveriesPerPerk` | 3 | 3–5 | Depende de la duración de run. |
| `ShopScreen.refreshCost` | 3 | 3–5 | Evitar refrescos infinitos. |
| `Wallet.startingMoney` | 500 | 300–500 | Permitir una compra inicial sin regalar todo. |

---

## 13. Decisiones recomendadas

| Tema | Recomendación | Por qué |
| --- | --- | --- |
| Reputación | Usar la parada de **destino** | Representa la calidad del servicio donde se entrega. |
| Guardado | Meta-progresión persistente; run no persistente | Evita guardar estados a medias y mantiene el incentivo de jugar. |
| Timer | 90 s, +4 s por entrega, −2 s por choque | Run corta, clara y con margen para 3–5 viajes. |
| Score | Entregas × pasajeros × tiempo + bonus de racha | Fácil de explicar y de mostrar en resultados. |
| Perks | Cada 3 entregas, 3 opciones, sin duplicados activos | Elección frecuente pero no constante. |
| Mejoras | Porcentaje por nivel, máximo 6 | Progresión legible y controlable. |
| Boost | Tope absoluto mayor que el normal | Evita el bug actual y se entiende mejor. |
| Ruta | Flecha a la bajada más cercana; si no hay, a la recogida más cercana | Reduce frustración y da agencia. |
| Paradas | Nombres únicos y datos por instancia | La UI y el jugador necesitan referencias claras. |
| Legacy | No integrar tráfico/carretera infinita en la jam | No aportan al bucle principal y consumen tiempo. |

---

## 14. Riesgos de proyecto

- **La escena principal no está trackeada en git (al cierre de este análisis).** `Assets/Scenes/Main Level Scene.unity` aparece como archivo nuevo sin seguimiento; las escenas antiguas aparecen borradas. Confirmar que la escena y su `.meta` se añadan al repositorio antes de seguir trabajando.
- **La carpeta `DocsYisus` está ignorada por git.** `.gitignore:79` contiene `/docsYisus`; los documentos no se versionan por defecto. Si se quieren entregar o compartir desde el repositorio, forzar su inclusión o ajustar la regla.
- **Solo hay una escena en Build Settings.** Correcto para la demo, pero si se añaden `AudioScene` o `UpgradeScene` sin querer, se duplicarán managers.
- **Assets y scripts legacy.** `BusStat.asset` y `BusStatSO` existen y coinciden, pero `UpgradeHandler` no está montado; `RoadStreamer`, `TrafficCar`, `Billboard`, `BusSpriteSteering`, `CarController` e `InputController` no están integrados. Mantenerlos desactivados y fuera del flujo.
- **Duplicados de eventos.** `CityCallsUpdated` existe en dos ensamblados; si se empieza a usar, puede haber confusión de tipos.
- **Documentación desactualizada.** El pitch tiene escapes literales y el documento técnico debe actualizarse si cambian los valores recomendados.
- **Sin pruebas automatizadas.** Las fórmulas de economía y la FSM son candidatas a tests; si no se añaden, al menos crear una checklist manual reproducible.

---

## 15. Referencias rápidas

### Documentos

- `DocsYisus/Super Bus Racing diseño y guía técnica.md`: arquitectura, montaje y valores actuales.
- `DocsYisus/Pitch SuperBusRacing.md`: intención de diseño y alcance del pitch.

### Scripts citados

| Tema | Archivo |
| --- | --- |
| Flujo | `_GameEncava/Flow/GameFlow.cs`, `RunTimer.cs`, `RunResetter.cs` |
| Bus | `_GameEncava/Bus/BusMotor.cs`, `BusConfig.cs`, `BusGroundCheck.cs`, `BusStats.cs` |
| Rutas | `_GameEncava/Routes/CityRouteManager.cs`, `FareBoard.cs`, `FareCalculator.cs`, `ReputationService.cs`, `BusStop.cs` |
| Economía | `_GameEncava/Economy/UpgradeData.cs`, `UpgradeService.cs`, `PerkService.cs`, `Wallet.cs` |
| UI | `_GameEncava/UI/ShopScreen.cs`, `UIFlowController.cs`, `WaypointArrow.cs`, `CityStopsWidget.cs` |
| Audio | `_GameEncava/Ed/AudioManager.cs`, `MediaPlayer.cs` |
| Guardado | `_Frameworks/Save/SaveManager.cs`, `SaveRegistry.cs`, `ISaveable.cs` |
| Legacy/soporte | `Assets/Scripts/Passenger/PassengerHandler.cs`, `Passenger.cs`, `Upgrades/BusStatSO.cs`, `UpgradeHandler.cs`, `Car/CarController.cs`, `Input/InputController.cs` |

### Assets citados

- `_GameEncava/Bus/BusConfig.asset`
- `_GameEncava/Economy/UD - *.asset`
- `_GameEncava/Economy/Perk - SpeedBoost.asset`
- `_GameEncava/Routes/Parada Terminal.prefab`
- `Assets/Scenes/Main Level Scene.unity`
- `Assets/Data/Bus/BusStat.asset`

---

*Documento de trabajo. Actualizar cuando se corrijan los P0/P1 o cuando se tomen las decisiones de diseño pendientes.*
