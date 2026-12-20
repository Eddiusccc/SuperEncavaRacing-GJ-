# Plan Visual - Puentes, Rampas, Túneles, Barandillas y Ciudad

Guía práctica para **SuperEncavaRacing / SuperBusRacing** (Valencia, Carabobo) usando Unity 6.3, URP, Splines 2.9.2, Terrain Tools y ProBuilder.

---

## 0. Qué se corrigió en el script

El problema de "solo se ve un lado" era **winding**: los triángulos del bordillo izquierdo estaban en orden inverso y Unity los descartaba por backface culling. Las rayas verticales eran **UVs estiradas**: la cara lateral usaba la misma UV que el asfalto.

El nuevo `SplineRoadBuilder`:

- Corrige automáticamente el orden de cada quad (`AddQuad` compara la normal deseada con el producto cruz).
- Separa la malla en **4 submallas**:
  - `0` Asfalto → `roadMaterial`
  - `1` Estructura/concreto (bordillos, laterales, fondo) → `structureMaterial`
  - `2` Metal (barandillas) → `railingMaterial`
  - `3` Pilares → `pierMaterial`
- Usa **UVs en metros** (`roadUvTileSize`, `structureUvTileSize`, `pierUvTileSize`) para que la textura no se estire.
- Añade **modo puente** (`generateBridge`, `bridgeDepth`).
- Añade **barandillas** con postes y dos barras (`generateRailings`), limitables a un tramo del spline con `railingStartDistance` / `railingEndDistance`.
- Añade **pilares opcionales** que bajan hasta el terreno por raycast (`generatePiers`), con material propio (`pierMaterial`) y UVs en metros (`pierUvTileSize`).
- Cierra los extremos de la losa (`AddDeckCap`) y de las barras de la barandilla.
- Dibuja en la Scene View el **rango y la posición lateral** de las barandillas con un gizmo (dos líneas naranjas y esferas amarillas).
- Añade **`Bank Fade At Ends`**: anula el peralte en los extremos para que los empalmes entre splines casen, sin quitarlo del resto de la curva.
- Expone **`EndInfo` / `GetEndInfo`**: una foto completa de cada extremo (posición, tangente, up, bordes, anchos, puente y peralte) que usan todas las herramientas de empalme.
- Añade **Check Seam**: compara dos extremos y avisa en consola de la diferencia en Y, tangente (0° o 180° según los extremos), up, bordes, anchos y puente.
- Añade **Match Endpoint**: pega un extremo al del vecino (posición, tangente y rotación), invierte la tangente cuando el empalme es del mismo extremo y limita los handles para que no se forme un lazo; después re-hornea los dos.
- Añade **`SplineJunction`**: rellena cruces, uniones y bifurcaciones a partir de los extremos de 2–4 vías, con losa, paredes, fondo y pasos de cebra opcionales.

---

## 1. Cómo usar el nuevo SplineRoadBuilder

### 1.1 Carretera normal
1. Crea el `SplineContainer` con tu vía.
2. Crea un GameObject vacío `Road_...` y añade `Spline Road Builder`.
3. Asigna `Spline Container`, `Spline Index = 0`.
4. Ajusta:
   - `Road Width` = 7 (dos carriles de 3.5 m).
   - `Curb Width` = 1.5 (acera).
   - `Curb Height` = 0.15.
   - `Sample Step` = 1.5–2.
   - `Bank Factor` = 0.2–0.35.
   - `Road UV Tile Size` = 8 (o igual al ancho si la textura tiene líneas).
5. Asigna `Road Material` (asfalto) y `Structure Material` (concreto).
6. Pulsa **Bake Road**.

### 1.2 Puente / viaducto
1. Puedes hacerlo de dos formas:
   - **Spline aparte** solo para el tramo del puente (más control, pero corta la continuidad de la vía).
   - **Un solo spline** con el puente en medio: activa `Generate Bridge` y limita las barandillas con `Railing Start Distance` / `Railing End Distance` (ver 1.4).
2. En el builder:
   - `Generate Bridge` = ✅
   - `Bridge Depth` = 2.5–4 m (grosor visual de la losa).
   - `Structure Material` = concreto.
3. Opcional:
   - `Generate Railings` = ✅
   - `Railing Height` = 1.1
   - `Railing Post Spacing` = 2.5–3
   - `Railing Material` = metal.
   - `Railing At Curb Edge` = ✅ (barandilla en el borde exterior del bordillo)
   - `Railing Distance From Asphalt` = distancia desde el borde del asfalto si desactivas el toggle anterior
   - `Railing Start Distance` / `Railing End Distance` = tramo donde va la barandilla (0 y 0 = todo el spline; ver 1.4)
   - `Generate Piers` = ✅ (raycast al terreno)
   - `Pier Placement` = **Both Sides** (pilares a ambos lados del asfalto, no en el centro)
   - `Pier Inset` = 0.3–0.6 (menor margen = pilares más al borde y más espacio libre en el centro; súbelo si quieres los pilares más adentro)
   - `Pier Spacing` = 15–25
   - `Pier Start Offset` = 2–5 (dónde empieza el primer pilar)
   - `Pier Width` = 1.2–2
   - `Pier Top Embed` / `Pier Bottom Embed` = 0.3 (se entierran en la losa y el terreno)
   - `Pier Min Height` = 1.5 (no genera pilares donde el terreno está muy cerca)
   - `Pier Ground Mask` = capa del terreno (excluye la capa de carreteras para no chocar con el asfalto de abajo)
   - `Pier Material` = material propio de los pilares (piedra, concreto, ladrillo…)
   - `Pier UV Tile Size` = 2 (metros que cubre una repetición de la textura de pilares)
4. Bake Road.

> **Pilares con espacio para la vía de abajo:** con `Both Sides` los pilares quedan a la izquierda y derecha del eje, dejando libre el centro por donde pasa la carretera inferior. El espacio libre entre pilares es `ancho de losa − 2 × Pier Inset − 2 × Pier Width`. Para más espacio libre **baja** `Pier Inset` o `Pier Width`; para pilares más adentro, súbelo. Si el puente es muy angosto, el script cae al centro para no salirse de la losa.

> El puente queda como una **losa sólida con laterales, fondo y barandillas**. Si el terreno está muy abajo, activa pilares o colócalos a mano con ProBuilder.

### 1.3 Rampa
- Usa un spline cuyos nodos suban/bajen en Y. El script sigue la curva 3D.
- Para muros de contención, activa `Generate Bridge` con `Bridge Depth` = 1–2 m.
- Pendiente recomendada para el bus: **6–10%** (máx. 12%).
- Si la rampa es muy cerrada, baja `Sample Step` a 1 m.

### 1.4 Barandillas: todo el spline o solo un tramo
- Activa `Generate Railings` en cualquier vía.
- `Railing Left` / `Railing Right` para elegir lados.
- **Distancia lateral desde el asfalto:**
  - Por defecto `Railing At Curb Edge` está activo: la barandilla va en el borde exterior del bordillo.
  - Desactívalo y ajusta `Railing Distance From Asphalt` para decidir a cuántos metros del borde del asfalto queda.
  - Ejemplos: `0.2` = casi pegada al asfalto; `1.0` = sobre el bordillo; `2.0` = por fuera del bordillo (puede quedar sin apoyo).
  - El gizmo de la Scene View dibuja las dos líneas a la distancia lateral configurada.
- La **altura** de la barandilla sobre el bordillo se controla con `Railing Height`.
- **Barandilla en todo el spline:** deja `Railing Start Distance = 0` y `Railing End Distance = 0`.
- **Barandilla solo en un tramo (por ejemplo, el puente):**
  1. Activa `Generate Railings`.
  2. En el Inspector, usa el slider **Rango de barandilla** (0 = inicio del spline, 1 = final).
  3. Mira las **líneas naranjas** del gizmo en la Scene View: marcan el tramo exacto y tienen esferas amarillas en el inicio y el final.
  4. Arrastra los dos tiradores hasta cubrir solo el puente.
  5. Pulsa **Bake Road**.
