# Sistema de día y noche — Super Bus Racing

## Qué hace

El componente `DayNightCycle` hace que la run empiece de día y termine de noche:

- Mueve el sol (la `Directional Light`) por el cielo.
- Cambia el color y la intensidad del sol: luz cálida de mañana, blanco al mediodía, naranja al atardecer y azul oscuro de noche.
- Oscurece la luz ambiental para que la escena siga viéndose de noche.
- Tiñe el skybox y baja su exposición para que el cielo también cambie.
- Puede **fundir un skybox de día con otro de noche** durante el crepúsculo (opcional).
- Usa el **tiempo restante de la run** como duración del día. En la escena principal `RunTimer` dura 3 min, así que el día completo pasa en 3 min y a las 7:30 PM termina la partida.
- Se congela con la pausa, no se reinicia al reanudar y sí se reinicia al empezar una run nueva.
- Si un pasajero suma tiempo, el sol no retrocede: el día simplemente se alarga.
- Lleva un **reloj de juego**: la run empieza a las **5:00 AM** y termina a las **7:30 PM**.
- Publica `DayTimeChanged` para que un widget de HUD muestre la hora del día.

Archivos:

```
Assets/_GameEncava/World/DayNightCycle.cs          ← lógica, sol y reloj
Assets/_GameEncava/World/DayNightProfile.cs        ← datos visuales (ScriptableObject)
Assets/_GameEncava/UI/DayClockWidget.cs            ← widget de HUD opcional
Assets/_Frameworks/Core/Events/DayTimeChanged.cs   ← evento del reloj
Assets/Resources/SkyboxBlend.shader                ← shader de fundido día/noche
```

La configuración visual vive en un **ScriptableObject** (`DayNightProfile`). Así puedes tener varios perfiles (día normal, lluvia, noche corta), editarlos en el Inspector y compartirlos entre escenas sin tocar código.

---

## Configuración en Unity (6 pasos)

1. Crea el perfil: en el Project, **click derecho → Create → Super Bus Racing → Day Night Profile**. Nómbralo, por ejemplo, `DayNight_Normal`.
   - El asset se crea con los valores recomendados por defecto.
2. Abre `Assets/Scenes/Main Level Scene.unity`.
3. Selecciona el objeto raíz **`Directional Light`**.
4. Pulsa **Add Component → Day Night Cycle**.
   - El campo **Sun** se rellena solo, porque el componente está en el mismo objeto que la luz.
   - Arrastra el perfil que creaste al campo **Profile**.
5. Revisa el componente `Light` del sol:
   - **Type:** Directional.
   - **Mode:** Realtime (no Baked ni Mixed).
   - **Shadows:** Soft Shadows.
   - La **Intensity** y el **Color** los controla el script; no hace falta ajustarlos a mano.
6. Dale a **Play**, inicia la run y observa cómo cambia la luz durante los 3 min.

> Si prefieres no tocar el sol: crea un objeto vacío llamado `DayNight`, añádele `Day Night Cycle`, arrastra el `Directional Light` al campo **Sun** y asigna el perfil en **Profile**.

> Si dejas **Profile** vacío, el componente crea un perfil temporal en runtime con los valores por defecto. Funciona, pero no podrás ajustarlo desde el Inspector.

---

## Campos del Inspector

### `DayNightCycle` (lógica)

| Campo | Valor recomendado | Qué hace |
|---|---|---|
| **Sun** | `Directional Light` | Luz que hace de sol. |
| **Profile** | `DayNight_Normal` | Asset con todos los colores y curvas. |
| **Time Source** | `RunTimer` | El día dura lo mismo que la run. |
| **Day Length Seconds** | `90` | Solo se usa con `Independent`: duración fija del día. |
| **Start Hour** | `5` | Hora del día cuando el progreso es 0. |
| **End Hour** | `19.5` | Hora del día cuando el progreso es 1 (7:30 PM). |
| **Publish Time Events** | Activado | Publica `DayTimeChanged` para el HUD. |
| **Control Ambient** | Activado | Pone la luz ambiental en `Color` y la anima. |
| **Control Skybox** | Activado | Tiñe el skybox y baja su exposición. |

### `DayNightProfile` (datos visuales)

