---
creado: 22/07/2026
modificado: 01/12/2026
alias:
tags:
  - "#gamedev"
  - "#ideas_Videojuegos"
tipo: Avance
base:
  - "[[A-GameDev]]"
titulo:
proyecto: SuperBusRacing
area: Sistemas
estado: En progreso
prioridad: 1
dificultad: Media
version: 1.0.0
---

He revisado tu proyecto: el flujo real está en `Assets/Scenes/Mapa_Valencia.unity` (`GameManager` tiene `GameFlow`, `RunTimer` y `RunResetter`), la UI usa `UIScreen` + `ScreenManager` apilando pantallas, y ya existen eventos que nos sirven: `FareDelivered` (pasajeros + reward), `BusArrivedAtStop` (paradas), `GameStateChanged` y `ScoreChanged` (que ya consume `ScoreWidget`).

Abajo tienes la guía completa para que lo escribas tú. **No he tocado ningún archivo.**

---

# Resumen de lo que vas a crear

| Archivo | Dónde | Para qué |
|---|---|---|
| `IRunObjective.cs` | `Assets/_GameEncava/Scoring/` | Interfaz extensible + objetivo genérico de umbral + `RunStats` |
| `RunScore.cs` | `Assets/_GameEncava/Scoring/` | Observa entregas/paradas/tiempo, calcula el score y cierra la run una sola vez |
| `LeaderboardService.cs` | `Assets/_GameEncava/Scoring/` | Persistencia en `PlayerPrefs`, top N ordenado |
| `LeaderboardScreen.cs` | `Assets/_GameEncava/UI/` | Pantalla nueva de ranking |
| `MainManuScreen.cs` (editar) | `Assets/_GameEncava/UI/` | Botón para abrir el ranking |
| `GameOverScreen.cs` (reemplazar) | `Assets/_GameEncava/UI/` | Puntaje final + desglose |

**Decisión importante:** `dineroFinal` = dinero **ganado en esa run**, no `Wallet.Money`. El wallet es persistente y se gasta en la tienda, así que usarlo distorsionaría la puntuación. Lo sacamos sumando `FareDelivered.Reward` con el mismo redondeo que usa `Wallet` (`Mathf.RoundToInt`).

---

# PASO 1 — Tipos e interfaz de objetivos

Crea la carpeta `Assets/_GameEncava/Scoring/` y dentro el archivo **`IRunObjective.cs`**:

```csharp
using System;
using UnityEngine;

/// <summary>
/// Estadisticas limpias de una partida. No incluye dinero persistente
/// ni mejoras compradas: solo lo que ocurrio dentro de esta run.
/// </summary>
public readonly struct RunStats
{
    public readonly float SurvivedSeconds;
    public readonly int Deliveries;
    public readonly int PassengersDelivered;
    public readonly int StopsVisited;
    public readonly int MoneyEarned;

    public RunStats(float survivedSeconds, int deliveries, int passengersDelivered,
                    int stopsVisited, int moneyEarned)
    {
        SurvivedSeconds = survivedSeconds;
        Deliveries = deliveries;
        PassengersDelivered = passengersDelivered;
        StopsVisited = stopsVisited;
        MoneyEarned = moneyEarned;
    }
}

/// <summary>
/// Contrato extensible para objetivos. Cualquier objetivo nuevo solo
/// necesita leerse de RunStats: no depende de escenas ni de UI.
/// </summary>
public interface IRunObjective
{
    string Id { get; }
    string DisplayName { get; }
    float Target { get; }
    float Progress { get; }
    bool IsCompleted { get; }
    int BonusScore { get; }

    void Reset();
    void Evaluate(RunStats stats);
}

/// <summary>Resultado inmutable que se muestra en el GameOver.</summary>
public readonly struct RunObjectiveResult
{
    public readonly string DisplayName;
    public readonly float Progress;
    public readonly float Target;
    public readonly bool Completed;
    public readonly int BonusScore;

    public RunObjectiveResult(IRunObjective objective)
    {
        DisplayName = objective.DisplayName;
        Progress = objective.Progress;
        Target = objective.Target;
        Completed = objective.IsCompleted;
        BonusScore = objective.BonusScore;
    }

    public string ProgressText => $"{Mathf.Min(Progress, Target):#0}/{Target:#0}";
}

/// <summary>
/// Objetivo generico "llega a X". Sirve para los 4 objetivos base
/// y tambien para los objetivos que anadas desde el Inspector.
/// </summary>
public class ThresholdObjective : IRunObjective
{
    public enum Metric
    {
        SurvivedSeconds,
        Deliveries,
        PassengersDelivered,
        StopsVisited,
        MoneyEarned
    }

    readonly Metric metric;

    public string Id { get; }
    public string DisplayName { get; }
    public float Target { get; }
    public int BonusScore { get; }
    public float Progress { get; private set; }
    public bool IsCompleted { get; private set; }

    public ThresholdObjective(string id, string displayName, Metric metric,
                              float target, int bonusScore)
    {
        Id = string.IsNullOrWhiteSpace(id) ? displayName : id;
        DisplayName = displayName;
        this.metric = metric;
        Target = Mathf.Max(1f, target);   // evita que se complete solo con target = 0
        BonusScore = Mathf.Max(0, bonusScore);
        Reset();
    }

    public void Reset()
    {
        Progress = 0f;
        IsCompleted = false;
    }

    public void Evaluate(RunStats stats)
    {
        Progress = metric switch
        {
            Metric.SurvivedSeconds     => stats.SurvivedSeconds,
            Metric.Deliveries          => stats.Deliveries,
            Metric.PassengersDelivered => stats.PassengersDelivered,
            Metric.StopsVisited        => stats.StopsVisited,
            Metric.MoneyEarned         => stats.MoneyEarned,
            _ => 0f
        };

        IsCompleted = Progress >= Target;
    }
}

/// <summary>Configurable desde el Inspector dentro de RunScore.</summary>
[Serializable]
public class ObjectiveConfig
{
    public string id = "custom";
    public string displayName = "Objetivo personalizado";
    public ThresholdObjective.Metric metric = ThresholdObjective.Metric.Deliveries;
    public float target = 10f;
    public int bonusScore = 100;

    public ThresholdObjective Create() =>
        new ThresholdObjective(id, displayName, metric, target, bonusScore);
}
```

**Qué hace:** separa "datos de la run" de "objetivos". Los objetivos son funciones puras sobre `RunStats`, así que puedes añadir otros sin tocar `RunScore`.

---