- También puedes escribir las distancias directamente en `Railing Start Distance` y `Railing End Distance` (en metros desde el inicio).
- `Railing End Distance = 0` significa "hasta el final del spline"; si escribes un valor mayor que el inicio, se usa como distancia absoluta desde el inicio.
- Las barras se recortan exactamente en los extremos del rango, los postes empiezan y terminan dentro del rango, y los extremos de las barras llevan tapas para que no se vean huecos.
- Para una barandilla decorativa de plaza, es mejor hacerla con ProBuilder (ver sección 4.4).

#### Splines largos y el límite de 65.535 vértices

Una `Mesh` de Unity usa por defecto índices de **16 bits**, así que admite como máximo **65.535 vértices**. Al pasar de ese número, los índices "dan la vuelta" y los triángulos se conectan a vértices del principio de la malla. El síntoma típico es:

- la textura del asfalto se rompe y se ve una zona plana azul/gris,
- las barandillas aparecen como púas o líneas que cruzan la escena,
- el fallo empeora justo cuando amplías el rango de la barandilla.

No es un problema del material ni del spline: es el **búfer de índices**. `SplineRoadBuilder` ya fuerza `IndexFormat.UInt32` antes de construir la malla, así que admite hasta 4.294.967.295 vértices. Si usas una versión antigua del script, añade:

```csharp
roadMesh.Clear();
roadMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
roadMesh.subMeshCount = 4;
```

**Cuántos vértices gasta una barandilla:** cada tramo entre muestras añade 2 barras × 4 caras × 4 vértices = 32 vértices por lado, y cada poste (cada `Railing Post Spacing` metros) añade 24 vértices. Con `Sample Step = 3` y postes cada 3 m, son unos **112 vértices por cada 3 m** entre los dos lados. Por eso una vía de 2.750 m con barandilla completa ronda los **125.000 vértices**: necesita 32 bits sí o sí.

> El log de `Bake Road` ahora imprime `N vértices`. Si te acercas a 65.535 y no puedes actualizar el script, sube `Sample Step` o `Railing Post Spacing`; pero lo correcto es usar `UInt32`.

### 1.5 Materiales por submalla
En el `MeshRenderer` verás 4 slots:
1. **Asfalto** (Element 0)
2. **Concreto/estructura** (Element 1)
3. **Metal/barandilla** (Element 2)
4. **Pilares** (Element 3)

Si dejas algún material vacío, el script usa un fallback:
- `Structure Material` vacío → usa `Road Material`.
- `Railing Material` vacío → usa `Structure Material`.
- `Pier Material` vacío → usa `Structure Material`.

Para una textura propia de pilares, asigna `Pier Material` y ajusta `Pier UV Tile Size` (metros que cubre una repetición).

### 1.6 Peralte (banking) y empalmes: `Bank Fade at Ends`

El peralte no es obligatorio para un circuito, pero en curvas rápidas da agarre y se ve mejor. El problema es que el script lo calcula **por spline y por muestra**, y eso rompe los empalmes.

#### Cómo se calcula el peralte

En `Bake()`, por cada muestra:

```csharp
float curvature = (i == 0) ? 0f : Vector3.Angle(prevTangent, tangent) / stepDist;
float bank = curvature * bankFactor;
```

- `curvature` está en **radianes por metro**.
- `bankFactor` es un multiplicador, no un ángulo. `0.25` en una curva cerrada puede dar un peralte grande sin que lo parezca.
- La primera muestra de **cada** spline siempre tiene `bank = 0`.

Ese último punto es la causa del escalón: al empalmar, un pedazo termina inclinado y el otro empieza plano.

#### Qué hace `Bank Fade at Ends`

| Campo | Qué hace |
|---|---|
| `Bank Fade At Ends` | Anula el peralte en los extremos. Actívalo en **los dos** pedazos que se empalman. |
| `Bank Fade Distance` | Metros desde cada extremo donde el peralte baja a 0. Por defecto 40 m. |

La fórmula que se aplica después de calcular `bank`:

```csharp
if (bankFadeAtEnds && bankFadeDistance > 0.01f)
{
    float edge = Mathf.Min(distance, length - distance);
    float t = Mathf.Clamp01(edge / bankFadeDistance);
    t = t * t * (3f - 2f * t);   // smoothstep
    bank *= t;
}
```

- `edge` = distancia al extremo más cercano.
- `t` = 0 en el extremo, 1 a partir de `Bank Fade Distance`.
- `smoothstep` evita un pliegue brusco en la transición.
- En `distance == length` el resultado es exactamente 0, igual que en la primera muestra.

**Resultado:** el peralte sigue intacto en el centro del spline y los dos extremos quedan planos. Por eso las secciones transversales casan.

#### Valores recomendados

| Zona | `Bank Fade Distance` |
|---|---|
| Ciudad, cruces y empalmes | 20–40 m |
| Circuito con curvas rápidas | 50–80 m |
| Sin peralte | Desactiva `Bank Fade At Ends` y pon `Bank Factor = 0` |

#### Avisos

- Si `Bank Fade Distance` es mayor que la mitad del spline, Unity avisa en consola: el peralte queda casi anulado.
- En **splines cerrados** (óvalos), el inicio y el final son el mismo punto: el fade crea una zona plana en el cierre. Ahí conviene desactivarlo.
- Al cambiar este ajuste hay que **re-hornear** todas las vías afectadas.

### 1.7 `EndInfo`: la foto del extremo

`SplineRoadBuilder.EndInfo` es un struct público que guarda todo lo que define un extremo de la vía, en espacio de mundo:

```csharp
public struct EndInfo
{
    public Vector3 position;   // centro del asfalto
    public Vector3 tangent;    // dirección de avance
    public Vector3 up;
    public Vector3 right;
    public Vector3 leftEdge;   // borde izquierdo del asfalto
    public Vector3 rightEdge;  // borde derecho del asfalto
    public float roadWidth;
    public float curbWidth;
    public float curbHeight;
    public float bridgeDepth;
    public bool bridge;
    public float bankFactor;
    public bool bankFade;
    public float bankFadeDistance;
}
```

Se obtiene con:

```csharp
EndInfo info = builder.GetEndInfo(atStart);
```

`GetEndInfo` evalúa el spline en `t = 0` (inicio) o `t = 1` (final) y rellena:

- `position`: `EvaluatePosition`.
- `tangent`: `EvaluateTangent`, que **siempre apunta en el sentido de avance**. Así no hay que adivinar si el knot es de entrada o de salida.
- `up`: `EvaluateUpVector`.
- `right`: `Cross(tangent, up)`.
- `leftEdge` / `rightEdge`: centro ± `right * roadWidth / 2`.
- Los ajustes de ancho, bordillo, puente y peralte.

**Por qué existe:** el Seam Checker, el Match Endpoint y el `SplineJunction` necesitan exactamente los mismos datos. Si cada uno leyera el spline a su manera, aparecerían diferencias difíciles de rastrear.

> `EndInfo.up` **no** incluye el peralte. Es intencional: en un extremo con `Bank Fade` el peralte ya es 0. Si desactivas el fade y el extremo está peraltado, esta foto no refleja el giro real de la malla.

### 1.8 Seam Checker: comprobar un empalme

En el Inspector del `Spline Road Builder`, bloque **Empalme (editor)**:

| Campo | Qué hace |
|---|---|
| `Neighbor` | El otro `SplineRoadBuilder` con el que se une este extremo. |
| `Match My Start` | ✅ = se empalma por el inicio de este spline. ❌ = por el final. |
| `Match Neighbor Start` | ✅ = se empalma con el inicio del vecino. ❌ = con su final. |

Pulsa **Check Seam**. La consola muestra una línea por comprobación: `OK` si está dentro de la tolerancia, `DIF` si no.