| Campo | Valor recomendado | Qué hace |
|---|---|---|
| **Sun Pitch** | Curva por defecto | Ángulo X del sol. `0` = horizonte al amanecer; `90` = sol encima; `180` = horizonte al atardecer; fuera de `0–180` = bajo el horizonte. |
| **Sun Yaw** | `0` | Giro horizontal. Con `0` el sol sale por `-Z` y se pone por `+Z`; cámbialo si quieres que las sombras crucen la carretera en otra dirección. |
| **Sun Color** | Gradiente por defecto | Color de la luz durante el día. |
| **Sun Intensity** | Curva por defecto | Fuerza del sol. Al final baja casi a 0. |
| **Ambient Color** | Gradiente por defecto | Color de rebote. Mantiene la escena visible de noche. |
| **Ambient Intensity** | Curva por defecto | Multiplicador de esa luz ambiental. |
| **Sky Tint** | Gradiente por defecto | Color del cielo cuando se usa un solo skybox. |
| **Sky Exposure** | Curva por defecto | Brillos del cielo cuando se usa un solo skybox. |
| **Day Skybox** | Cubemap opcional | Cielo de día para el fundido. |
| **Night Skybox** | Cubemap opcional | Cielo de noche para el fundido. |
| **Day Skybox Material** | Material opcional | Alternativa si prefieres asignar un material `Skybox/Cubemap`. |
| **Night Skybox Material** | Material opcional | Alternativa si prefieres asignar un material `Skybox/Cubemap`. |
| **Skybox Blend** | Curva por defecto | `0` = cielo de día; `1` = cielo de noche. |

El perfil tiene además **Restablecer valores por defecto** en su menú contextual (los tres puntos del Inspector).

> El script crea una **copia** del skybox en tiempo de ejecución, así que no modifica el material original del proyecto.

> Para tener variantes, duplica el asset (`Ctrl+D`) y cámbiale los colores. El mismo perfil puede usarse en varias escenas.

---

## Cielo de día y de noche (fundido)

El perfil puede usar dos cielos distintos: uno de día y otro de noche. Si asignas ambos, `DayNightCycle` crea un material con el shader `Skybox/BlendTwoCubemaps` y anima el parámetro `_Blend` con la curva **Skybox Blend**.

### 1. Preparar los cielos

Cada cielo debe ser un **cubemap**:

- Si tienes una imagen equirectangular o un HDRI: impórtala, en el Inspector pon **Texture Shape = Cube** y Apply.
- Si ya tienes un material con shader `Skybox/Cubemap`, puedes asignarlo en los campos de material; el script lee su textura `_Tex`.
- Los materiales `Skybox/6 Sided` y `Skybox/Procedural` no se pueden fundir con este shader. Convierte el cielo a cubemap primero.

### 2. Asignarlos

Selecciona `DayNightProfile.asset` y en **Cielo: día y noche** asigna:

- **Day Skybox** y **Night Skybox** con los cubemaps, o
- **Day Skybox Material** y **Night Skybox Material** con materiales `Skybox/Cubemap`.

No hace falta llenar los cuatro campos: el cubemap directo tiene prioridad.

### 3. Curva por defecto

| Hora | Blend |
|---|---|
| 5:00 AM | `0` |
| 5:00 PM | `0` |
| 5:30 PM | `0.15` |
| 6:30 PM | `0.80` |
| 7:00 PM | `0.96` |
| 7:30 PM | `1` |

Así el cielo sigue siendo el de día hasta el atardecer y se va fundiendo al de noche durante el crepúsculo.

> El shader está en `Assets/Resources/SkyboxBlend.shader`. Déjalo dentro de `Resources` para que se incluya en la build sin configurar nada más.

> Si no asignas los dos cielos, el script sigue usando el skybox normal con el tinte y la exposición del perfil, como antes.

---

## Cómo se calcula el avance del día

`RunTimer` publica `TimeChanged` cada frame con el tiempo restante. El script calcula:

```
progreso = 1 - tiempoRestante / duraciónTotalDeLaRun
```

- `progreso = 0` → empieza la run (día).
- `progreso = 1` → se acabó el tiempo (noche).
- La duración total se toma del primer `TimeChanged` de la run, así que si cambias `RunTimer.startTime` el ciclo se adapta solo.

La progresión nunca baja: si ganas tiempo extra, el sol se queda donde está y la noche se retrasa.

---

## Reloj del día (hora para el HUD)

El ciclo también lleva un reloj de juego. Con los valores por defecto:

| Progreso | Hora |
|---|---|
| `0` | 5:00 AM |
| `0.5` | 12:15 PM |
| `1` | 7:30 PM |