# PASO 2 — RunScore (el servicios central)

Crea **`RunScore.cs`** en la misma carpeta:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Framework.Core;
using UnityEngine;

/// <summary>Se publica una sola vez por run, al cerrarla.</summary>
public readonly struct RunFinished
{
    public readonly RunResult Result;
    public RunFinished(RunResult result) => Result = result;
}

/// <summary>Resultado final con desglose. Se guarda tal cual en el leaderboard.</summary>
public class RunResult
{
    public readonly string EntryId;
    public readonly int FinalScore;
    public readonly int PassengerPoints;
    public readonly int MoneyPoints;
    public readonly int EfficiencyPoints;
    public readonly int ObjectiveBonus;
    public readonly RunStats Stats;
    public readonly IReadOnlyList<RunObjectiveResult> Objectives;
    public readonly int CompletedObjectives;

    public RunResult(string entryId, int finalScore, int passengerPoints, int moneyPoints,
                     int efficiencyPoints, int objectiveBonus, RunStats stats,
                     IReadOnlyList<RunObjectiveResult> objectives)
    {
        EntryId = entryId;
        FinalScore = finalScore;
        PassengerPoints = passengerPoints;
        MoneyPoints = moneyPoints;
        EfficiencyPoints = efficiencyPoints;
        ObjectiveBonus = objectiveBonus;
        Stats = stats;
        Objectives = objectives;
        CompletedObjectives = objectives.Count(o => o.Completed);
    }

    public string GetBreakdownText() =>
        $"Pasajeros entregados: {Stats.PassengersDelivered} x 100 = {PassengerPoints:N0}\n" +
        $"Dinero de la run: ${Stats.MoneyEarned:N0} x 0,5 = {MoneyPoints:N0}\n" +
        $"Eficiencia: ${Stats.MoneyEarned:N0} / {Mathf.Max(Stats.PassengersDelivered, 1)} x 25 = {EfficiencyPoints:N0}\n" +
        $"Objetivos ({CompletedObjectives}/{Objectives.Count}) = +{ObjectiveBonus:N0}\n" +
        $"TOTAL = {FinalScore:N0}";

    public string GetObjectivesText()
    {
        var sb = new StringBuilder();
        foreach (var o in Objectives)
            sb.AppendLine($"{(o.Completed ? "OK " : "PENDIENTE ")} {o.DisplayName} {o.ProgressText} (+{o.BonusScore})");
        return sb.ToString();
    }
}

public class RunScore : MonoBehaviour
{
    public static RunScore Instance { get; private set; }

    [Header("Objetivos base")]
    [SerializeField] float survivedTargetSeconds = 120f;
    [SerializeField] int survivedBonus = 250;
    [SerializeField] int passengersTarget = 12;
    [SerializeField] int passengersBonus = 300;
    [SerializeField] int stopsTarget = 5;
    [SerializeField] int stopsBonus = 200;
    [SerializeField] int moneyTarget = 200;
    [SerializeField] int moneyBonus = 400;

    [Header("Objetivos personalizados (Inspector)")]
    [SerializeField] List<ObjectiveConfig> customObjectives = new();

    readonly List<IRunObjective> objectives = new();
    readonly HashSet<int> visitedStops = new();

    float survivedSeconds;
    int deliveries;
    int passengersDelivered;
    int moneyEarned;
    int lastPublishedScore = -1;
    bool runActive;
    bool runClosed;

    public RunResult LastResult { get; private set; }
    public RunStats Stats => new RunStats(survivedSeconds, deliveries, passengersDelivered,
                                          visitedStops.Count, moneyEarned);
    public IReadOnlyList<IRunObjective> Objectives => objectives;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;

        objectives.Clear();
        objectives.Add(new ThresholdObjective("survived", "Tiempo sobrevivido",
            ThresholdObjective.Metric.SurvivedSeconds, survivedTargetSeconds, survivedBonus));
        objectives.Add(new ThresholdObjective("passengers", "Pasajeros entregados",
            ThresholdObjective.Metric.PassengersDelivered, passengersTarget, passengersBonus));
        objectives.Add(new ThresholdObjective("stops", "Paradas visitadas",
            ThresholdObjective.Metric.StopsVisited, stopsTarget, stopsBonus));
        objectives.Add(new ThresholdObjective("money", "Dinero obtenido",
            ThresholdObjective.Metric.MoneyEarned, moneyTarget, moneyBonus));

        if (customObjectives != null)
            foreach (var config in customObjectives)
                if (config != null) objectives.Add(config.Create());