| Comprobación | Tolerancia | Por qué importa |
|---|---|---|
| Distancia entre extremos | 0.01 m | Si hay hueco, se ve una ranura. |
| Diferencia en Y | 0.01 m | Es la causa número uno del escalón. |
| Ángulo de tangente | 1° | Un codo deja una cuña abierta o solapada. |
| Ángulo de up | 1° | Si la sección está girada, un borde queda alto y el otro bajo. |
| Borde izquierdo | 0.02 m | Comprueba que el borde izquierdo de una vía cae sobre el borde correspondiente de la otra. |
| Borde derecho | 0.02 m | Lo mismo por el otro lado; detecta un giro de 180° en la sección. |
| Road Width | 0.001 m | Los bordes no coinciden lateralmente. |
| Curb Width | 0.001 m | El bordillo de un lado no empalma con el del otro. |
| Curb Height | 0.001 m | Escalón en el borde. |
| Bridge Depth | 0.001 m | Una losa de puente y una vía normal no casan. |
| Generate Bridge | exacto | Mezclar puente y vía normal deja laterales de distinta altura. |
| Bank Fade | exacto | Si uno lo tiene y el otro no, el peralte no casa. |

**Cómo interpretar el ángulo de tangente:** la consola imprime primero qué extremos se están comparando y cuál es el ángulo esperado.

| Configuración | Ángulo esperado | Significado |
|---|---|---|
| `Mi final` ↔ `Su inicio` | `0°` | Empalme normal: las dos vías avanzan en el mismo sentido. |
| `Mi inicio` ↔ `Su final` | `0°` | Empalme normal recorrido al revés: también avanzan en el mismo sentido. |
| `Mi inicio` ↔ `Su inicio` | `180°` | Una de las dos vías está dibujada al revés. Es válido si quieres una vía continua, pero **no** es una bifurcación. |
| `Mi final` ↔ `Su final` | `180°` | Igual que el anterior: una vía va en sentido contrario. |

> **Ojo con los bordes:** cuando el empalme es del mismo extremo (`inicio`↔`inicio` o `final`↔`final`), la tangente se invierte y el vector `right` también. Por eso el `Check Seam` compara el **borde izquierdo de una vía con el derecho de la otra**. Si comparase izquierda con izquierda, un empalme correcto saldría como error.

> **Splines cerrados:** si `Closed` está activo, `t = 0` y `t = 1` son el mismo knot. Un spline cerrado no tiene extremos libres; `Check Seam` avisa y no compara. Ábrelo antes de empalmar.

### 1.9 Match Endpoint: pegar un extremo al otro

Con el mismo bloque **Empalme (editor)**, pulsa **Match Endpoint**.

1. Unity pregunta si quieres copiar también ancho, bordillo, puente y peralte del vecino.
   - **Sí, copiar todo**: iguala los números y evita que la costura siga por diferencia de ancho.
   - **No, solo posición**: solo mueve el knot.
2. El script pega el knot de este extremo al del vecino:
   - **Posición**: convierte el punto de mundo al espacio local del `SplineContainer`.
   - **Dirección**: usa la tangente evaluada del vecino, no los handles del knot.
     - Si empalmas **extremos opuestos** (mi final ↔ su inicio, o mi inicio ↔ su final), copia la tangente tal cual: las dos vías avanzan en el mismo sentido.
     - Si empalmas **el mismo extremo** (inicio ↔ inicio o final ↔ final), **invierte** la tangente. Una de las dos vías está dibujada al revés; sin invertir, los dos handles apuntan al mismo lado y la Bézier se dobla sobre sí misma (el lazo del empalme).
   - **Magnitud**: no conserva el handle a ciegas. Lo limita a la distancia al knot adyacente. Si el tramo es corto y el handle era muy largo, el punto de control cae detrás del knot siguiente y la curva se cruza. Con el límite, nunca hay lazo.
   - **Rotación**: copia la del vecino, pasada a espacio local. Esto alinea el `up` y, por tanto, el plano del asfalto.
   - **Modo de tangente**: fuerza el knot a `Broken` antes de asignarlo. Si estuviera en `Mirrored`, `Continuous` o `AutoSmooth`, Unity recalcularía las tangentes y la rotación, y se perdería el `up` copiado.
3. Re-hornea **los dos** objetos.
4. Vuelve a pulsar **Check Seam** para confirmar.

Detalle del convenio de tangentes:

```csharp
// dir = dirección de avance en mi espacio local
if (myStart == otherStart) dir = -dir;   // mismo extremo: una vía va al revés

knot.TangentIn  = -dir * mIn;   // handle que llega al knot
knot.TangentOut =  dir * mOut;  // handle que sale del knot
```

Si los inviertes, la curva hace un lazo. Y si olvidas el `if (myStart == otherStart)`, el empalme de inicio a inicio también lo hace.

**Splines cerrados:** `Match Endpoint` se niega a empalmar si cualquiera de los dos splines tiene `Closed` activo, porque no tienen extremos reales (`t = 0` y `t = 1` son el mismo knot). La consola lo avisa.

**Undo:** el botón registra el Undo sobre los dos componentes y los dos `SplineContainer`, así que `Ctrl+Z` revierte el empalme completo.

#### Avisos del Match Endpoint

| Síntoma | Causa | Solución |
|---|---|---|
| La vía hace un lazo | `TangentIn` / `TangentOut` invertidos, o empalme inicio↔inicio sin invertir la dirección | Revisa el signo y el `if (myStart == otherStart)` en el método. |
| La vía hace un lazo solo en un tramo corto | Handle más largo que la distancia al knot siguiente | El método ya lo limita; si persiste, acorta el tramo o mueve el knot siguiente. |
| Un borde queda alto y el otro bajo | El `up` de los dos knots no coincide | Copia la rotación (paso 4) y activa `Bank Fade At Ends`. |
| Se mueve también el vecino | Los knots están **linked** | Es normal si ya compartían punto. Si no, desenlázalos antes. |
| La vía salta al origen | El `SplineContainer` está en el **mismo GameObject** que el builder | `Bake()` pone el transform en identidad. Separa el contenedor en otro objeto. |
| El `up` no coincide | No se copió la rotación | Revisa el paso 4 del método. |
| "Spline cerrado" en consola | `Closed` activo en alguno de los dos | Desactiva `Closed` en el inspector del Spline antes de empalmar. |

### 1.10 Reglas para que un empalme quede invisible

Antes de tocar los botones, revisa estas seis cosas:

- [ ] **Misma altura (Y)** en los dos extremos.
- [ ] **Misma dirección de tangente**, con los últimos 3–5 m rectos.
- [ ] **Misma rotación / up** en el knot.
- [ ] **Mismos valores**: `Road Width`, `Curb Width`, `Curb Height`, `Bank Factor`.
- [ ] **Mismo estado de puente**: los dos con `Generate Bridge` o los dos sin él.
- [ ] **`Bank Fade At Ends` activo** en los dos.

Y para el micro-hueco que siempre queda:

- **Empalma en recta.** Es la solución más limpia y no requiere código.
- **Solapa 0.3–0.5 m** si no puedes evitarlo, pero baja el pedazo que se mete **5 mm** para no provocar z-fighting.
- **Tapa la junta** con un paso de cebra, una rejilla o una decal.

> **Regla de oro:** una vía continua debe ser **un solo spline**. Los empalmes son para cambios de configuración (puente → vía normal), no para partir una carretera en trozos.
>
> La única excepción es un **cruce**: ahí la vía se corta a propósito para que el pad de `SplineJunction` ocupe el hueco (sección 1.11).

**Si aun así partes una curva en dos splines**, ten en cuenta:

- El empalme **no es mágico**: la curvatura de cada lado la decide el handle de su propio knot. Para que la curva se vea continua, los dos handles del punto de unión deben ser **colineales** con la tangente y proporcionales al largo de cada tramo. `Match Endpoint` garantiza la dirección y limita el largo, pero no puede inventar la curvatura que falta.
- **No uses `Auto` para cerrar una curva**: Unity recalcula los handles mirando los knots vecinos y, si los dos splines tienen formas distintas, uno de los bordes queda con una inclinación que ya no se corrige. Usa `Match Endpoint` y luego `Broken`.
- Si la curva es larga y cerrada, **un solo spline** siempre dará mejor resultado que dos empalmados.

### 1.11 Intersecciones: `SplineJunction`