El mapeo es lineal: `hora = Lerp(Start Hour, End Hour, progreso)`. Con `Start Hour = 5` y `End Hour = 19.5`, la run representa un día de **14.5 horas de juego**.

### Horarios de referencia (Venezuela)

Así quedan alineados el reloj y las curvas del perfil por defecto:

| Hora | Progreso | Qué pasa |
|---|---|---|
| 5:00 AM | `0.00000` | Todavía no hay sol. |
| 6:00 AM | `0.06897` | Amanecer: el sol cruza el horizonte. |
| 7:00 AM | `0.13793` | Luz amarilla de la mañana. |
| 12:15 PM | `0.50000` | Sol encima. |
| 4:00 PM | `0.75862` | El sol empieza a bajar. |
| 5:30 PM | `0.86207` | Puesta de sol / crepúsculo. |
| 6:30 PM | `0.93103` | Casi no queda luz solar. |
| 7:00 PM | `0.96552` | Oscurece. |
| 7:30 PM | `1.00000` | Fin de la run: noche cerrada. |

- La hora es **independiente de la duración real**: si `RunTimer` dura 3 min, las 14.5 horas pasan en 3 min y el último segundo marca 7:30 PM.
- Si `End Hour` es menor que `Start Hour`, el reloj cruza la medianoche (por ejemplo, de `22` a `6`).
- Si `Start Hour == End Hour`, el día dura 24 horas.
- La pausa congela el reloj y una run nueva lo devuelve a las 5:00 AM.
- El tiempo extra de un pasajero no hace retroceder el reloj.

### Leer la hora desde código

```csharp
var cycle = FindFirstObjectByType<DayNightCycle>();

float hour  = cycle.CurrentHour;      // 13.5 = 1:30 PM
int hour24  = cycle.CurrentHour24;    // 13
int minute  = cycle.CurrentMinute;    // 30

DayTimeChanged now = cycle.CurrentTime;
string text12 = now.ToClockString();       // "1:30 PM"
string text24 = now.ToClockString(true);   // "13:30"
```

### Evento para el widget

`DayNightCycle` publica `DayTimeChanged` cuando cambia el minuto y al iniciar la escena. El evento trae `Hour12`, `Hour24`, `Minute`, `IsPm` y `ToClockString()`.

```csharp
void OnEnable()  => EventBus.Subscribe<DayTimeChanged>(OnTimeChanged);
void OnDisable() => EventBus.Unsubscribe<DayTimeChanged>(OnTimeChanged);

void OnTimeChanged(DayTimeChanged e) => label.text = e.ToClockString();
```

Ya hay un widget listo: añade **`Day Clock Widget`** a un objeto de UI, asígnale un `TMP_Text` y elige si quieres formato de 12 o 24 horas. Se conecta solo al `DayNightCycle` de la escena y funciona aunque se cree después de empezar la partida.

> La hora **no mueve el sol por sí sola**: el sol sigue las curvas del `DayNightProfile`. Las curvas por defecto ya están alineadas con los horarios de arriba. Si cambias `Start Hour` o `End Hour`, recalcula el progreso con `(hora - Start Hour) / (End Hour - Start Hour)`. Por ejemplo, para las 5:30 PM: `(17.5 - 5) / 14.5 = 0.86207`.

---

## Configuración de la luz del sol (importante)

Para que un sol dinámico funcione bien en URP:

1. **Mode = Realtime**
   - Si el sol está en `Baked` o `Mixed`, su rotación no actualizará la iluminación en tiempo real.
2. **Sombras en tiempo real**
   - Activa `Shadows` en la luz.
   - El proyecto usa `New Universal Render Pipeline Asset` con `Main Light Shadows` activadas y 2048 px de resolución.
   - Si notas las sombras lentas o con bordes duros, sube `Shadow Cascade Count` a 2–4 en ese asset (ahora está en 1).
3. **No hornees la iluminación**
   - Ve a **Window → Rendering → Lighting**.
   - Desactiva **Auto Generate**.
   - Si hay lightmaps horneados de escenas anteriores, límpialos (**Generate Lighting → Clear Baked Data**).
   - Un sol que se mueve no puede usar sombras horneadas: quedarían fijas en el suelo.
4. **Ambient Source = Color**
   - El script lo fuerza en runtime. En el editor puedes dejarlo en `Color` para que la vista previa se parezca al juego.
5. **Materiales URP Lit**
   - El mundo y el bus usan materiales `Universal Render Pipeline/Lit`, que sí reaccionan al sol.
   - Los materiales **Unlit** y la UI no se oscurecen. Eso es correcto para la UI, pero si algún objeto del mundo es Unlit se quedará brillante de noche.
