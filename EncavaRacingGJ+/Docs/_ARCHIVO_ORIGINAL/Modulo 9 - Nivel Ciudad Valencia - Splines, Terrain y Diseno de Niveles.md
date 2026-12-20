# Modulo 9 - Nivel Ciudad Valencia (Splines + Terrain)

Diseño de niveles total para **SuperEncavaRacing / SuperBusRacing**: una ciudad venezolana al estilo **Valencia, Carabobo**, construida con **Unity Splines** para las vías y **Terrain + Terrain Tools** para montañas, rampas y túneles.

> **"Chevere" = que esté bueno, bien hecho, con estilo.** Este módulo te lleva desde cero hasta una escena jugable, bonita y optimizada, integrada con los sistemas que ya tienes (`BusMotor`, `CityRouteManager`, `WaypointArrow`, `RoadStreamer`).

---

## 0. Qué vamos a construir

Un **mapa ciudad cerrado** (no infinito) con:
- Red vial principal y secundarias dibujadas con **Splines** (curvas suaves, cruces, glorietas).
- **Montañas** alrededor de la ciudad (estilo Cordillera de la Costa / Parque San Esteban) hechas con **Terrain**.
- **Rampas** pronunciadas que el bus ya puede subir gracias a `BusMotor` (sigue normales del terreno).
- **Túneles** bajo la montaña (ProBuilder + Terrain agujereado).
- Paradas de bus ("paradas por puesto"), tráfico, semáforos, edificios coloniales y vegetación tropical.
- Iluminación cálida tipo atardecer caribeño/valenciano.

---

## 1. Paquetes que necesitas

Abre **Window > Package Manager** (en modo "Packages: Unity Registry") e instala/verifica:

| Paquete | Estado en tu proyecto | Para qué |
|---------|----------------------|----------|
| `com.unity.splines` | ❌ FALTA — instalar | Ejes de vías, animación sobre curva, herramientas de ruta |
| `com.unity.terrain-tools` | ✅ Ya instalado | Escultar montañas, pintar texturas, rampas |
| `com.unity.probuilder` | ✅ Ya instalado | Túneles, puentes, edificios bloqueados rápido |
| `com.unity.render-pipelines.universal` | ✅ Ya instalado | Render URP, iluminación y post-proceso |
| `com.unity.ai.navigation` | (opcional) | NavMesh para peatones/tráfico AI |

**Instala Splines:** Package Manager > Unity Registry > buscar "Splines" > Install.

---

## 2. Referencias reales de Valencia (para que quede "chevere")

Antes de tocar Unity, reúne referencias (Google Maps, fotos, videos). Puntos clave de Valencia, Carabobo:

- **Av. Bolívar** — vía principal, eje recto con glorietas.
- **Universidad de Carabobo** — campus con edificios y áreas verdes.
- **Parque Negra Hipólita / Parque Metropolitano** — pulmón central.
- **Plaza Bolívar y Teatro Municipal** — centro colonial.
- **Iglesia La Candelaria / Catedral** — referencia de altura y fachadas.
- **Lago de Valencia** — al sureste, para el fondo del nivel.
- **Montañas al norte/noroeste** (Cordillera de la Costa, Parque San Esteban, Cerro El Casumo).
- **Busetas, carros por puesto, puestos de arepa, murales, palmas y samanes.**

> Consejo de diseño: no copies la ciudad 1:1. Haz una **"Valencia inspirada"**: toma las calles principales y las montañas reales, pero simplifica manzanas para que el bus circule divertido.

---

## 3. Nueva escena y ajustes base (URP)

1. **File > New Scene** > selecciona "Universal Render Pipeline" (o `URP2DSceneTemplate` si la tienes y la adaptas).
2. Guárdala como `Assets/Scenes/Mapa_Valencia.unity`.
3. **Camera:** borra la Main Camera por defecto si tienes una `CameraRigSwitcher`/`Cinemachine` en tu proyecto y reúsala.
4. **URP Asset:** en `Project`, busca el `Universal Render Pipeline Asset` que ya tienes (`New Universal Render Pipeline Asset.asset`). Asógnalo en **Project Settings > Graphics > Scriptable Render Pipeline Settings**.
5. **Iluminación:** `Window > Rendering > Lighting`:
   - Environment > Skybox: usa un skybox cálido (tuyo de `AllSkyFree` o un gradient naranja-azul de atardecer).
   - Environment Lighting > Source: Skybox, Intensity ~1.0.
   - Realtime Global Illumination: desmarcado (más ligero para game jam/tutorial).
   - Baked GI: desmarcado al inicio; lo activas al final si necesitas luz estática bonita.