**Nunca dejes que dos cintas de asfalto se crucen completas a la misma altura.** Eso produce z-fighting (manchas oscuras que parpadean) y bordes que se atraviesan.

La regla es: **cada vía termina en la boca del cruce y el hueco lo rellena una pieza aparte.** Esa pieza la genera `SplineJunction`.

> Archivos: `SplineJunction.cs` (runtime) y `Editor/SplineJunctionEditor.cs` (botones y diagnóstico).

#### 1.11.1 Cómo preparar las vías (esto es lo que más importa)

`SplineJunction` **no recorta nada**: lee la posición de los extremos y rellena el hueco que quede entre ellos. Por eso el hueco tiene que existir.

**Regla:** deja un hueco en **todas** las vías que llegan al cruce, incluida la vía principal.

Ejemplo, cruce en T (la principal va en X, la secundaria en −Z):

```text
        vía principal (spline A)          vía principal (spline B)
   ─────────────────────────┐      ┌─────────────────────────
                            │      │
                            │ PAD  │   ← aquí no hay asfalto:
                            │      │      lo genera el Junction
   ─────────────────────────┘      └─────────────────────────
                            ▲
                            │  vía secundaria (spline C)
```

1. Corta la vía principal en dos splines (A y B) y **separa** los extremos: ese hueco es el cruce.
2. La vía secundaria (C) termina en el **borde** del hueco, no dentro.
3. Deja los últimos 3–5 m de cada rama **rectos** y **planos** (usa `Bank Fade At Ends`).
4. Todos los extremos deben quedar al **mismo Y**.
5. Añade un `SplineJunction` en un GameObject vacío y asigna los 3 brazos.

El tamaño del hueco lo decides tú moviendo los knots. Como referencia:

| Tipo | Brazos | Hueco recomendado |
|---|---|---|
| Empalme tapado (2) | 2 | El ancho de la vía. Solo si las dos van en la **misma dirección**; para una curva de 90° usa un solo spline. |
| T (3) | 3 | Ancho de la secundaria + 4 m en la principal |
| Cruz (4) | 4 | Ancho de cada vía + 4 m en la otra |

Si el hueco es más pequeño que el ancho de la vía que entra, el contorno se cruza y el pad se pliega. El componente lo detecta y avisa.

#### 1.11.2 Campos del inspector

| Campo | Qué hace |
|---|---|
| `Arms` | Lista de 2–4 brazos. Cada uno: `Road` (el `SplineRoadBuilder`) y `Use Start` (✅ inicio del spline, ❌ final). |
| `Depth` | Grosor de la losa cuando ningún brazo es puente. 0.4 m por defecto. |
| `Match Bridge Depth` | Si algún brazo tiene `Generate Bridge`, usa su `Bridge Depth` para el pad. |
| `Surface Offset` | Sube o baja el pad en metros. Úsalo solo para corregir z-fighting (±0.005). |
| `Road UV Tile Size` | Metros por repetición del asfalto. **Ponlo igual que en `SplineRoadBuilder`**. |
| `Structure UV Tile Size` | Metros por repetición del concreto de las paredes. |
| `Generate Collider` | Crea o actualiza un `MeshCollider` con la malla del pad. |
| `Road Material` | Submalla 0 (asfalto). |
| `Structure Material` | Submalla 1 (paredes y fondo). Vacío → usa el asfalto. |
| `Paint Material` | Submalla 2 (cebras). Vacío → usa la estructura. |
| `Generate Crosswalks` | Genera una cebra por brazo. |
| `Crosswalk Inset` | Metros desde la boca hacia el centro donde empieza la cebra. |
| `Crosswalk Width` | Largo de la cebra en el sentido de la vía. |
| `Stripe Width` / `Stripe Gap` | Ancho de cada franja blanca y separación entre franjas. |
| `Paint Height` | Altura de la pintura sobre el asfalto (0.01 m). Evita z-fighting. |

#### 1.11.3 Flujo de trabajo

1. Prepara el hueco (sección 1.11.1) y hornea las vías con `Bake Road`.
2. Crea un GameObject vacío `Junction_T` → `Add Component → Spline Junction`.
3. Rellena `Arms` con los 3–4 `SplineRoadBuilder`.
4. Asigna `Road Material` y `Structure Material` (los mismos de las vías).
5. `Road UV Tile Size` = el mismo valor que en las vías.
6. Pulsa **Bake Junction**.
7. Selecciona el objeto: el gizmo cian dibuja el contorno exacto del pad.
8. Si algo no cuadra, el bloque **Diagnóstico** del inspector lo dice.

`Bake Junction` **no** hornea las vías: si mueves un spline, primero `Bake Road` en esa vía y después `Bake Junction`.

#### 1.11.4 El algoritmo, paso a paso

Todo el cálculo vive en `TryBuildPad`, que comparten `Bake()` y el gizmo. Así lo que dibuja la Scene View es exactamente la malla que se va a generar.

**Paso 1 — Recolectar las bocas.**

```csharp
foreach (var arm in arms)
{
    var info = arm.road.GetEndInfo(arm.useStart);
    if (info.tangent.sqrMagnitude < 0.0001f) return false; // spline inválido
    infos.Add(info);
}
```

Cada brazo aporta un `EndInfo`: posición, tangente, up, bordes del asfalto, ancho, si es puente y el estado del peralte. Es el mismo struct que usan `Check Seam` y `Match Endpoint`.

**Paso 2 — Centro y plano medio.**

```csharp
center = promedio(info.position);
up = normalize(promedio(info.up));
```

El up medio es la normal del plano del pad. Con `Bank Fade` los tres up son casi verticales y el pad sale plano. Si un brazo está peraltado, el up medio se inclina y el pad también.

**Paso 3 — Aplanar.**

```csharp
static Vector3 Flatten(Vector3 p, Vector3 center, Vector3 up, float offset)
{
    return p - up * Vector3.Dot(p - center, up) + up * offset;
}
```

Proyecta cualquier punto al plano del pad y le suma `Surface Offset`. Se aplica a los centros y a los dos bordes de cada boca: la malla queda perfectamente plana aunque los splines tengan diferencias de milímetros.

> Es un método **estático** y no una función local a propósito: en C# una función local no puede capturar parámetros `out`, y `up` lo es dentro de `TryBuildPad`.

**Paso 4 — Ordenar las bocas por ángulo.**

```csharp
Vector3 fwdRef = Vector3.ProjectOnPlane(infos[0].position - center, up).normalized;
float angle = Vector3.SignedAngle(fwdRef, outward, up);
mouths.Sort((x, y) => x.angle.CompareTo(y.angle));
```

`fwdRef` es la dirección de la primera boca y sirve de referencia. `SignedAngle` devuelve el ángulo de −180° a 180° alrededor de `up`. Al ordenar, el contorno se puede recorrer sin cruzar los brazos.

**Paso 5 — Elegir el orden de los dos bordes de cada boca.** Es el paso que decide si el pad sale bien o con una diagonal rara. Se explica aparte en 1.11.5.

**Paso 6 — Construir el contorno.**

```csharp
foreach (var mouth in mouths)
{
    outline.Add(mouth.b);
    outline.Add(mouth.a);
}
```

El contorno es `[b0, a0, b1, a1, ...]`. Se entra por el borde `b` y se sale por el `a`, de modo que el segmento `a_i → b_(i+1)` es la **esquina** entre dos bocas, no una diagonal por dentro de una boca.

**Paso 7 — Tapa en abanico.**

```csharp
for (int i = 0; i < outline.Count; i++)
{
    AddTriangle(flatCenter, outline[i], outline[(i + 1) % outline.Count], up);
}
```

Cada triángulo une el centro del pad con dos puntos consecutivos del contorno. `AddTriangle` corrige el winding comparando la normal del triángulo con `up`, así que el orden del contorno no afecta a las caras visibles.

El abanico funciona si el polígono es **estrellado** respecto al centro (que el centro "vea" todo el contorno). `WarnIfFanFolds` recorre los triángulos y avisa si el signo del área cambia.

**Paso 8 — Grosor.**

