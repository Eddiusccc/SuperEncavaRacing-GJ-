using System.Linq;
using Framework.Core;
using UnityEngine;

/// <summary>SOLO PARA PRUEBAS. Sirve para forzar eventos y volcar estado por Console.</summary>
public class ScoringValidationDebug : MonoBehaviour
{
    [Header("Datos simulados")]
    [SerializeField] int passengers = 1;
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
