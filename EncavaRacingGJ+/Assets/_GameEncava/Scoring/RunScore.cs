using System;
using System.Collections.Generic;
using System.Linq;
using Framework.Core;
using UnityEngine;
using Text; // Cambiar por TMPro

public readonly struct RunFinished
{
    public readonly RunResult Result;
    public RunFinished(RunResult result) => Result = result;
}

public class RunResult
{
    public readonly string EntryId;
    public readonly int FinalScore;
    public readonly int PassengersPoints;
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

    // Cambiar a TMPro y posibles arreglos para el canvas y los widgets 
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
    public static RunScore Instance { get; private set; } // Singleton

    [Header("Objetivos base")]
    [SerializeField] float survivedTargetSeconds = 120f;
    [SerializeField] int survivedBonus = 250;
    [SerializeField] int passengersTarget = 12;
    [SerializeField] int passengersBonus = 300;
    [SerializeField] int stopsTarget = 5;
    [SerializeField] int stopBonus = 200;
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
        if (Instance != null && Instance != this){ Destroy(this); return;}
        Instance = this;

        // DEfinir bien como es el flujo de creacion, definicion y completaciond e objetivos y como se integra eso al juego y si es con base a un sistema de misiones o algo parecido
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
        Debug.Log("[SCORE] BEGIN RUN -> stats a cero");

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

        Debug.Log($"[SCORE] FINISH RUN id={LastResult.EntryId} score={LastResult.FinalScore}");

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