```csharp
float padDepth = depth;
if (matchBridgeDepth)
    foreach (var info in infos)
        if (info.bridge) padDepth = Mathf.Max(padDepth, info.bridgeDepth);

Vector3 down = -up * padDepth;
```

Si un brazo es puente, el pad usa su profundidad para que la losa empalme. Si no, usa `Depth`.

**Paso 9 — Paredes laterales.**

```csharp
for (int i = 0; i < mouths.Count; i++)
    AddWall(mouths[i].a, mouths[(i + 1) % mouths.Count].b, down, ...);
```

Solo se generan paredes en las **esquinas** (`a_i → b_(i+1)`). Las bocas quedan abiertas porque ahí entra el asfalto de cada vía.

**Paso 10 — Fondo.** El mismo contorno, desplazado `down`, con normal `-up`.

**Paso 11 — Cebras.** Por cada boca se dibujan franjas paralelas a la dirección de la vía, separadas por `Stripe Gap`, dentro de una banda de `Crosswalk Width` que empieza a `Crosswalk Inset` de la boca. Van a `Paint Height` sobre el asfalto.

**Paso 12 — Malla y submallas.**

```csharp
mesh.subMeshCount = 3;
mesh.SetIndices(asphalt,   MeshTopology.Triangles, 0);
mesh.SetIndices(structure, MeshTopology.Triangles, 1);
mesh.SetIndices(paint,     MeshTopology.Triangles, 2);
```

**Paso 13 — Materiales, collider e identidad.** El `MeshRenderer` recibe tres materiales con los mismos fallbacks que las vías. El objeto se pone en posición 0 y rotación identidad, porque los vértices ya están en coordenadas de mundo.

#### 1.11.5 Por qué `a` y `b` van en ese orden

`Cross(outward, up)` apunta hacia el lado de ángulo **decreciente**. Por eso el borde con menor proyección sobre él es el del lado de ángulo **creciente**:

```csharp
Vector3 lateral = Vector3.Cross(outward, up).normalized;

Vector3 ea = Flatten(info.leftEdge);
Vector3 eb = Flatten(info.rightEdge);

if (Dot(ea - mouthCenter, lateral) > Dot(eb - mouthCenter, lateral))
    (ea, eb) = (eb, ea);   // deja en 'a' el borde del lado de ángulo creciente
```

Con eso:

- `a` = borde que mira hacia la **boca siguiente**.
- `b` = borde que mira hacia la **boca anterior**.

Y el contorno `[b, a]` recorre el polígono en el sentido del ángulo creciente. Si los intercambias, cada boca se cierra con una diagonal y el pad queda con triángulos cruzados.

**Cómo comprobarlo a mano:** con `up = +Y` y una boca hacia `+X`, `Cross(+X, +Y) = +Z`. El borde que esté hacia `−Z` es el de ángulo creciente (girar de `+X` hacia `−Z` es positivo alrededor de `+Y`). Ese es `a`.

#### 1.11.6 Winding automático

Igual que en `SplineRoadBuilder`, ni la tapa ni el fondo dependen del orden de los vértices:

```csharp
Vector3 cross = Vector3.Cross(b - a, c - a);
if (Vector3.Dot(cross, normal) >= 0f) { /* a, b, c */ }
else                                  { /* a, c, b */ }
```

Se compara la normal geométrica con la normal deseada (`up` en la tapa, `-up` en el fondo, `outward` en las paredes). Si no coinciden, se invierten dos vértices. Las paredes, además, invierten `outward` si apunta hacia dentro:

```csharp
if (Vector3.Dot(outward, a - center) < 0f) outward = -outward;
```

#### 1.11.7 UVs

- Tapa, fondo y cebras: UV de mundo en XZ (`p.x / tileSize`, `p.z / tileSize`). La escala coincide con la vía, pero la textura no es 100 % continua en la costura.
- Paredes: UV explícitas. `U` recorre la esquina (`longitud / structureUvTileSize`) y `V` baja por la pared (`padDepth / structureUvTileSize`). Así el concreto no se estira.

#### 1.11.8 El gizmo

Con el objeto seleccionado se dibuja:

- El **contorno** del pad en cian.
- Una línea del centro a cada boca.
- Una esfera en cada borde `a` y `b`.
- El centro en amarillo.

Usa `TryBuildPad(false, ...)`: el mismo cálculo que `Bake`, pero sin escribir warnings en consola.

#### 1.11.9 Relación con `SplineRoadBuilder`

| Elemento | Dónde vive | Quién lo usa |
|---|---|---|
| `EndInfo` / `GetEndInfo` | `SplineRoadBuilder` | Check Seam, Match Endpoint, SplineJunction |
| `Bank Fade At Ends` | `SplineRoadBuilder` | Garantiza que la boca sea plana |
| `Road Width` | `SplineRoadBuilder` | Define el ancho de la boca |
| `Bridge Depth` | `SplineRoadBuilder` | Grosor del pad si un brazo es puente |
| `Road UV Tile Size` | `SplineRoadBuilder` | Debe coincidir con el del Junction |
| Submallas 0/1/2 | Ambos | Asfalto / estructura / metal vs pintura |

El Junction **no** modifica las vías: es un consumidor de `EndInfo`. Por eso convive con `Match Endpoint` y `Check Seam` sin conflictos.

#### 1.11.10 Limitaciones de la v1

- **No recorta las vías.** El hueco lo preparas tú. Cada brazo debe **terminar** en el borde del pad; si su asfalto entra dentro, se superpone.
- **Con 2 brazos, solo empalmes rectos.** Dos vías a 90° se solapan en la esquina; para un giro usa un solo spline.
- **Sin bordillos perimetrales.** El bordillo de cada vía termina abierto en la boca. Soluciones: `Curb Width = 0` en los tramos que llegan, o tapar la boca con un cubo de ProBuilder.
- **Pad plano.** Si las bocas están a distinta altura, se aplana a la media y avisa.
- **Brazos radiales.** Dos brazos casi paralelos producen un contorno que se cruza.
- **Sin aceras ni esquinas redondeadas.** Para una plaza o un cruce con isla, modela el perímetro en ProBuilder.
- **Cebras rectas.** No siguen la curva de la vía.

Para un circuito, la mejor solución sigue siendo **paso a desnivel** (puente o túnel): no hay cruce, no hay pad y el tráfico no se corta.

#### 1.11.11 Problemas y soluciones

| Síntoma | Causa | Solución |
|---|---|---|
| El pad tiene un triángulo que cruza la boca | `a` y `b` invertidos | Revisa el orden en `TryBuildPad` (sección 1.11.5) |
| El pad queda por debajo o por encima del asfalto | `Surface Offset` o distinto Y | Iguala el Y de los splines; usa `Surface Offset` solo para ±5 mm |
| Manchas oscuras donde el pad toca la vía | El asfalto de la vía entra dentro del pad | Recorta la vía hasta la boca |
| El pad se ve como una estrella doblada | Hueco más pequeño que el ancho de un brazo | Separa más los extremos |
| Falta un trozo de pad | Menos de 2 brazos o un brazo sin spline | Revisa `Arms` y el diagnóstico |
| La textura del pad no coincide con la vía | `Road UV Tile Size` distinto | Iguala el valor en los dos componentes |
| La losa del pad es más fina que el puente | `Match Bridge Depth` desactivado | Actívalo o iguala `Depth` |
| Las cebras parpadean | `Paint Height` = 0 | Súbelo a 0.01 m |

---

## 2. Texturas y materiales (paso a paso exacto)

### 2.1 Importar la textura del asfalto (`Road008A_1K-JPG_Color.jpg`)
1. Selecciona la textura en el Project.
2. En el Inspector:
   - **Texture Type:** Default
   - **sRGB (Color Texture):** ✅
   - **Alpha Source:** None
   - **Wrap Mode:** Repeat
   - **Filter Mode:** Bilinear (o Trilinear)
   - **Aniso Level:** 4–8
   - **Max Size:** 1024 (o 2048 si tienes 2K)
   - **Compression:** Normal Quality
   - **Generate Mip Maps:** ✅
