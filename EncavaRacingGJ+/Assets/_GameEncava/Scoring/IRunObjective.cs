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
    public readonly int PassebgersDelivered;
    public readonly int StopsVisited;
    public readonly int MoneyEarned;

    public RunStats(float survivedSeconds, int deliveries, int passengersDelivered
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
/// y tambien para los objetivos que añadas desde el Inspector.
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
        Target = Mathf.Max(1f, target); // evita que se complete solo con target = 0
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