using System;
using System.Collections.Generic;
using Framework.Core;
using UnityEngine;

[Serializable]
public class LeaderboardEntry
{
    public string id;
    public string date; // ISO 8601: DateTime.Now.ToString("O")
    public int score;
    public int passengersDelivered;
    public int deliveries;
    public int stopsVisited;
    public int moneyEarned;
    public float survivedSeconds;
    public int objectivesCompleted;
}

public readonly struct NewHighScore
{
    public readonly int Score;
    public NewHighScore(int score) => Score = score;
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
        if (Instance != null && Instance != this){ Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    void OnEnable() => EventBus.Subscribe<RunFinished>(OnRunFinished);
    void OnDisable() => EventBus.Unsubscribe<RunFinished>(OnRunFinished);

    void OnRunFinished(RunFinished e)
    {
        RunResult r = e.Result;
        if (r == null) return;

        bool isNewHighScore = entries.Count == 0 || r.FinalScore > entries[0].score;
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

        if (isNewHighScore)
            EventBus.Publish(new NewHighScore(r.FinalScore));
    }

    /// <summary>Anyade, ordena, recorta al top N y guarda. Devuelve el puesto (1-based) o -1.</summary>
    public int Submit(LeaderboardEntry entry)
    {
        if (entry == null) return -1;
        if (string.IsNullOrWhiteSpace(entry.id)) 
            entry.id = Guid.NewGuid().ToString("N");
        if (string.IsNullOrWhiteSpace(entry.date))
            entry.date = DateTime.Now.ToString("O");

        entries.Add(entry);
        entries.Sort(SortEntries);
        while (entries.Count > maxEntries) entries.RemoveAt(entries.Count - 1);
        Save();

        Debug.Log($"[LB] SUBMIT score={entry.score} id={entry.id} total={entries.Count}");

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
        int byScore = b.score.CompareTo(a.score); // descendente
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
        PlayerPrefs.SetString(prefsKey, JsonUtility.ToJson(new LeaderboardData {entries = entries}));
        PlayerPrefs.Save();
    }

    [ContextMenu("Leaderboard: volcar entradas por Console")]
    void DebugLog()
    {
        Debug.Log($"Leaderboard ({entries.Count}):<\n" + string.Join("\n", entries.ConvertAll(
            e => $"{e.score} - {e.date}")));
    }

    [ContextMenu("Leaderboard: borrar")]
    void DebugClear() => Clear();
}