3. **Apply**.

### 2.2 Crear el material URP
1. `Assets > Create > Material` → `M_Road_Asphalt`.
2. Shader: **Universal Render Pipeline/Lit**.
3. Base Map: `Road008A_1K-JPG_Color`.
4. Ajustes:
   - **Metallic:** 0
   - **Smoothness:** 0.15–0.3 (asfalto rugoso)
   - **Tiling:** 1,1 (el script ya maneja las UVs en metros)
5. Si tienes normal map (`..._NormalGL.jpg`):
   - Impórtala con **Texture Type: Normal Map**.
   - Asígnala en **Normal Map** del material.
   - Ajusta **Normal Strength** a 0.6–1.0.

### 2.2.1 Material de pilares (opcional)
Los pilares usan su propia submalla (**Element 3**), así que pueden tener una textura distinta a la estructura del puente.

1. Crea un material `M_Pier_Stone` con shader **Universal Render Pipeline/Lit**.
2. En **Base Map**, asigna la textura de piedra, concreto o ladrillo.
3. Ajustes recomendados:
   - **Metallic:** 0
   - **Smoothness:** 0.1–0.2
   - **Tiling:** 1,1 (el script maneja las UVs en metros)
4. Importa la textura con **Wrap Mode: Repeat**, **sRGB** y **Generate Mip Maps**.
5. En el componente `Spline Road Builder`, bloque **Pilares**, asigna el material en **`Pier Material`**.
6. Ajusta **`Pier UV Tile Size`**: metros que cubre una repetición (2 = una repetición cada 2 m; 1 = cada 1 m; 4 = piedra más grande).
7. Pulsa **Bake Road** y verifica que el **Element 3** del `MeshRenderer` tenga el material.

> Asigna el material en el campo `Pier Material` del componente, no directamente en el slot del `MeshRenderer`: al hornear, el script reemplaza los slots con los materiales configurados en el componente.

### 2.3 Materiales recomendados
| Material | Textura | Metallic | Smoothness |
|----------|---------|----------|------------|
| `M_Road_Asphalt` | asfalto | 0 | 0.2 |
| `M_Concrete` | concreto limpio | 0 | 0.15 |
| `M_Concrete_Dirty` | concreto con manchas | 0 | 0.1 |
| `M_Metal_Railing` | metal pintado | 0.6–0.8 | 0.4–0.6 |
| `M_Pier_Stone` | piedra/concreto de pilar | 0 | 0.1–0.2 |
| `M_Brick` | ladrillo | 0 | 0.2 |
| `M_Plaster_Cream` | friso/estuco | 0 | 0.1 |
| `M_Roof_Terracotta` | teja | 0 | 0.25 |
| `M_Glass` | vidrio | 0.1 | 0.9 |
| `M_Wood` | madera | 0 | 0.3 |
| `M_Grass` | pasto | 0 | 0.1 |

### 2.4 Dónde conseguir texturas gratis
- **Poly Haven** (`polyhaven.com/textures`): CC0, PBR completas (color, normal, roughness, AO). Ideal para asfalto, concreto, metal, ladrillo, teja.
- **AmbientCG** (`ambientcg.com`): CC0, excelente para concreto, piedra, madera, metal.
- **Textures.com**: plan gratuito limitado.
- **Unity Asset Store**: packs gratuitos de materiales y props.
- **Kenney** (`kenney.nl`) y **Quaternius**: modelos 3D low-poly CC0 para placeholders.
- **Sketchfab**: referencias y modelos con licencias CC (revisa la licencia antes de usarlos en el juego).

### 2.5 Estructura de carpetas recomendada
```
Assets/
├── _GameEncava/
│   ├── Art/
│   │   ├── Materials/
│   │   │   ├── Roads/
│   │   │   ├── Buildings/
│   │   │   ├── Props/
│   │   │   └── Nature/
│   │   ├── Textures/
│   │   │   ├── Roads/
│   │   │   ├── Buildings/
│   │   │   ├── Props/
│   │   │   └── Nature/
│   │   ├── Models/
│   │   │   ├── Bridges/
│   │   │   ├── Buildings/
│   │   │   ├── Props/
│   │   │   └── Nature/
│   │   └── Prefabs/
│   │       ├── Bridges/
│   │       ├── Buildings/
│   │       ├── Props/
│   │       └── Nature/
```

Nombres: `M_` material, `T_` textura, `SM_` static mesh, `P_` prefab.

---

## 3. ProBuilder: lo mínimo para no ser modelador

### 3.1 Herramientas clave
- `Window > ProBuilder > ProBuilder Window`.
- **New Shape**: Cube, Cylinder, Cone, Sphere, Torus, Arch, Pipe, Stairs.
- **Object mode / Vertex / Edge / Face**: cambia con los botones superiores.
- **Extrude (Ctrl+E)**: saca caras hacia afuera (ideal para muros, vigas, túneles).
- **Bevel**: redondea bordes (muy útil para que no se vea "caja dura").
- **Inset**: crea un borde interior (marcos de ventanas, paneles).
- **Subdivide**: divide caras para detallar.
- **Bridge Edges**: conecta dos bordes (tubos, túneles).
- **UV Editor**: `Window > ProBuilder > UV Editor` para ajustar texturas.
- **ProBuilderize**: convierte un mesh normal en editable.
- **Snapping**: activa el snapping a grid para alinear módulos.

### 3.2 Regla de oro: kit modular
No modeles una ciudad completa. Modela **módulos reutilizables**:
- 1 módulo de calle (20 m).
- 1 módulo de puente (20 m).
- 3–5 módulos de fachada (3–4 pisos).
- 1 módulo de techo.
- 5–8 props (parada, kiosco, poste, banco, matero, semáforo).
- 3–4 tipos de vegetación.

Luego duplicas, rotas, cambias color y escala. Eso da variedad sin modelar de más.

### 3.3 Atajos que ahorran horas
- `Ctrl+D` duplicar.
- `Ctrl+E` extrude.
- `Ctrl+Shift+E` extrude por cara.
- Mantén `Shift` para seleccionar aristas/caras en cadena.
- Usa **Grid Snapping** en 0.5 m o 1 m para que todo encaje.
- Antes de texturizar, asigna un material temporal gris para ver volúmenes.

---

## 4. Recetas de objetos

### 4.1 Puente modular (ProBuilder)
**Medidas base:**
- Losa: largo 20 m, ancho 9 m, grosor 0.8 m.
- Vigas laterales: 0.5 × 1.5 × 20 m.
- Pilares: 1.5 × altura × 1.5 m.
- Barandilla: 1.1 m de alto.

**Pasos:**
1. `New Shape > Cube` → escala a `20 × 0.8 × 9`. Nómbralo `SM_Bridge_Deck`.
2. Duplica y escala a `20 × 1.5 × 0.5` para las dos vigas laterales; colócalas bajo los bordes.
3. Crea un cubo `1.5 × 6 × 1.5` para el pilar; duplícalo cada 20 m.
4. Crea el estribo (abutment) en los extremos: cubo `3 × 4 × 9`.
5. Barandilla:
   - Poste: cubo `0.1 × 1.1 × 0.1`, duplica cada 2.5 m.
   - Barra superior: cubo `20 × 0.08 × 0.08`.
   - Barra media: igual, a 0.6 m de altura.
6. Selecciona todo y `ProBuilderize` si hace falta; asigna `M_Concrete` a la estructura y `M_Metal_Railing` a la barandilla.
7. Guarda como prefab `P_Bridge_20m`.

> Para el puente curvo, usa el `SplineRoadBuilder` con `Generate Bridge` y añade a mano los pilares/vigas con ProBuilder donde haga falta.

### 4.2 Rampa
**Opción A (spline):** crea un spline que suba 3 m en 30 m (10%). Activa `Generate Bridge` con `Bridge Depth` 1.5 m para muros laterales. Bake.