        EvaluateObjectives();
    }

    void OnEnable()
    {
        EventBus.Subscribe<GameStateChanged>(OnStateChanged);
        EventBus.Subscribe<FareDelivered>(OnDelivered);
        EventBus.Subscribe<BusArrivedAtStop>(OnArrived);
    }

    void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);
        EventBus.Unsubscribe<FareDelivered>(OnDelivered);
        EventBus.Unsubscribe<BusArrivedAtStop>(OnArrived);
    }

    void OnStateChanged(GameStateChanged e)
    {
        // Misma regla que RunResetter: Menu / Shop / GameOver => run nueva.
        // Pausa y seleccion de perks NO reinician nada.
        if (e.Current == GameState.Playing &&
            e.Previous != GameState.Paused &&
            e.Previous != GameState.PerkSelection)
        {
            BeginRun();
        }
        else if (e.Current == GameState.GameOver)
        {
            TryFinishRun();
        }
    }

    void Update()
    {
        if (!runActive || runClosed) return;

        // GameFlow pone timeScale = 0 en Pausa/Perks/GameOver,
        // asi que deltaTime ya no acumula tiempo en esos estados.
        survivedSeconds += Time.deltaTime;
        EvaluateObjectives();
        PublishScore();
    }

    void OnDelivered(FareDelivered e)
    {
        if (!runActive || runClosed) return;

        deliveries++;
        passengersDelivered += Mathf.Max(0, e.Passengers);
        moneyEarned += Mathf.Max(0, Mathf.RoundToInt(e.Reward)); // igual que Wallet
        EvaluateObjectives();
        PublishScore();
    }

    void OnArrived(BusArrivedAtStop e)
    {
        if (!runActive || runClosed) return;

        visitedStops.Add(e.StopIndex); // paradas UNICAS visitadas
        EvaluateObjectives();
        PublishScore();
    }

    /// <summary>Forma de añadir objetivos desde codigo sin tocar esta clase.</summary>
    public void AddObjective(IRunObjective objective)
    {
        if (objective == null) return;
        objectives.Add(objective);
        objective.Evaluate(Stats);
    }

    void BeginRun()
    {
        survivedSeconds = 0f;
        deliveries = 0;
        passengersDelivered = 0;
        moneyEarned = 0;
        visitedStops.Clear();
        runActive = true;
        runClosed = false;
        LastResult = null;

        foreach (var objective in objectives) objective.Reset();
        EvaluateObjectives();
        PublishScore();
    }

    /// <summary>
    /// Cierra la run como maximo una vez. Lo llaman tanto el evento
    /// GameStateChanged como el GameOverScreen: el flag evita duplicados.
    /// </summary>
    public RunResult TryFinishRun()
    {
        if (runClosed) return LastResult;
        if (!runActive) return null;

        runClosed = true;
        runActive = false;
        EvaluateObjectives();

        var results = objectives.Select(o => new RunObjectiveResult(o)).ToList();
        int bonus = results.Where(r => r.Completed).Sum(r => r.BonusScore);

        float baseScore = passengersDelivered * 100f
                        + moneyEarned * 0.5f
                        + (moneyEarned / (float)Mathf.Max(passengersDelivered, 1)) * 25f;

        LastResult = new RunResult(
            Guid.NewGuid().ToString("N"),           // id para saber el puesto luego
            Mathf.RoundToInt(baseScore + bonus),    // <- unico redondeo, aqui
            Mathf.RoundToInt(passengersDelivered * 100f),
            Mathf.RoundToInt(moneyEarned * 0.5f),
            Mathf.RoundToInt(moneyEarned / (float)Mathf.Max(passengersDelivered, 1) * 25f),
            bonus,
            Stats,
            results);

        // Reutilizamos el evento que ya consume Framework.UI.ScoreWidget.
        EventBus.Publish(new ScoreChanged(LastResult.FinalScore));
        EventBus.Publish(new RunFinished(LastResult));
        return LastResult;
    }

    void EvaluateObjectives()
    {
        RunStats s = Stats;
        foreach (var objective in objectives) objective.Evaluate(s);
    }

    void PublishScore()
    {
        int bonus = objectives.Where(o => o.IsCompleted).Sum(o => o.BonusScore);
        int current = Mathf.RoundToInt(
            passengersDelivered * 100f
          + moneyEarned * 0.5f
          + moneyEarned / (float)Mathf.Max(passengersDelivered, 1) * 25f
          + bonus);

        if (current == lastPublishedScore) return;
        lastPublishedScore = current;
        EventBus.Publish(new ScoreChanged(current));
    }
}
```

**Puntos clave quedebés entender:**

1. `BeginRun()` se dispara con `Playing` y `Previous != Paused/PerkSelection`. Eso cubre **Menu, Shop y GameOver** sin tocar esos scripts.
2. `TryFinishRun()` es **idempotente**: si el evento y la pantalla GameOver lo llaman los dos, solo la primera llamada calcula y publica. Por eso no se registra dos veces.
3. El redondeo se hace **una sola vez** al final (`Mathf.RoundToInt(baseScore + bonus)`). Las cifras del desglose se redondean solo para mostrar; pueden diferir 1 punto del total, es normal.
4. Publicamos `ScoreChanged`, así que tu `ScoreWidget` actual funciona sin cambios.

**Comprobación rápida de la fórmula:** 10 pasajeros, $200 ganados, +300 de bonus → `1000 + 100 + 500 + 300 = 1900`.

---

# PASO 3 — Leaderboard persistente

Crea **`LeaderboardService.cs`** en `Assets/_GameEncava/Scoring/`:

```csharp
using System;
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

[Serializable]
public class LeaderboardEntry
{
    public string id;
    public string date;              // ISO 8601: DateTime.Now.ToString("O")
    public int score;
    public int passengersDelivered;
    public int deliveries;
    public int stopsVisited;
    public int moneyEarned;
    public float survivedSeconds;
    public int objectivesCompleted;
}

[Serializable]
class LeaderboardData
{
    public List<LeaderboardEntry> entries = new();
}

public class LeaderboardService : MonoBehaviour
{
    public static LeaderboardService Instance { get; private set; }

    [SerializeField] string prefsKey = "SuperBusRacing_Leaderboard_v1";
    [SerializeField, Range(1, 50)] int maxEntries = 10;

    readonly List<LeaderboardEntry> entries = new();
    public IReadOnlyList<LeaderboardEntry> Entries => entries;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    void OnEnable()  => EventBus.Subscribe<RunFinished>(OnRunFinished);
    void OnDisable() => EventBus.Unsubscribe<RunFinished>(OnRunFinished);

    void OnRunFinished(RunFinished e)
    {
        RunResult r = e.Result;
        if (r == null) return;

        Submit(new LeaderboardEntry
        {
            id = r.EntryId,
            date = DateTime.Now.ToString("O"),
            score = r.FinalScore,
            passengersDelivered = r.Stats.PassengersDelivered,
            deliveries = r.Stats.Deliveries,
            stopsVisited = r.Stats.StopsVisited,
            moneyEarned = r.Stats.MoneyEarned,
            survivedSeconds = r.Stats.SurvivedSeconds,
            objectivesCompleted = r.CompletedObjectives
        });
    }

    /// <summary>Anyade, ordena, recorta al top N y guarda. Devuelve el puesto (1-based) o -1.</summary>
    public int Submit(LeaderboardEntry entry)
    {
        if (entry == null) return -1;
        if (string.IsNullOrWhiteSpace(entry.id)) entry.id = Guid.NewGuid().ToString("N");
        if (string.IsNullOrWhiteSpace(entry.date)) entry.date = DateTime.Now.ToString("O");

        entries.Add(entry);
        entries.Sort(SortEntries);
        while (entries.Count > maxEntries) entries.RemoveAt(entries.Count - 1);
        Save();

        int index = entries.IndexOf(entry);
        return index >= 0 ? index + 1 : -1;
    }

