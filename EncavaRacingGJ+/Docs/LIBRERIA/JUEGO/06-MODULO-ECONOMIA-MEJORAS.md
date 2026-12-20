# 💳 06 — Módulo: Economía y mejoras

> `Wallet`, `UpgradeData`/`UpgradeService`, `PerkData`/`PerkService`, tienda y selección de perks, con **tablas exactas de assets** y los bugs confirmados.

## 💰 Wallet

**Archivo:** `_GameEncava/Economy/Wallet.cs`

- `startingMoney = 500` en escena.
- Publica `MoneyChanged` al añadir/gastar dinero.
- Implementa `ISaveable` con save id `game.wallet`.

## ⬆️ UpgradeData y UpgradeService

**Archivos:** `_GameEncava/Economy/UpgradeData.cs`, `_GameEncava/Economy/UpgradeService.cs`  
**Assets:** `_GameEncava/Economy/UD - *.asset` (6 archivos)

### UpgradeData — campos exactos

| Campo | Default script | Uso |
|-------|----------------|-----|
| `id` | — | identificador de guardado |
| `displayName` | — | nombre mostrado |
| `description` | — | descripción |
| `stat` | — | `StatType` afectado |
| `bonusPerLevel` | 0.08 | bono por nivel (multiplicador) |
| `maxLevel` | 6 | nivel máximo |
| `baseCost` | 100 | costo base |
| `costGrowth` | 1.6 | crecimiento de costo |

Fórmulas:
- `CostFor(level) = RoundToInt(baseCost * pow(costGrowth, level))`
- `MultiplierFor(level) = 1 + bonusPerLevel * level`

> Corregido: los assets usan `bonusPerLevel` / `costGrowth`, **no** `multiplierPerLevel` / `valuePerLevel` (datos obsoletes eliminados).

### Tabla de los 6 assets reales (todos maxLevel 6, baseCost 100)

| Asset | id | Stat | bonusPerLevel | costGrowth |
|-------|-----|------|---------------|------------|
| `UD - Accel.asset` | `acceleration_plus` | Acceleration (1) | 0.10 | 3 |
| `UD - Capacity.asset` | `capacity_plus` | Capacity (6) | 0.25 | 2 |
| `UD - VEL.asset` | `top_speed` | MaxSpeed (0) | 0.20 | 2 |
| `UD- Brake.asset` | `Freno` *(typo)* | BrakeForce (2) | 0.12 | 2 |
| `UD- Handling.asset` | `manejo` | Handling (3) | 0.10 | 2 |
| `UD- Time.asset` | `tiempo` | TimeBonus (8) | 0.10 | 2 |

### UpgradeService

- Catálogo cableado a los 6 assets en escena.
- Save id `game.upgrades` (`ISaveable`).
- Compra con filtro por dinero y nivel máximo; aplica stats a `BusStats` mediante `ApplyAll` con fuente por mejora (acumulativo multiplicativo).
- `bus` y `wallet` cableados en escena.

## 🛒 UpgradeContainer (UI de cada mejora)

**Archivo:** `_GameEncava/Audio/UpgradeContainer.cs` (ruta real: está en **Audio**, no en Economy ni UI)

- Referencias UI: `bg`, `colors[]`, `title`, `description`, `cost`, `baseLevel`, `newLevel`, `baseBonus`, `newBonus`, botón `selec`.
- `TryBuy()` llama `shopScreen.BuyUpgrade(data)`; si tiene éxito, deshabilita el botón.
- `SetContainer(data, baseLevel)` rellena los textos.
- `shopScreen` se resuelve con `FindAnyObjectByType<ShopScreen>()`.

## 🛍️ ShopScreen

**Archivo:** `_GameEncava/UI/ShopScreen.cs`

- Pantalla de tienda con contenedores de mejoras y botón para iniciar run.
- `ChangeContainersFirstTime()` inicializa los contenedores.
- `RefreshContainers()`: calcula `count = Min(datas.Length, containers.Length)` pero itera `i < datas.Length` indexando `containers[i]` → **posible `IndexOutOfRangeException`** si hay más datos que contenedores (bug confirmado en JUEGO/12).
- `BuyUpgrade(data)` valida dinero y nivel, compra y guarda.

## ⚡ PerkData y PerkService

**Archivos:** `_GameEncava/Economy/PerkData.cs`, `_GameEncava/Economy/PerkService.cs`  
**Assets:** `_GameEncava/Economy/Perk - *.asset` (7 archivos)

### PerkData — campos exactos

