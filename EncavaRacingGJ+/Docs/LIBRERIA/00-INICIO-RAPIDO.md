# 🏁 00 — Inicio rápido

> Guía de primeros pasos con el proyecto real de Super Bus Racing. Sincronizado con Unity `6000.3.13f1`, la escena activa `Assets/Scenes/Mapa_Valencia.unity` y el código de `Assets/_Frameworks/` y `Assets/_GameEncava/`.

## 1. Abrir y ejecutar

1. Abre el proyecto en **Unity 6.3 LTS** (`6000.3.13f1`).
2. Carga la escena **`Assets/Scenes/Mapa_Valencia.unity`**. Es la única escena habilitada en `ProjectSettings/EditorBuildSettings.asset` (`AudioScene`, `Mapa_Andes` y `UpgradeScene` existen pero están deshabilitadas; `Main Level Scene.unity` no existe).
3. Dale **Play**. Empiezas en el menú principal.

## 2. Controles reales (verificados en el código)

| Acción | Teclado / Mando |
|--------|-----------------|
| Acelerar / freno y reversa | `W` / `S` (eje Y de `Move`); mando: `A` acelera, `B` frena/reversa (el stick Y no afecta velocidad) |
| Dirección | `A` / `D` o flechas izquierda/derecha; stick izquierdo X |
| Boost | `Shift` izquierdo o clic del stick izquierdo (`DashPressed`) |
| Pausa / menú | `Escape` (`PausePressed`) |
| Interactuar | `E` (`InteractPressed`) |
| Cambiar música | `Q` / `E` (`MusicInputHandler`) |

> `InputReader` (`_Frameworks/Input/InputReader.asset`) expone `Move`, `Look` y los eventos `JumpPressed`, `InteractPressed`, `PausePressed`. Los bindings reales están en `GameInput.inputactions`.

## 3. Recorrido de una partida (estado real)

1. **Menú principal** (`MainMenuScreen`): ver leaderboard, borrar guardar (con confirmación) o iniciar.
2. **Run** (`Playing`): el timer arranca en **200 s** (valor de escena; el script default es 90). Conduces el bus (`'Encava '`) por la ciudad, recoges pasajeros en paradas y los llevas a destino antes de que se agote el `parTime`.
3. Cada entrega gana **tiempo extra**, **dinero** y **reputación**; el día avanza de 5:00 a 19:30 (`dayLengthSeconds 90`).
4. Al cumplir condiciones de entrega se ofrece **selección de perk** (3 opciones de entre los no activos; `deliveriesPerPerk = 2` en escena).
5. Puedes entrar a la **tienda** (`Shop`) para comprar mejoras (`UpgradeService`, 6 mejoras, save id `game.upgrades`).
6. Cuando el tiempo se agota o llegas a Game Over, se calcula la puntuación (`RunScore`), se sube al **leaderboard** (`LeaderboardService`, `maxEntries 10` en escena) y se guarda la partida (`SaveController`, `game.wallet`).

## 4. Valores reales de escena (no confiar solo en defaults del script)

| Sistema | Valor en escena | Nota |
|---------|-----------------|------|
| `RunTimer.startTime` | 200 s | script default 90 |
| `RunTimer.crashPenalty` | 0 | script default 2 |
| `RunTimer.bonusTimePerPerk` | 4 | |
| `CityRouteManager.initialActiveCalls` | 2 | script default 6 |
| `CityRouteManager.maxActiveCalls` | 3 | |
| `CityRouteManager.parSpeed` | 16 m/s | |
| `FareBoard.baseCapacity` | 10 | |
| `FareBoard.baseBonusTime` | 4 s | |
| `Wallet.startingMoney` | 500 | |
| `LeaderboardService.maxEntries` | 10 | script default 3 |
| `DayNightCycle.dayLengthSeconds` | 90 | 5:00 → 19:30 |
| Perks en `perkPool` de escena | 6 de 7 assets | falta `HandlingBoost` |
| Mejoras en catálogo | 6 assets | todos maxLevel 6, baseCost 100 |

## 5. Mapa de lectura de la librería

```
00-INICIO-RAPIDO.md
    ↓
FRAMEWORK/README.md  → 01 … 11  (arquitectura modular reutilizable)
    ↓
JUEGO/README.md      → 01 … 15  (juego real de SBR)
```

Documentos clave por tema:
- Conducción y bus: `JUEGO/04-MODULO-BUS-CONDUCCION.md`
- Rutas, paradas, tarifas, reputación: `JUEGO/05-MODULO-RUTAS-PASAJEROS.md`
- Tienda, mejoras y perks: `JUEGO/06-MODULO-ECONOMIA-MEJORAS.md`
- Flujo de juego (menú, pausa, game over): `JUEGO/03-MODULO-FLUJO.md`
- UI y pantallas: `JUEGO/08-MODULO-UI.md`
- Audio y ajustes: `JUEGO/07-MODULO-AUDIO.md`
- Día/noche: `JUEGO/14-DIA-NOCHE.md`
- Guardado: `JUEGO/09-MODULO-GUARDADO.md`
- Scoring y leaderboard: `JUEGO/10-MODULO-SCORING-LEADERBOARD.md`
- Montaje de escena: `JUEGO/11-GUIA-MONTAJE.md`
- Bugs abiertos: `JUEGO/12-PENDIENTES-BUGS.md`
- Framework: `FRAMEWORK/01-CORE-EventBus.md` en adelante

## 6. Consejos para estudiar el código

- Los documentos de `LIBRERIA/` citan valores **reales de escena y assets**, no solo los defaults de los scripts. Si un dato difiere, gana el código/escena.
- Los scripts del juego están en `Assets/_GameEncava/` (sin namespace, `Assembly-CSharp`); el framework en `Assets/_Frameworks/` (namespaces `Framework.*`, asmdefs propios).
- Antes de cambiar algo, revisa `JUEGO/12-PENDIENTES-BUGS.md`: varios comportamientos "raros" son bugs conocidos y documentados (doble `InitCityRoutes`, `ShopScreen.RefreshContainers` fuera de rango, `PerkSeleccionScreen.Setup(null)` deja botones obsoletos, etc.).

---

*Parte de `Docs/LIBRERIA/`. Sincronizado con el código actual. No commits ni pushes automáticos.*