    public int GetRank(string entryId)
    {
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].id == entryId) return i + 1;
        return -1;
    }

    public void Clear()
    {
        entries.Clear();
        PlayerPrefs.DeleteKey(prefsKey);
        PlayerPrefs.Save();
    }

    static int SortEntries(LeaderboardEntry a, LeaderboardEntry b)
    {
        int byScore = b.score.CompareTo(a.score);          // descendente
        return byScore != 0 ? byScore : string.CompareOrdinal(b.date, a.date); // desempate: mas reciente
    }

    void Load()
    {
        if (!PlayerPrefs.HasKey(prefsKey)) return;

        var data = JsonUtility.FromJson<LeaderboardData>(PlayerPrefs.GetString(prefsKey));
        entries.Clear();
        if (data != null && data.entries != null) entries.AddRange(data.entries);

        entries.Sort(SortEntries);
        while (entries.Count > maxEntries) entries.RemoveAt(entries.Count - 1);
    }

    void Save()
    {
        PlayerPrefs.SetString(prefsKey, JsonUtility.ToJson(new LeaderboardData { entries = entries }));
        PlayerPrefs.Save();
    }

    [ContextMenu("Leaderboard: volcar entradas por Console")]
    void DebugLog()
    {
        Debug.Log($"Leaderboard ({entries.Count}):\n" +
                  string.Join("\n", entries.ConvertAll(e => $"{e.score} - {e.date}")));
    }

    [ContextMenu("Leaderboard: borrar")]
    void DebugClear() => Clear();
}
```

**Qué hace:** se suscribe a `RunFinished` (no lo llama nadie más), guarda la entrada con score + fecha + estadísticas, ordena descendente y recorta a `maxEntries`. Todo en `PlayerPrefs` con la clave `SuperBusRacing_Leaderboard_v1`.

---

# PASO 4 — Pantalla de ranking

Crea **`LeaderboardScreen.cs`** en `Assets/_GameEncava/UI/`:

```csharp
using System;
using System.Text;
using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LeaderboardScreen : UIScreen
{
    [SerializeField] TMP_Text rowsLabel;
    [SerializeField] TMP_Text emptyLabel;
    [SerializeField] Button backButton;
    [SerializeField] ScreenManager screens;

    protected override void Awake()
    {
        base.Awake(); // imprescindible: configura el CanvasGroup
        if (screens == null) screens = GetComponentInParent<ScreenManager>();
        if (backButton != null) backButton.onClick.AddListener(OnBack);
    }

    protected override void OnShown()
    {
        base.OnShown();
        Refresh();
    }

    public void Refresh()
    {
        var svc = LeaderboardService.Instance;
        var list = svc != null ? svc.Entries : null;
        bool empty = list == null || list.Count == 0;

        if (emptyLabel != null) emptyLabel.gameObject.SetActive(empty);
        if (rowsLabel == null) return;
        if (empty) { rowsLabel.text = string.Empty; return; }

        var sb = new StringBuilder();
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            sb.AppendLine($"{i + 1}.  {e.score:N0} pts   {FormatDate(e.date)}");
            sb.AppendLine($"     {e.passengersDelivered} pasajeros · {e.deliveries} entregas · " +
                          $"{e.stopsVisited} paradas · ${e.moneyEarned:N0} · {e.survivedSeconds:0}s · " +
                          $"{e.objectivesCompleted} objetivos");
        }
        rowsLabel.text = sb.ToString();
    }

    static string FormatDate(string iso) =>
        DateTime.TryParse(iso, out var dt) ? dt.ToString("dd/MM HH:mm") : iso;

    void OnBack()
    {
        if (screens != null) screens.Pop();
    }
}
```

**Qué hace:** aprovecha `OnShown()` para repintar cada vez que se abre, y `ScreenManager.Pop()` para volver a la pantalla anterior (Menú o GameOver, según desde dónde se abrió).

---

# PASO 5 — Conectar Menú y GameOver

## 5.1 `MainManuScreen.cs` (añade esto)

Abre el archivo y añade los campos y el listener:

```csharp
    // --- NUEVO: acceso al leaderboard ---
    [SerializeField] Button leaderboardButton;
    [SerializeField] ScreenManager screens;
    [SerializeField] LeaderboardScreen leaderboardScreen;
```

Dentro de `Awake()`, después de los listeners existentes:

```csharp
        if (screens == null) screens = GetComponentInParent<ScreenManager>();
        if (leaderboardButton != null) leaderboardButton.onClick.AddListener(OpenLeaderboard);
```

Y añade el método:

```csharp
    void OpenLeaderboard()
    {
        if (screens == null || leaderboardScreen == null) return;
        screens.Push(leaderboardScreen); // el Back del ranking hace Pop() y vuelve aqui
    }