6. **No cambies el renderer a 2D**
   - El proyecto usa el `Universal Renderer` 3D (`New Universal Render Pipeline Asset_Renderer`). El archivo `Renderer2D.asset` de `Assets/Settings` no es el que está activo.

---

## Ajustes recomendados (run de 3 min)

> Los ajustes de color y curvas se hacen en el asset **DayNightProfile**, no en el componente `DayNightCycle`.

- **Duración de la run:** en la escena está `RunTimer.startTime = 180` (3 min). Si lo cambias, el reloj sigue terminando en 7:30 PM en el último segundo, porque el mapeo usa el progreso de la run.
- **Si el día se siente muy rápido:** sube el tiempo inicial de `RunTimer` o pon `Time Source = Independent` y `Day Length Seconds = 180`.
- **Si la noche queda demasiado oscura:** sube el último color del gradiente `Ambient Color` (por ejemplo a `0.15, 0.18, 0.30`) o deja `Ambient Intensity` en `1` al final.
- **Si el atardecer pasa muy rápido:** mueve los últimos puntos de la curva `Sun Pitch` y del gradiente `Sun Color` hacia la izquierda.
- **Si las sombras cruzan la carretera en la dirección equivocada:** cambia `Sun Yaw` (prueba `30` o `-30`).
- **Para dar vida a la noche:** añade farolas o luces de bus como `Point Light`/`Spot Light`. El URP asset permite 4 luces adicionales por objeto.
- **Para probar rápido:** activa `Time Source = Independent` y pon `Day Length Seconds = 10`.
- **Para tener otra ambientación:** duplica el `DayNightProfile` y asígnalo a otra escena u otro objeto.

---

## API pública

```csharp
DayNightCycle cycle = FindFirstObjectByType<DayNightCycle>();

// Progreso del ciclo
cycle.SetProgress(0.75f); // 0 = inicio del día, 1 = noche

// Hora del día
cycle.SetHour(12.5f);     // salta a las 12:30 PM
float hour = cycle.CurrentHour;
DayTimeChanged now = cycle.CurrentTime;
```

Útil para un modo foto, un tutorial o para probar una hora concreta desde otro script.

---

## Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| La escena no se oscurece | Materiales Unlit o `Ambient Source` en Skybox | Usa materiales URP Lit y deja `Control Ambient` activado |
| El sol no se mueve | Light en Baked/Mixed, componente desactivado o `timeScale = 0` | Pon el sol en Realtime y revisa que el juego esté en `Playing` |
| No hay sombras | Sombras desactivadas o `Shadow Distance` muy bajo | Activa Shadows y sube `Shadow Distance` en el URP asset |
| El cielo no cambia | Skybox personalizado sin `_SkyTint`/`_Tint` | Usa el skybox por defecto o desactiva `Control Skybox` |
| No se ve el fundido de cielo | Faltan los cubemaps de día/noche o el material no es `Skybox/Cubemap` | Asigna los dos cubemaps en el perfil o usa materiales `Skybox/Cubemap` |
| Al empezar se ve oscuro | Es intencional: a las 5:00 AM todavía no hay sol y amanece a las 6:00 | Ajusta la curva `Sun Pitch` o `Start Hour` si quieres más luz al inicio |
| Todo negro al final | `Ambient Color` final demasiado oscuro | Sube el último color del gradiente ambiental |
| El ciclo se reinicia al pausar | No debería: el script ignora `Paused` y `PerkSelection` | Comprueba que no haya otro script moviendo el sol |
| No encuentro los colores en el componente | Están en el asset `DayNightProfile` | Selecciona el perfil asignado en **Profile** |
| La hora no coincide con el sol | Las curvas están alineadas para 5:00 AM–7:30 PM | Si cambias `Start Hour`/`End Hour`, recalcula los tiempos de las curvas |

---

## Ideas para ampliar

- **Luna:** no hace falta una segunda luz direccional (URP usa la luz principal); puedes simularla con el color azul del gradiente nocturno.
- **Estrellas:** un `Particle System` en el cielo cuya opacidad dependa del progreso.
- **Niebla nocturna:** activa `RenderSettings.fog` y anima `fogColor` con el mismo gradiente.
- **Post-procesado:** un `Volume` con `Color Adjustments` y `White Balance` animado con `Mathf.Lerp` según el progreso.