**Opción B (ProBuilder):**
1. Crea un cubo `30 × 1 × 9`.
2. En modo Vertex, selecciona los 4 vértices de un extremo y súbelos 3 m.
3. Añade muros laterales con `Extrude` hacia abajo.
4. Suaviza las aristas con `Bevel` (0.1–0.2).
5. Asigna `M_Concrete` y añade barandilla.

### 4.3 Túnel
**Portal (ProBuilder):**
1. Crea un cubo `10 × 7 × 3` (ancho × alto × profundidad).
2. En modo Face, selecciona la cara frontal y trasera, y bórralas.
3. Selecciona las caras interiores y usa `Extrude` negativo para ahuecar.
4. Alternativa rápida: crea 3 cubos (2 paredes + 1 techo) formando un marco.
5. Añade un arco con `New Shape > Arch` si tu versión lo tiene; si no, usa `Bevel` en las esquinas superiores.
6. Asigna `M_Concrete_Dirty` y añade luces dentro.

**Terreno:**
1. Esculpe una cortada en la montaña con Terrain Tools.
2. Coloca el portal en la entrada y salida.
3. El interior puede ser un túnel de cubos con techo; el terreno de arriba queda como montaña.
4. Añade un `Box Collider` trigger dentro para cambiar niebla/iluminación al entrar.

### 4.4 Barandilla decorativa (ProBuilder)
1. Poste: cubo `0.1 × 1.1 × 0.1`.
2. Barra superior: cubo `2.5 × 0.08 × 0.08`.
3. Barra media: igual a 0.6 m.
4. Duplica el módulo cada 2.5 m.
5. Agrupa y guarda como `P_Railing_2.5m`.
6. Para curvas, usa el `SplineRoadBuilder` con `Generate Railings`.

### 4.5 Edificio modular
**Módulo de fachada (3 × 3.5 m):**
1. Cubo `3 × 3.5 × 0.3` (panel de pared).
2. `Inset` la cara frontal 0.4 m y `Extrude` negativo 0.05 para el marco de la ventana.
3. Añade un cubo de vidrio `1.2 × 1.4 × 0.05`.
4. Añade dintel y alféizar con cubos finos.
5. Duplica el módulo en horizontal y vertical.
6. Techo: cubo `3.2 × 0.3 × 3.2` + teja con `M_Roof_Terracotta`.
7. Variaciones: cambia el color del friso (`M_Plaster_Cream`, `M_Plaster_Ochre`, `M_Plaster_Teal`), añade balcones, toldos, aire acondicionado.

**Edificio completo:**
- 2–4 pisos en el centro (colonial).
- 5–10 pisos en zonas comerciales.
- Planta baja con local comercial (vidrio + toldo).

### 4.6 Props venezolanos (medidas y ideas)
| Prop | Medidas | Detalles |
|------|---------|----------|
| Parada de bus | 4 × 2.5 × 2 | techo, 2 postes, banca, cartel |
| Kiosco/arepera | 3 × 2.5 × 2 | mostrador, toldo, cartel, nevera |
| Poste de luz | 0.15 × 6 × 0.15 | brazo, luminaria, cables |
| Semáforo | 0.2 × 4 × 0.2 | 3 luces, caja de control |
| Banco | 1.8 × 0.9 × 0.6 | madera + metal |
| Matero | 1 × 0.6 × 1 | concreto, planta tropical |
| Valla publicitaria | 6 × 3 × 0.2 | 2 postes, panel |
| Tanque de agua | 1.5 × 2 × 1.5 | metal/plástico, tubería |
| Aire acondicionado | 0.8 × 0.6 × 0.4 | caja + rejilla |
| Cableado | líneas finas | entre postes, da mucho sabor |

**Paleta colonial venezolana:** crema, ocre, terracota, blanco, azul teal, coral, verde oliva. Usa 3–5 colores dominantes y repítelos.

---

## 5. Composición de circuitos "cheveres"

### 5.1 Ritmo
Alterna: **recta amplia → curva → landmark → puente → túnel → plaza → calle angosta → rampa → meta**.
- Cada 30–60 s debe cambiar el escenario.
- No pongas rectas de más de 300 m sin algo visual.
- Usa los landmarks (Teatro Municipal, Universidad, Parque Negra Hipólita, Lago de Valencia) como puntos de referencia.

### 5.2 Legibilidad a velocidad
- El jugador debe entender la curva antes de llegar: usa barandillas, setos, luces, flechas en el piso.
- Evita decoración que tape la línea de visión en curvas rápidas.
- Contrasta el asfalto con el entorno (asfalto oscuro, aceras claras, vegetación saturada).

### 5.3 Elevación
- Puente sobre un valle o río.
- Túnel a través de la montaña.
- Rampa hacia un mirador con vista a la ciudad.
- Usa la elevación para crear "momentos" y no solo para conectar.

### 5.4 Riesgo/recompensa
- Calles anchas = velocidad.
- Calles angostas = tensión.
- Atajos con rampas o puentes peatonales.
- Paradas de bus en zonas complicadas = más puntos.

### 5.5 Ejemplo de circuito Valencia (inspirado)
1. **Salida:** Av. Bolívar, recta amplia.
2. **Curva 1:** glorieta de la Plaza Bolívar (landmark: Teatro Municipal).
3. **Puente:** cruce sobre el río/valle, con barandillas.
4. **Túnel:** bajo el cerro, con luces.
5. **Rampa:** subida al mirador de la Universidad.
6. **Zona técnica:** calles del centro, curvas cerradas.
7. **Recta final:** bajada al Lago de Valencia.
8. **Meta:** frente al parque.

---

## 6. Plan visual por fases

### Fase 0 — Dirección de arte (1–2 días)
- Moodboard: Valencia real + estilo del juego.
- Paleta de colores (5 principales + 3 de acento).
- Referencias de puentes, túneles, edificios, props.
- Decidir estilo: **semi-realista estilizado low-poly** (rendimiento + lectura rápida).

### Fase 1 — Blockout (3–5 días)
- Terreno base: montañas, valle, lago.
- Splines de todas las vías.
- Volúmenes de edificios con cubos.
- Puentes/túneles/rampas con ProBuilder en gris.
- Prueba de manejo del bus en todo el circuito.

### Fase 2 — Kit modular (1–2 semanas)
- Puente modular, rampa, túnel, barandilla.
- 3–5 fachadas, techos, locales.
- 5–8 props urbanos.
- 3–4 vegetaciones.
- Todo con materiales planos/grises.

### Fase 3 — Texturizado (1 semana)
- Materiales PBR (asfalto, concreto, metal, ladrillo, teja, friso, vidrio, madera).
- UVs correctas (sin estiramientos).
- Decals: grietas, manchas, grafitis, señales.
- Variaciones de color por edificio.

### Fase 4 — Set dressing (1 semana)
- Props: paradas, kioscos, postes, bancos, materos, vallas.
- Vegetación: palmas, samanes, arbustos.
- Cableado, tanques, aires acondicionados.
- Murales y carteles con sabor venezolano.

### Fase 5 — Iluminación y post-proceso (3–5 días)
- Sol cálido de tarde, sombras suaves.
- Fog volumétrico para profundidad.
- Bloom suave, vignette, color grading cálido.
- Luces de túnel y farolas.

### Fase 6 — Optimización (3–5 días)
- LODs en edificios y vegetación.
- Static batching, occlusion culling.
- Compartir materiales/atlas.
- Presupuesto de texturas (ver sección 7).

### Fase 7 — Polish (1 semana)
- VFX: polvo, humo, chispas, lluvia.
- Audio: tráfico, cláxones, aves, pasos.
- UI del HUD integrada.
- Pruebas de manejo y ajustes de dificultad.

---

## 7. Presupuesto técnico recomendado

| Elemento | Recomendación |
|----------|---------------|
| Texturas de props | 512–1024 px |
| Texturas de edificios | 1024–2048 px |
| Texturas de héroe (bus, landmark) | 2048 px |
| Materiales únicos | evitar; usar atlas/trim sheets |
| Draw calls (PC) | < 1500–2000 |
| Draw calls (móvil) | < 500 |
| Triángulos por edificio | 500–3000 |
| Triángulos por prop | 50–500 |
| Luces en tiempo real | pocas; preferir baked/mixed |
| Capas de terreno | 4–6 |
| Resolución de heightmap | 513–1025 según tamaño |