```

> Ojo: no cablees el `OnClick` también desde el Inspector, porque se abriría dos veces. El listener ya lo pone el código.

## 5.2 `GameOverScreen.cs` (reemplaza todo el contenido)

```csharp
using Framework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameOverScreen : UIScreen
{
    [SerializeField] TMP_Text scoreLabel;
    [SerializeField] TMP_Text breakdownLabel;
    [SerializeField] TMP_Text objectivesLabel;
    [SerializeField] TMP_Text recordLabel;

    [SerializeField] Button leaderboardButton; // opcional
    [SerializeField] ScreenManager screens;
    [SerializeField] LeaderboardScreen leaderboardScreen;

    protected override void Awake()
    {
        base.Awake();
        if (screens == null) screens = GetComponentInParent<ScreenManager>();
        if (leaderboardButton != null) leaderboardButton.onClick.AddListener(OpenLeaderboard);
    }

    protected override void OnShown()
    {
        base.OnShown();
        Refresh();
    }

    void Refresh()
    {
        // Si UIFlowController mostro esta pantalla antes de que RunScore
        // procesara el evento, lo cerramos aqui. El flag evita duplicados.
        RunResult result = RunScore.Instance != null ? RunScore.Instance.TryFinishRun() : null;

        if (result == null)
        {
            if (scoreLabel != null) scoreLabel.text = "Sin datos de partida";
            if (breakdownLabel != null) breakdownLabel.text = "";
            if (objectivesLabel != null) objectivesLabel.text = "";
            if (recordLabel != null) recordLabel.text = "";
            return;
        }

        if (scoreLabel != null)      scoreLabel.text = $"PUNTUACIÓN FINAL: {result.FinalScore:N0}";
        if (breakdownLabel != null)  breakdownLabel.text = result.GetBreakdownText();
        if (objectivesLabel != null) objectivesLabel.text = result.GetObjectivesText();

        if (recordLabel != null)
        {
            var svc = LeaderboardService.Instance;
            int rank = svc != null ? svc.GetRank(result.EntryId) : -1;
            recordLabel.text = svc == null ? "" :
                rank > 0 ? $"Puesto #{rank} · Top {svc.Entries.Count}" : "No entró en el Top";
        }
    }

    void OpenLeaderboard()
    {
        if (screens == null || leaderboardScreen == null) return;
        screens.Push(leaderboardScreen); // Pop() vuelve al GameOver
    }
}
```

---

# PASO 6 — Integración en el Editor (clic por clic)

Abre Unity y espera a que compile. Si hay errores, revisa los `using` de los pasos 1–5.

**6.1. Abre la escena** `Assets/Scenes/Mapa_Valencia.unity`. Es la que tiene `GameFlow`, `RunTimer` y `RunResetter` en el GameObject `GameManager`. (`UpgradeScene` no tiene `GameFlow`; más abajo te digo cómo tratarla.)

**6.2. Añade RunScore**
1. Selecciona `GameManager` en la Jerarquía.
2. `Add Component` → `RunScore`.
3. Configura en el Inspector:
   - `Survived Target Seconds: 120`, `Survived Bonus: 250`
   - `Passengers Target: 12`, `Passengers Bonus: 300`
   - `Stops Target: 5`, `Stops Bonus: 200`
   - `Money Target: 200`, `Money Bonus: 400`
   - `Custom Objectives: Size 0` (lo ampliarás cuando quieras).

**6.3. Crea el servicio de leaderboard**
1. `GameObject → Create Empty`, nómbralo `LeaderboardService` (en la raíz).
2. `Add Component` → `LeaderboardService`.
3. Deja `Prefs Key = SuperBusRacing_Leaderboard_v1` y `Max Entries = 10`.
4. Lo ponemos en un GameObject propio porque usa `DontDestroyOnLoad`; si lo pusieras en `GameManager`, arrastrarías también todo el flujo entre escenas.

**6.4. Crea la pantalla `LeaderboardScreen`**
1. En el Canvas (el objeto que ya tiene `UIFlowController` y `ScreenManager`), clic derecho → `UI → Empty Child` y llámalo `LeaderboardScreen`.
2. `Add Component`:
   - `Image` como fondo (opcional, pero ayuda a que tape el menú).
   - `LeaderboardScreen`. Al añadirlo, Unity pondrá solo el `CanvasGroup` que exige `UIScreen`.
3. En el `RectTransform`, aplica el preset de **estiramiento completo** (mantén `Alt+Shift` y haz clic en la esquina inferior derecha de los anchors) para que ocupe toda la pantalla.
4. Crea hijos:
   - `RowsLabel` → `TextMeshPro - Text` (ancho grande, `Wrap` activado, `Enable Auto-Sizing` opcional).
   - `EmptyLabel` → TMP con texto `Sin partidas todavía`.
   - `BackButton` → `Button` con un TMP hijo que diga `Volver`.
5. En el Inspector de `LeaderboardScreen`, arrastra:
   - `Rows Label` ← `RowsLabel`
   - `Empty Label` ← `EmptyLabel`
   - `Back Button` ← `BackButton`
   - `Screens` ← el Canvas (objeto con `ScreenManager`)
   - `First Selected` (de la cabecera `UIScreen`) ← `BackButton` (para mando/teclado).
6. Deja el GameObject **activo** en la escena. `ScreenManager.Awake()` ya se encarga de ocultarlo con `CanvasGroup`.

**6.5. Registra la pantalla en ScreenManager (imprescindible)**
1. Selecciona el Canvas con `ScreenManager`.
2. En la lista `Screens`, pulsa **+**.
3. Arrastra el objeto `LeaderboardScreen` al hueco nuevo.

> Si te sale en consola `ScreenManager: no hay una pantalla registrada de tipo LeaderboardScreen`, te falta este paso.

**6.6. Botón en el Menú principal**
1. Dentro de `MainMenuScreen`, crea un `Button` y llámalo `Button Leaderboard`.
2. En el Inspector de `MainMenuScreen`, arrastra:
   - `Leaderboard Button` ← ese botón
   - `Screens` ← el Canvas con `ScreenManager`
   - `Leaderboard Screen` ← `LeaderboardScreen`
3. No añadas `OnClick()` desde el Inspector.

**6.7. Desglose en GameOver**
1. Dentro de `GameOverScreen`, crea cuatro `TextMeshPro - Text`:
   - `ScoreLabel` (grande)
   - `BreakdownLabel` (multilínea, bien alto)
   - `ObjectivesLabel` (multilínea)
   - `RecordLabel`
2. Opcional: crea `Button Leaderboard` dentro de `GameOverScreen`.
3. Arrastra cada uno a su campo en el Inspector de `GameOverScreen`, junto con `Screens` y `Leaderboard Screen` si añadiste el botón.

**6.8. HUD en vivo (opcional)**
Si quieres ver los puntos mientras juegas, añade un `ScoreWidget` al `HUD` y asígnale un TMP Text en su campo `label`. Ya escucha `ScoreChanged`, así que no necesita más cableado.

**6.9. Guarda la escena** (`Ctrl+S`).

---

# PASO 7 — Cómo probarlo

1. **Play.** En el Menú pulsa *Leaderboard*: debe aparecer `Sin partidas todavía`. Pulsa *Volver*.
2. Empieza una partida, frena en paradas y entrega pasajeros. Si puiste el `ScoreWidget`, verás subir los puntos.
3. Deja que acabe el temporizador → `GameOver`. Debes ver:
   - `PUNTUACIÓN FINAL: ...`
   - el desglose con las 4 líneas de la fórmula
   - los objetivos con `OK` / `PENDIENTE`
   - `Puesto #N · Top M`
4. Vuelve al Menú → *Leaderboard*: aparece la entrada con fecha, score y estadísticas.
5. Repite varias partidas con puntuaciones distintas: verás que solo quedan las 10 mejores, ordenadas de mayor a menor; en empate gana la más reciente.
6. En el Inspector de `LeaderboardService`, haz clic derecho sobre el componente:
   - `Leaderboard: volcar entradas por Console`
   - `Leaderboard: borrar`
7. Si quieres inspeccionar la persistencia: `PlayerPrefs → clave SuperBusRacing_Leaderboard_v1`.

**Prueba de "una sola vez":** al entrar en GameOver se llama a `TryFinishRun()` desde el evento **y** desde `GameOverScreen.OnShown()`. Solo debe aparecer **una** entrada por partida. Eso lo garantiza el flag `runClosed`.

---

# PASO 8 — Ampliaciones que ya tienes preparadas

