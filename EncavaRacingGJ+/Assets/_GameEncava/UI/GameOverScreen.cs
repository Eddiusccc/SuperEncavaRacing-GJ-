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
            if (scoreLabel != null) scoreLabel.text = "No Saves Found";
            if (breakdownLabel != null) breakdownLabel.text = "";
            if (objectivesLabel != null) objectivesLabel.text = "";
            if (recordLabel != null) recordLabel.text = "";
            return;
        }

        if (scoreLabel != null)      scoreLabel.text = $"FINAL SCORE: {result.FinalScore:N0}";
        if (breakdownLabel != null)  breakdownLabel.text = result.GetBreakdownText();
        if (objectivesLabel != null) objectivesLabel.text = result.GetObjectivesText();

        if (recordLabel != null)
        {
            var svc = LeaderboardService.Instance;
            int rank = svc != null ? svc.GetRank(result.EntryId) : -1;
            if (svc == null)
            {
                recordLabel.text = "";
            }
            else if (svc.IsNewRecord(result.EntryId))
            {
                recordLabel.text = $"NEW RECORD! · RANK #{rank}";
            }
            else
            {
                recordLabel.text = rank > 0 ? $"RANK #{rank} · Top {svc.Entries.Count}" : "More Lucky next time";
            }
        }
    }

    void OpenLeaderboard()
    {
        if (screens == null || leaderboardScreen == null) return;
        screens.Push(leaderboardScreen); // Pop() vuelve al GameOver
    }
}