---

## 8. Checklist final

- [ ] Ambos lados de la carretera se ven y tienen textura.
- [ ] Las UVs no se estiran en laterales ni en curvas.
- [ ] El puente tiene losa, laterales, fondo y barandillas.
- [ ] Los pilares llegan al terreno (o están modelados a mano) y quedan a los lados, dejando libre la vía de abajo.
- [ ] Los pilares usan su material propio (`Pier Material`) y la textura no se estira.
- [ ] La barandilla cubre solo el tramo deseado (por ejemplo, el puente) cuando aplica, o todo el spline si así se quiere.
- [ ] La barandilla está a la distancia lateral deseada respecto al asfalto (`Railing At Curb Edge` / `Railing Distance From Asphalt`).
- [ ] Los empalmes entre splines dan **Check Seam OK** (posición, Y, tangente, up, anchos y puente).
- [ ] Las curvas rápidas conservan el peralte y los extremos están planos (`Bank Fade At Ends`).
- [ ] Las intersecciones no tienen dos asfaltos superpuestos ni z-fighting.
- [ ] Cada cruce tiene su `SplineJunction` con 2–4 brazos y el gizmo coincide con los bordes del asfalto.
- [ ] Las bocas del cruce están al mismo Y y con `Bank Fade At Ends` activo.
- [ ] Las cebras están a `Paint Height` > 0 y no parpadean.
- [ ] Las rampas no pasan de 12% y el bus las sube.
- [ ] Los túneles tienen portal, interior y colisión.
- [ ] Los edificios comparten materiales y tienen variaciones.
- [ ] Hay props suficientes para que la ciudad no se vea vacía.
- [ ] La iluminación es cálida y legible a velocidad.
- [ ] El circuito tiene landmarks y cambios de elevación.
- [ ] LODs, batching y occlusion funcionan.
- [ ] El bus recorre todo el mapa sin atascarse.

---

## 9. Siguiente paso recomendado

1. Re-bakea una vía de prueba con el nuevo script y verifica los dos lados.
2. Crea un spline de puente y activa `Generate Bridge` + `Generate Railings`. Ajusta el **Rango de barandilla** para que solo cubra el puente.
3. Empalma los tramos:
   - Asigna el `Neighbor` en el bloque **Empalme (editor)**.
   - Elige qué extremo usa cada uno.
   - Pulsa **Match Endpoint** → "Sí, copiar todo".
   - Pulsa **Check Seam** hasta que todo salga `OK`.
4. Activa `Bank Fade At Ends` en los dos tramos que se tocan (20–40 m en ciudad).
5. Consigue texturas CC0 (asfalto, concreto, metal, piedra) y crea los materiales.
6. Asigna `Pier Material` y ajusta `Pier UV Tile Size` para la textura de los pilares.
7. Modela el puente modular de 20 m en ProBuilder y guárdalo como prefab.
8. Duplica el módulo para el puente completo y prueba el bus.
9. Crea un cruce en T:
   - Corta la vía principal en dos splines y deja un hueco.
   - Recorta la secundaria hasta el borde del hueco.
   - `Bake Road` en las tres vías.
   - Añade `SplineJunction`, asigna los 3 brazos y pulsa **Bake Junction**.
   - Activa `Generate Crosswalks` para probar las cebras.
10. Revisa el gizmo cian del Junction: el contorno debe coincidir con los bordes del asfalto.

---

## 10. Problemas comunes

| Síntoma | Causa probable | Solución |
|---------|----------------|----------|
| La barandilla aparece en todo el spline | `Railing Start/End Distance` en 0 | Usa el slider **Rango de barandilla** o escribe las distancias |
| La barandilla no aparece | `Generate Railings` apagado o rango invertido | Actívalo y revisa que el fin sea mayor que el inicio |
| La barandilla queda muy lejos del asfalto | `Railing At Curb Edge` activo con un `Curb Width` grande | Desactívalo y baja `Railing Distance From Asphalt` |
| La barandilla queda flotando fuera del bordillo | `Railing Distance From Asphalt` mayor que `Curb Width` | Reduce la distancia o aumenta `Curb Width` |
| Los pilares quedan en el centro de la vía de abajo | `Pier Placement = Center` | Cámbialo a **Both Sides** |
| Los pilares se apoyan sobre el asfalto de abajo | El raycast choca con la capa de carreteras | Asigna el terreno a una capa `Ground` y ajusta `Pier Ground Mask` |
| La textura de los pilares no cambia | Material asignado en el `MeshRenderer` y no en el componente | Asigna `Pier Material` y vuelve a hornear |
| La textura de los pilares se estira | `Pier UV Tile Size` no coincide con la escala | Ajusta `Pier UV Tile Size` (2 = repetición cada 2 m) |
| Las barras de la barandilla se ven huecas | Malla vieja sin tapas | Vuelve a hornear con la versión actual del script |
| **El asfalto se vuelve azul/gris y las barandillas salen como púas al ampliar el rango** | **La malla supera los 65.535 vértices y usa índices de 16 bits** | **Actualiza el script: `SplineRoadBuilder` ya fuerza `IndexFormat.UInt32` (sección 1.4). Re-bakea la vía** |
| Solo se ve un lado de la carretera | Malla vieja o material con Render Face incorrecto | Re-bakea y usa **Render Face: Front** en el material |
| Dos splines no se unen y queda un escalón | Distinta altura (Y), tangente, up o ancho | Usa **Check Seam** y luego **Match Endpoint** (secciones 1.8 y 1.9) |
| En la costura se ve una línea de luz o un salto de textura | Son dos mallas sin vértices compartidos (normales y UVs separadas) | Empalma en recta, solapa 5 mm o usa un solo spline para la vía continua |
| Las curvas perdieron el peralte | `Bank Fade Distance` cubre más de medio spline | Baja el valor o desactiva `Bank Fade At Ends` |
| El cruce tiene manchas oscuras o parpadeo | Dos asfaltos coplanares superpuestos (z-fighting) | Recorta un spline y rellena con un pad de ProBuilder o `SplineJunction` |
| **Match Endpoint** no mueve nada | Knots linked, contenedor en el mismo GameObject, spline `Closed` o extremos mal elegidos | Revisa la sección 1.9, desactiva `Closed` y separa el `SplineContainer` del builder |
| **Match Endpoint** deja un lazo en la curva | Empalme inicio↔inicio sin invertir la tangente, o handle más largo que el tramo | El método ya invierte y limita; si persiste, revisa el tramo y los knots |
| **Check Seam** marca 180° en la tangente | Los dos extremos son del mismo tipo (inicio↔inicio o final↔final) | Es correcto si una vía va al revés; si querías una bifurcación usa `SplineJunction` |
| **Check Seam** marca diferencia de bordes pero la tangente está bien | El `up` o el ancho no coinciden | Copia la rotación con **Match Endpoint** y revisa `Road Width` |
| Un borde de la curva queda inclinado y no se corrige | Empalme en `Auto` con dos curvaturas distintas | Pasa a `Broken`, usa **Match Endpoint** y activa `Bank Fade At Ends` |
| **SplineJunction** no genera nada | Menos de 2 brazos, un brazo sin `SplineContainer` o un spline inválido | Mira el bloque **Diagnóstico** y la consola |
| El pad del cruce tiene triángulos cruzados | `a` y `b` invertidos o hueco más pequeño que el ancho de la vía | Revisa la sección 1.11.5 y separa más los extremos |
| El pad queda flotando o hundido | Las bocas están a distinto Y | Iguala el Y o usa `Surface Offset` (±5 mm) |
| El asfalto de la vía se ve dentro del pad | La vía no está recortada en la boca | Recorta el spline hasta el borde del cruce y re-bakea |
| La textura del cruce no coincide con la vía | `Road UV Tile Size` distinto | Iguala el valor en `SplineJunction` y en las vías |

Con eso tienes la base para decorar toda la ciudad sin ser modelador 3D profesional.