- **Objetivo desde el Inspector:** en `RunScore → Custom Objectives`, pulsa `+` y elige `Metric` (por ejemplo `Deliveries`), `Target` y `Bonus Score`. Se crea un `ThresholdObjective` automáticamente.
- **Objetivo desde código:** crea una clase que implemente `IRunObjective` y en el `Start()` de algún script llama:
  ```csharp
  RunScore.Instance?.AddObjective(new MiObjetivoPersonalizado());
  ```
  No tienes que modificar `RunScore` para nada más.
- **Borrar el ranking junto al progreso:** en `MainMenuScreen.OnConfirmationDelete()` añade `LeaderboardService.Instance?.Clear();`.
- **Cambiar el límite:** el campo `Max Entries` de `LeaderboardService` (1–50).
- **Si usas `UpgradeScene`:** el `GameFlow` solo existe en `Mapa_Valencia`. El ranking es global (PlayerPrefs), pero si pones un botón en la escena de la tienda tienes que repetir los pasos 6.5 y 6.6 en el Canvas de esa escena y arrastrar la referencia a `LeaderboardScreen` local.

---

¿Quieres que te deje esta misma guía guardada como `Docs/Guía - Leaderboard local y puntuación de run.md`, o prefieres que pase a crear los scripts directamente en el proyecto?



Voy a explicarte cómo validar cada punto con **pruebas observables en el Editor**, no solo "mirar el código". Te doy primero una pequeña herramienta de depuración opcional (para forzar casos raros como "0 pasajeros") y luego el procedimiento de las 4 validaciones con **resultado esperado** y **qué hacer si falla**.

---

# Preparación: herramienta de depuración (opcional pero muy útil)

Crea un script temporal **`ScoringValidationDebug.cs`** en `Assets/_GameEncava/Scoring/`, añádelo a un GameObject vacío de la escena y **bórralo cuando termines**:

```csharp
using System.Linq;
using Framework.Core;
using UnityEngine;

/// <summary>SOLO PARA PRUEBAS. Sirve para forzar eventos y volcar estado por Console.</summary>
public class ScoringValidationDebug : MonoBehaviour
{
    [Header("Datos simulados")]
    [SerializeField] int passengers = 0;
    [SerializeField] float reward = 100f;

    [ContextMenu("TEST 0: volcar estado")]
    public void DumpState()
    {
        var s = RunScore.Instance;
        var lb = LeaderboardService.Instance;
        if (s == null || lb == null)
        {
            Debug.LogError("[TEST] Falta RunScore o LeaderboardService en la escena");
            return;
        }

        Debug.Log($"[TEST] LastResult: {(s.LastResult == null ? "null" : s.LastResult.FinalScore.ToString())} | " +
                  $"Stats: {s.Stats.PassengersDelivered} pasajeros, ${s.Stats.MoneyEarned}, " +
                  $"{s.Stats.StopsVisited} paradas, {s.Stats.Deliveries} entregas, {s.Stats.SurvivedSeconds:0.0}s | " +
                  $"Entradas leaderboard: {lb.Entries.Count}");
    }

    [ContextMenu("TEST 1: simular entrega")]
    public void SimularEntrega()
    {
        EventBus.Publish(new FareDelivered(1, 2, passengers, reward, 0f, 1f));
        DumpState();
    }

    [ContextMenu("TEST 1: forzar GameOver")]
    public void ForzarGameOver()
    {
        var flow = FindFirstObjectByType<GameFlow>();
        if (flow == null) { Debug.LogError("[TEST] No hay GameFlow"); return; }
        flow.RequestGameOver(); // solo funciona si el estado actual es Playing
    }

    [ContextMenu("TEST 1: cerrar run dos veces")]
    public void CerrarDosVeces()
    {
        var s = RunScore.Instance;
        var lb = LeaderboardService.Instance;
        if (s == null || lb == null) return;

        int antes = lb.Entries.Count;
        RunResult a = s.TryFinishRun();
        RunResult b = s.TryFinishRun();
        int despues = lb.Entries.Count;

        Debug.Log($"[TEST] Mismo objeto resultado: {ReferenceEquals(a, b)} | " +
                  $"entradas antes={antes}, despues={despues} (debe subir 1 como maximo)");
    }

    [ContextMenu("TEST 3: insertar scores de prueba")]
    public void InsertarPrueba()
    {
        var lb = LeaderboardService.Instance;
        if (lb == null) return;

        int[] scores = { 100, 900, 500, 900 };
        for (int i = 0; i < scores.Length; i++)
        {
            lb.Submit(new LeaderboardEntry
            {
                id = $"test_{i}_{Time.frameCount}",
                date = System.DateTime.Now.AddSeconds(-i * 10).ToString("O"),
                score = scores[i],
                passengersDelivered = i,
                deliveries = i,
                stopsVisited = i,
                moneyEarned = i * 10,
                survivedSeconds = i * 5,
                objectivesCompleted = 0
            });
        }
        Volcar();
    }

    [ContextMenu("TEST 3: volcar leaderboard + PlayerPrefs")]
    public void Volcar()
    {
        var lb = LeaderboardService.Instance;
        if (lb == null) return;

        Debug.Log("[TEST] Orden actual:\n" +
                  string.Join("\n", lb.Entries.Select((e, i) => $"{i + 1}. {e.score} - {e.date} - {e.id}")));

        Debug.Log("[TEST] Raw PlayerPrefs: " +
                  PlayerPrefs.GetString("SuperBusRacing_Leaderboard_v1", "<sin clave>"));
    }
}
```

También te conviene añadir **logs temporales** en dos puntos para ver la secuencia exacta:

En `RunScore.BeginRun()`:
```csharp
Debug.Log("[SCORE] BEGIN RUN -> stats a cero");
```

En `RunScore.TryFinishRun()`, justo después de crear `LastResult`:
```csharp
Debug.Log($"[SCORE] FINISH RUN id={LastResult.EntryId} score={LastResult.FinalScore}");
```

En `LeaderboardService.Submit()`, después de `Save()`:
```csharp
Debug.Log($"[LB] SUBMIT score={entry.score} id={entry.id} total={entries.Count}");
```

> Al terminar, elimina los `Debug.Log` o enciérralos en `#if UNITY_EDITOR ... #endif`.

---

# Validación 1 — Reset entre partidas y sin duplicados al pasar a GameOver

## Objetivo
Demostrar tres cosas:
1. Cada run nueva empieza con estadísticas en cero.
2. Pausa/Perks **no** resetean.
3. Entrar en GameOver genera **exactamente una** entrada, aunque dos código paths llamen a `TryFinishRun()`.

## Cómo hacerlo