6. **Volumen de post-proceso:** crea un GameObject vacío con `Volume` (URP > Volume). Añade overrides:
   - **Color Grading:** temperatura cálida (~10-15), contraste, saturación ligera.
   - **Bloom:** suave para faroles y sol.
   - **Vignette:** leve.
   - **Fog (Volumetric Fog si tu URP lo soporta):** color cálido, para dar profundidad entre montañas.

---

## 4. Terreno base: montañas de Valencia

### 4.1 Crear el Terrain
1. **GameObject > 3D Object > Terrain**. Se crea un terreno plano con `Terrain` y `TerrainCollider`.
2. En el Inspector del Terrain, **Paint Terrain** (pestaña) > selecciona el brush **"Round"** y la herramienta **"Raise or Lower Terrain"**.
3. Esculta una base de montaña al **norte y oeste** de la escena (donde iría la Cordillera de la Costa). Deja un valle plano en el centro para la ciudad.
4. Tamaño recomendado del terreno: `Terrain > Settings > Terrain Size` = `2000 x 2000` (o menos si quieres un nivel más compacto, ej. `1000 x 1000`).

### 4.2 Texturas del terreno (Estándar de Terrain Tools)
En **Paint Terrain > Paint Texture**, edita "Edit Terrain Layers" y añade capas:
1. **Asfalto / camino** (para las zonas donde irá la vía si no usas malla de spline).
2. **Hierba tropical / pasto** (verde vivo).
3. **Tierra / piedra** (montaña).
4. **Arena / concreto** (aceras y plazas).

Pinta la ciudad de hierba/concreto y la montaña de tierra/piedra.

### 4.3 Rampas y pendientes (para el bus)
`BusMotor` ya sigue la normal del terreno (`v.y = (-n.x * v.x - n.z * v.z) / n.y`), así que:
- Usa **Raise/Lower** para hacer **rampas suaves (6-12%)** en las entradas a la ciudad.
- Para rampas más pronunciadas (puente, acceso al cerro), esculpe con brush fuerte y luego **Smooth** para evitar baches que hagan saltar el bus.
- Prueba con el bus en Play Mode y ajusta `config.maxSpeed`/`handling` si se atasca en pendientes.

---

## 5. Túneles bajo la montaña

Tienes dos formas. La más robusta y amigable para tutorial:

### Opción A (recomendada): ProBuilder + Terrain esculpido
1. Esculta una **cortada** en la montaña donde pasará la vía (un valle bajo la cumbre).
2. **Window > ProBuilder > ProBuilder Grid** > crea un cubo (`New Shape > Cube`) y conviértelo en túnel:
   - Edita vértices/faces para hacer un arco rectangular sobre la vía.
   - Haz dos versiones: **entrada** y **salida**, o un túnel continuo si la carretera pasa bajo la montaña.
3. Asigna un material de concreto/piedra.
4. Añade un **Box Collider** (Is Trigger) dentro del túnel para cambiar la iluminación/niebla cuando el bus entre (opcional, via script).
5. Para que el NavMesh no marque el techo del túnel como歩able, marca el mesh del túnel como **NavMesh Obstacle** (carve) o simplemente deja el terreno de arriba como no-navigable.

### Opción B: Terrain con "holes" (agujeros)
Si tu versión de Terrain soporta `TerrainData.SetHoles` / terreno agujereado, puedes hacer un hueco bajo la montaña y poner un prefab de túnel. Si no tienes esa API disponible, usa la Opción A.

---

## 6. Splines: la red vial de la ciudad

Aquí empieza lo fuerte. **Splines = la columna vertebral de tus vías.**

### 6.1 Crear el contenedor de splines
1. **GameObject > Spline > Create Spline Container**. Aparece un objeto `SplineContainer` con una curva por defecto.
2. Nómbralo `Spline_Via_Principal` (por ejemplo, Av. Bolívar).
3. En la escena verás puntos (nodos) blancos y manijas (tangentes). Arrastra los nodos para trazar la avenida principal de Valencia:
   - Nodo 1: entrada de la ciudad (zona de carretera).
   - Nodos intermedios: glorieta frente a la Plaza Bolívar, curva por la Universidad, bajada al parque.
   - Último nodo: salida o circuito cerrado.

### 6.2 Añadir más vías
Crea más `SplineContainer` para:
- `Spline_Via_Secundaria` (calles laterales, paradas de buseta).
- `Spline_Circuito_Carreras` (si quieres modo carrera/tiempo).
- `Spline_Trafico_Sentido_Opuesto` (carril contrario).