| Campo | Uso |
|-------|-----|
| `id` | identificador |
| `displayName` | nombre mostrado |
| `description` | descripción |
| `stat` | `StatType` afectado |
| `multiplier` | multiplicador aplicado |

### Tabla de los 7 assets reales

| Asset | id | displayName | Stat | multiplier |
|-------|-----|-------------|------|------------|
| `Perk - AccelBoost.asset` | `accelerationBoost` | "Salsa Criminal" | Acceleration (1) | ×1.3 |
| `Perk - BrakeBoost.asset` | `brakeBoost` | "Frenazo" | BrakeForce (2) | ×1.2 |
| `Perk - CapacityBoost.asset` | `capacityBoost` | "Hora pico" | Capacity (6) | ×1.5 |
| `Perk - FareBoost.asset` | `fareBoost` | "Mas Pasajeros" | FareMultiplier (7) | ×1.25 |
| `Perk - HandlingBoost.asset` | `handlingBoost` | "Manejalo" | Handling (3) | ×1.2 |
| `Perk - SpeedBoost.asset` | `speed_boost` | "Merengue Malandro" | BoostSpeed (4) | ×1.2 |
| `Perk - TimeBonus.asset` | `timeBonus` | "Mas tiempo" | TimeBonus (8) | ×1.2 |

### PerkService — comportamiento real

- `perkPool` de escena referencia **6** assets (AcceleBoost, BrakeBoost, CapacityBoost, FareBoost, SpeedBoost, TimeBonus). `HandlingBoost` existe como asset pero **no está cableado** en escena.
- `deliveriesPerPerk = 2` en escena (default del script: 3). Tras X entregas se ofrece selección de perk.
- `bus` cableado en escena.
- `maxPerksAlready = 3` es **privado y es el tamaño de la oferta (3 perks a elegir), NO el tope total de perks activos**. No hay límite de perks activos acumulados.
- `SelectPerk(perk)`: hace `bus.Stats.Set(perk, perk.stat, perk.multiplier)` y publica `PerkApplied(perk)`.
- `ResetRunPerks()` reinicia los perks de la run al empezar una nueva.

## 🎯 PerkSeleccionScreen y PerkButton

**Archivo:** `_GameEncava/UI/PerkSelectionScreen.cs` (clase `PerkSeleccionScreen`, con clase anidada `PerkButton`)

- Flujo: `GameFlow` abre la pantalla → `RequestPerkSelection` → `PerkService` elige hasta 3 perks no activos → pantalla muestra `PerkButton` por cada opción.
- El botón de confirmar se habilita solo cuando hay una selección.
- `RequestResume` cierra la selección y vuelve al juego.
- **Bugs confirmados:**
  - `Setup(null)` retorna temprano y deja los botones con datos obsoletos (no se limpian).
  - `OnPerkSelected(index)` indexa `currentChoices.Length` sin guarda de null (posible out-of-range si `currentChoices` es nulo tras descarga).
- La selección aplica el perk mediante `PerkService` y publica `PerkApplied`.

## 🔗 Flujo de economía en la run

1. Partida con `Wallet.startingMoney = 500`.
2. Entregas generan dinero (`FareCalculator`), tiempo bonus (`FareBoard.baseBonusTime`) y reputación.
3. Al cumplir `deliveriesPerPerk` (2 en escena) se abre `PerkSeleccionScreen`; elegir un perk aplica su multiplicador a `BusStats`.
4. Se puede entrar a `ShopScreen` para comprar mejoras con dinero; cada mejora sube un stat de `BusStats`.
5. Al terminar, `SaveController` guarda `game.wallet` y `game.upgrades`.

## ⚠️ Problemas conocidos

| ID | Problema |
|----|----------|
| — | `ShopScreen.RefreshContainers` bucle fuera de rango (`i < datas.Length` sobre `containers[i]`) |
| — | `PerkSeleccionScreen.Setup(null)` deja botones obsoletos |
| — | `PerkSeleccionScreen.OnPerkSelected` sin null guard en `currentChoices` |
| — | `HandlingBoost` perk no cableado en `perkPool` de escena |
| — | `deliveriesPerPerk` escena (2) distinto al default del script (3) |
| B-25 | archivo `MainManuScreen.cs` vs clase `MainMenuScreen` (afecta menú/tienda) |

---

*Véase `JUEGO/09-MODULO-GUARDADO.md` para `game.wallet`/`game.upgrades`, `JUEGO/03-MODULO-FLUJO.md` para el flujo de tiendas y perks, `JUEGO/12-PENDIENTES-BUGS.md`.*