1. Abre la escena `Mapa_Valencia`, pulsa **Play** y limpia la Console.
2. En el Menú pulsa **PlayGame**. Mira el log:
   ```
   [SCORE] BEGIN RUN -> stats a cero
   ```
   Ejecuta `TEST 0: volcar estado` desde el ContextMenu del script de prueba. **Esperado:**
   ```
   LastResult: null | Stats: 0 pasajeros, $0, 0 paradas, 0 entregas, 0.0s | Entradas leaderboard: N
   ```
   Anota `N` (número de entradas antes de la partida).
3. Juega normalmente: entrega pasajeros y para en algunas paradas. Vuelca estado otra vez. **Esperado:** los contadores suben (por ejemplo `5 pasajeros, $120, 2 paradas, 2 entregas, 18.4s`).
4. Pulsa **Pausa** y luego **Reanudar**. Vuelca estado. **Esperado:** los mismos valores (o con un poco más de tiempo de juego, pero **no a cero**). Si vuelven a 0, hay un bug: revisa la condición `e.Previous != Paused && e.Previous != PerkSelection` en `RunScore.OnStateChanged`.
5. Ejecuta `TEST 1: forzar GameOver`. Ahora ejecuta `TEST 1: cerrar run dos veces`. En Console debes ver:
   ```
   [SCORE] FINISH RUN id=... score=...
   [LB] SUBMIT score=... id=... total=N+1
   [TEST] Mismo objeto resultado: True | entradas antes=N+1, despues=N+1 (debe subir 1 como maximo)
   ```
   Es decir: un solo `FINISH`, un solo `SUBMIT`, y el contador solo aumentó **1**.
6. Desde GameOver pulsa **reintentar** (`RequestStart`). Vuelca estado. **Esperado:** otra vez `LastResult: null` y todos los contadores a 0. Repite el GameOver: el total debe ser ahora `N+2`.

## Qué demuestra
- El flag `runClosed` es lo que evita el duplicado: lo llaman el evento `GameStateChanged` **y** `GameOverScreen.OnShown()`, pero solo la primera llamada publica `RunFinished`.
- `BeginRun()` se dispara para los tres orígenes (Menu, Shop, GameOver) porque la condición excluye solo `Paused` y `PerkSelection`.

## Si falla
| Síntoma | Causa probable |
|---|---|
| Aparecen 2 entradas por partida | `TryFinishRun()` no tiene el `if (runClosed) return LastResult;` al principio, o hay dos `LeaderboardService` en la escena |
| Los contadores no se resetan | Te falta la rama `e.Current == GameState.Playing` en `RunScore.OnStateChanged` |
| Al reanudar desde pausa se resetea | Quitaste la exclusión de `Paused`/`PerkSelection` |
| `RequestGameOver` no hace nada | Estás en Menu, no en Playing; el `GameFlow` solo transita Playing → GameOver |

> Nota: si arrancas el juego con `startingState = GameOver`, no hay run activa y no debe guardarse nada. Eso es correcto, no un fallo.

---

# Validación 2 — División segura cuando no hay pasajeros

## Objetivo
Confirmar que `dineroFinal / max(pasajeros, 1) * 25` nunca lanza `DivideByZeroException` ni produce `NaN`/`Infinity`, y que el denominador mostrado es `1`.

## Cómo hacerlo (caso A: dinero > 0, pasajeros = 0)

1. En el script de prueba pon `Passengers = 0` y `Reward = 100`.
2. **Inicia una partida** (importante: si no hay run activa, `RunScore` ignora el evento).
3. Ejecuta `TEST 1: simular entrega`. Esto publica un `FareDelivered` artificial con 0 pasajeros y $100.
4. Ejecuta `TEST 0: volcar estado`. **Esperado:** `0 pasajeros, $100, 1 entregas`.
5. Fuerza GameOver y lee el desglose en pantalla. **Esperado:**
   ```
   Pasajeros entregados: 0 x 100 = 0
   Dinero de la run: $100 x 0,5 = 50
   Eficiencia: $100 / 1 x 25 = 2.500
   Objetivos (...) = +...
   TOTAL = 2.550   (si ningún objetivo se completó)
   ```
6. Mira la Console: **ningún error en rojo**.

## Cómo hacerlo (caso B: todo a cero)

1. Nueva partida, sin entregar nada ni simular entregas.
2. Fuerza GameOver (o deja acabar el timer).
3. **Esperado:** eficiencia `$0 / 1 x 25 = 0`, sin excepciones. El score será solo el bonus de los objetivos que se hayan completado (por ejemplo 250 si sobreviviste 120 s).

## Cómo hacerlo (caso C: número negativo, extra)

Pon `Passengers = -3` y repite. **Esperado:** sigue sin fallar porque usamos `Mathf.Max(0, e.Passengers)` al contabilizar y `Mathf.Max(passengersDelivered, 1)` en la división.

## Qué demuestra
Que el denominador nunca puede ser 0. La clave está en estas dos líneas de `RunScore`:

```csharp
passengersDelivered += Mathf.Max(0, e.Passengers);
...
(moneyEarned / (float)Mathf.Max(passengersDelivered, 1)) * 25f
```

Fíjate en el matiz: hacemos el `Max` con **int** y después el cast a `float`. Si lo hicieras al revés (`Mathf.Max(passengersDelivered, 1f)`), seguiría siendo seguro, pero así evitas trabajar con float en el contador.

## Si falla
- Si ves `Infinity` o `NaN`: revisa que no hayas sustituido `Mathf.Max(passengersDelivered, 1)` por `passengersDelivered` directamente.
- Si ves `0 / 0`: estás usando `moneyEarned` sin el `Mathf.Max`.

---

# Validación 3 — Orden descendente y persistencia tras reiniciar Unity

## Objetivo
Comprobar que el top está ordenado de mayor a menor, que los empates se resuelven por fecha más reciente, que se respeta `Max Entries` y que todo sobrevive a un reinicio del Editor.

## Cómo hacerlo

1. Con el juego en marcha (o incluso en Menu), ejecuta `TEST 3: insertar scores de prueba`. Eso inserta: `100, 900, 500, 900` con fechas `ahora, -10s, -20s, -30s`.
2. Ejecuta `TEST 3: volcar leaderboard + PlayerPrefs`. **Esperado:**
   ```
   3. 900 - <fecha -10s> - test_1_...
   4. 900 - <fecha -30s> - test_3_...
   5. 500 - ...
   6. 100 - ...
   Raw PlayerPrefs: {"entries":[{"id":"...","date":"...","score":900,...}, ...]}
   ```
   Fíjate en el empate: gana el `test_1` porque su fecha es más reciente. Eso viene de `string.CompareOrdinal(b.date, a.date)` en `SortEntries`.