### 6.3 Configurar nodos
Selecciona un nodo en el `SplineContainer` (Inspector del spline en modo edición) y ajusta:
- **Position:** lugar del nodo.
- **Tangent Mode:** `Continuous` para curvas suaves; `Broken` para esquinas pronunciadas (cruces).
- **Mode:** `Mirrored` (tangentes iguales a ambos lados) o `Free`.

---

## 7. Generar la carretera desde el Spline

Unity Splines da la curva, pero **no genera la malla de asfalto automáticamente** (salvo que uses samples de la comunidad). Por eso incluyo el script `SplineRoadBuilder.cs` que lee un spline y genera la malla de carretera (asfalto + bordes/acera).

### 7.1 Instalar el script
El script ya está en `Assets/_GameEncava/SplineRoadBuilder/SplineRoadBuilder.cs` (runtime) y su inspector en `Editor/SplineRoadBuilderEditor.cs`. Esta guía no duplica el código: la versión actual es la del proyecto.

### 7.2 Cómo usarlo
1. Crea un GameObject vacío llamado `Road_Principal`.
2. Añade el componente **Spline Road Builder**.
3. Asigna `Spline Container` = tu `Spline_Via_Principal`.
4. Ajusta:
   - **Road Width:** 7 (dos carriles + margen).
   - **Curb Width:** 1 (acera/bordo).
   - **Sample Step:** 2 (menor = más curvo y suave, mayor = más ligero).
   - **Bank Factor:** 0.3 (inclina la vía en curvas, estilo circuito).
   - **Material:** tu material de asfalto.
5. Pulsa **"Bake Road"** (botón en el Inspector, disponible en el editor).
6. Repite para cada vía.

> Nota: la malla se genera en **espacio de mundo** y el GameObject de la carretera se pone en posición 0 y rotación identidad al hornear. Por eso el `SplineContainer` debe estar en **otro** GameObject. No cuelgues la carretera de un padre con escala distinta de 1.

> Para empalmes, peralte, cruces, uniones y **señalización horizontal**, consulta `Docs/Plan Visual - Puentes, ProBuilder y Texturas.md`, secciones **1.6 a 1.11**.

### 7.3 Obtener puntos de la vía para paradas y tráfico
El script expone:
- `GetLength()` → longitud total de la vía.
- `GetPointAtDistance(float distance)` → posición en el mundo a esa distancia de la vía.

Úsalo para colocar **BusStop** y semáforos exactamente sobre la vía sin calcular a mano.

---

## 8. Paradas de bus y rutas en el Spline

Tu `CityRouteManager` ya gestiona `BusStop` y la flecha `WaypointArrow`. Ahora las vamos a poner sobre el spline.

1. Crea prefabs de parada (`BusStop`) con cartel de "Parada" y posición sobre la acera del spline.
2. Usa `SplineRoadBuilder.GetPointAtDistance(distancia)` para colocarlas:
   - Parada 1: km 0.2 (entrada, frente al centro comercial).
   - Parada 2: km 1.2 (Universidad de Carabobo).
   - Parada 3: km 2.5 (Parque Negra Hipólita).
   - Parada 4: km 4.0 (Plaza Bolívar / Teatro Municipal).
3. Arrastra los prefabs a `CityRouteManager > City Stops` (o deja que los busque automáticamente con `FindObjectsByType<BusStop>`).
4. En Play, `WaypointArrow` apuntará a la recogida o entrega más cercana usando distancia en línea recta. Para que siga la vía, puedes reemplazar `Vector3.Distance` por distancia por spline (avanzado, opcional para el tutorial).

---

## 9. Tráfico y navegación

### 9.1 Tráfico guionizado (cortescenes / tráfico denso)
Añade `Spline Animate` (`Component > Spline > Spline Animate`) a los coches/busetas de tráfico:
- **Spline:** el de la vía contraria.
- **Start > Move along the spline** con velocidad constante.
- Úsalos para llenar la ciudad de movimiento sin usar física pesada.

### 9.2 Tráfico jugable (buses rivales, busetas)
Para vehículos que el jugador puede chocar, usa `Rigidbody` + `Box Collider` y un script simple que siga waypoints del spline (usa `GetPointAtDistance` del `SplineRoadBuilder` como target y `Vector3.MoveTowards`/`Steer`).

### 9.3 NavMesh (peatones y AI)
1. `Window > AI > Navigation`.
2. Marca como **Static** el terreno, edificios y carreteras.
3. Bake el NavMesh. El bus del jugador usa física (`BusMotor`), no NavMesh, pero los peatones que cruzan la calle sí pueden usarlo.
4. En los túneles, marca el suelo del túnel como walkable y el techo como no-walkable (o usa NavMesh Obstacle carve sobre el mesh del túnel).

---

## 10. Edificios, props y identidad venezolana

### 10.1 Bloqueo con ProBuilder
Usa ProBuilder para hacer cajas de edificios (volúmenes simples) antes de poner modelos finales:
- Edificios de 2-4 pisos en el centro (estilo colonial de Plaza Bolívar).
- Bloques más altos en zonas comerciales (estilo Sambil/Ciudad Comercial).
- Cocheras y paraderos de buseta.

### 10.2 Assets y ambientación
- **Vegetación:** palmas, samanes, ceibas (en `Art/Modelos` si las tienes, o usa assets gratuitos de Unity Asset Store con estilo low-poly/tropical).
- **Puestos:** mesa + sombrilla (arepa, papelón con limón, dulces).
- **Transporte:** prefab de "buseta" y "carro por puesto" estacionados o como tráfico.
- **Detalles:** murales en paredes, farolas, postes de luz, basureros, cables eléctricos entre postes (dan mucho sabor a ciudad venezolana).
- **Sonido:** audio ambiental de tráfico, cláxones, aves tropicales (`Audio/`).

### 10.3 Organización en jerarquía
```
Mapa_Valencia
├── Terrain (montaña)
├── Splines (contenedores de vías)
├── Roads (mallas generadas por SplineRoadBuilder)
├── Buildings (ProBuilder + modelos finales)
├── Props (puestos, farolas, vegetación)
├── Stops (paradas de bus)
├── Traffic (coches y busetas)
├── Lighting (sol, volumen post-proceso)
└── Bus (jugador, spawn inicial)
```

---

## 11. Iluminación y look tropical (Valencia)

- **Sol (Directional Light):** rotación para simular tarde (~5:30 pm). Color amarillo-naranja cálido. Intensity ~1.0.
- **Fog volumétrico:** color naranja tenue, distancia para que las montañas se vean lejanas y místicas.
- **Reflections:** si usas edificios con vidro, añade un `Reflection Probe` en la plaza principal.
- **Luces de calle:** Point Lights en farolas, modo **Baked** o **Mixed** para ahorrar rendimiento. En tutorial/game jam, usa **Realtime** pero pocas luces.

---

## 12. Optimización y checklist final

| Tarea | Cómo |
|-------|------|
| **Batching estático** | Marca edificios y terreno como `Static` en el Inspector. |
| **LOD** | Usa grupos LOD en modelos de edificios lejanos. |
| **Occlusion Culling** | `Window > Rendering > Occlusion Culling` > Bake (evita renderizar lo que la montaña tapa). |
| **NavMesh** | Bake tras terminar el terreno y las vías. |
| **Prueba de manejo** | Entra en Play con el bus y recorre toda la red de splines. Verifica que no se atrape en bordes de acera ni en túneles. |
| **Colisiones de la vía** | Añade `Mesh Collider` a la malla generada por `SplineRoadBuilder` o usa un `Box Collider` largo como zona transitable. |

---

## 13. Integración con tu código existente (ejemplo rápido)

Tu `CityRouteManager` ya publica `TargetDestinationChanged` para `WaypointArrow`. Si quieres que la flecha mire al siguiente punto **del spline** en vez de a la parada más cercana en línea recta:

```csharp
// Concepto (pegar en un nuevo MonoBehaviour o en CityRouteManager)
var nextPoint = splineRoadBuilder.GetPointAtDistance(currentDistance + 10f);
EventBus.Publish(new TargetDestinationChanged(
    stopIndex, stopName, nextPoint, hasTarget: true, isDropOff: false
));
```

Y `RoadStreamer` (tus segmentos infinitos) puedes **desactivarlo** en esta escena y usar la red estática de splines como circuito fijo, o mantenerlo para un modo "carretera infinita" fuera de la ciudad.

---

## 14. Resumen: orden de trabajo recomendado

1. Instalar `com.unity.splines`.
2. Nueva escena URP + luz + post-proceso cálido.
3. Terrain: montañas de Valencia + texturas + rampas.
4. Túnel: escultura de montaña + ProBuilder.
5. Splines: trazar Av. Bolívar y secundarias.
6. `SplineRoadBuilder`: generar asfalto de todas las vías.
7. Colocar paradas de bus sobre las vías (`CityRouteManager`).
8. Edificios y props venezolanos (ProBuilder → modelos finales).
9. Tráfico con `Spline Animate` + NavMesh peatones.
10. Iluminación, fog, optimización y prueba de manejo.

Cuando termines, tendrás una **Valencia jugable, bonita y chevere**, lista para el tutorial del juego y para que los jugadores recorran la ciudad en bus. ¡Éxito! 🚍🇻🇪