7. Prueba el recorte: pon `Max Entries = 3` en el Inspector de `LeaderboardService` y vuelve a insertar las 4 entradas. **Esperado:** el `100` desaparece; quedan 3.
8. **Detén el Play y cierra Unity por completo.** Vuelve a abrirlo y abre la escena. Pulsa Play, ve al Menú y abre el Leaderboard. **Esperado:** aparecen exactamente las mismas entradas, en el mismo orden (con `Max Entries = 3`, solo 3).
9. Ejecuta `TEST 3: volcar...` otra vez para confirmar que la clave de PlayerPrefs sigue ahí.

## Qué demuestra
- `LeaderboardService.Awake()` llama a `Load()`, que lee la clave `SuperBusRacing_Leaderboard_v1`, reparsa el JSON, vuelve a ordenar y recorta.
- `Submit()` guarda con `PlayerPrefs.Save()` inmediato, así que no hace falta esperar a cerrar el juego.
- El comparador `b.score.CompareTo(a.score)` es el que produce el orden descendente.

## Si falla
| Síntoma | Causa probable |
|---|---|
| Las entradas vuelven a aparecer desordenadas tras reiniciar | `Load()` no llama a `entries.Sort(SortEntries)` |
| Desaparecen al reiniciar | Cambiaste el `Prefs Key` entre sesiones, o `Save()` no llama a `PlayerPrefs.Save()` |
| Quedan más de `Max Entries` | Falta el `while (entries.Count > maxEntries) entries.RemoveAt(entries.Count - 1);` en `Load()` |
| El empate se ordena al revés | Comparaste `a.date` contra `b.date` en vez de `b.date` contra `a.date` |

> Truco extra para luego limpiar tus pruebas: usa el ContextMenu `Leaderboard: borrar` del componente. Eso sí: **no** sirve para validar el punto 4, porque no pasa por el botón del juego.

---

# Validación 4 — Limpieza al usar "Borrar partida"

## Objetivo
Verificar que el flujo real del jugador — Menú → *DeleteProgress* → confirmación — borra también el leaderboard, además del progreso guardado.

## Importante antes de empezar

En la guía anterior dejé esto como **opcional**. Si no lo añadiste, ** esta validación fallará a propósito** y eso es justo lo que queremos detectar. Asegúrate de que `MainManuScreen.cs` tenga esto en `OnConfirmationDelete()`:

```csharp
public void OnConfirmationDelete()
{
    saveController.ClearSave();
    LeaderboardService.Instance?.Clear();   // <-- añade esta línea si falta
}
```

`LeaderboardService.Clear()` hace dos cosas: vacía la lista en memoria y `PlayerPrefs.DeleteKey(prefsKey)` + `Save()`. `SaveController.ClearSave()` sigue haciendo su trabajo con el wallet y el resto de `ISaveable`.

## Cómo hacerlo

1. Genera entradas: juega una partida o usa `TEST 3: insertar scores de prueba`.
2. Verifica que el ranking no está vacío (`TEST 3: volcar...`).
3. Sin salir del Menú, pulsa el botón **`Button DeleteProgress`** (en la escena se llama así).
4. Aparece el panel de confirmación; pulsa **`Button SaveDeleteConfirmation`**, que llama a `OnConfirmationDelete()`.
5. Abre el Leaderboard desde el Menú. **Esperado:** `Sin partidas todavía`.
6. Ejecuta `TEST 3: volcar...`. **Esperado:**
   ```
   Orden actual:
   (vacío)
   Raw PlayerPrefs: <sin clave>
   ```
7. Comprueba que el progreso normal también se limpió: entra en la tienda y el dinero debe volver a `startingMoney` (0 en tu escena). Eso confirma que `saveController.ClearSave()` sigue funcionando.
8. **Prueba de regresión:** después de borrar, inicia una partida, termínala y abre el Leaderboard. **Esperado:** aparece 1 sola entrada nueva y dice `Puesto #1 · Top 1`. Es decir, borrar no "rompe" el servicio para futuras partidas.

## Qué demuestra
Que el borrado cubre **los dos sistemas de persistencia**:
- `SaveManager` → clave `SuperBusRacing_SaveSlot_0` (wallet, mejoras, etc.).
- `LeaderboardService` → clave `SuperBusRacing_Leaderboard_v1`.

Son claves distintas, así que borrar una no borra la otra: por eso hay que llamar explícitamente a `Clear()`.

## Si falla
| Síntoma | Causa probable |
|---|---|
| El ranking sigue con entradas | Falta `LeaderboardService.Instance?.Clear()` en `OnConfirmationDelete()` |
| Se borra el ranking pero el dinero sigue | `saveController` no está asignado en el Inspector de `MainMenuScreen` |
| Vuelven las entradas viejas al reiniciar | `Clear()` no llama a `PlayerPrefs.Save()` después de `DeleteKey` |
| El panel de confirmación sigue visible | Es comportamiento previo del código (`OnConfirmationDelete` no oculta `confirmationPanel`); no afecta al borrado |

---

# Checklist rápido para tu cuaderno

| # | Prueba | señal de OK |
|---|---|---|
| 1a | Start desde Menu/Shop/GameOver | 1× `BEGIN RUN`, contadores a 0, `LastResult: null` |
| 1b | Pausa → Reanudar | contadores **no** vuelven a 0 |
| 1c | GameOver + doble llamada | 1× `FINISH`, 1× `SUBMIT`, `+1` entrada |
| 2a | 0 pasajeros, $100 | `Eficiencia: $100 / 1 x 25 = 2.500`, sin errores |
| 2b | 0 pasajeros, $0 | `0 / 1 x 25 = 0`, sin excepciones |
| 3a | Insertar 100/900/500/900 | orden `900, 900, 500, 100`, empate por fecha |
| 3b | `Max Entries = 3` | solo 3 entradas |
| 3c | Cerrar y abrir Unity | mismas entradas, mismo orden |
| 4 | Botón Borrar partida | ranking vacío + clave PlayerPrefs ausente + wallet reiniciado |

Cuando termines, recuerda **quitar el `ScoringValidationDebug`** y los `Debug.Log` temporales para dejar el proyecto limpio. Si quieres, dime y te paso una versión de los logs ya envuelta en `#if UNITY_EDITOR` para que puedas dejarla puesta sin ensuciar el build.