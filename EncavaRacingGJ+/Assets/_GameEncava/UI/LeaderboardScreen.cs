using System;
using System.Text; // Preguntar por que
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
    [SerializeField, Range(1, 50)] int maxDisplayedEntries = 3;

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
        var svc =  LeaderboardService.Instance;
        var list = svc != null ?  svc.Entries : null;
        bool empty = list == null || list.Count == 0;

        if (emptyLabel != null) emptyLabel.gameObject.SetActive(empty);
        if (rowsLabel == null) return;
        if (empty) { rowsLabel.text = string.Empty; return; }

        var sb = new StringBuilder(); // Revisar
        int count = Mathf.Min(list.Count, maxDisplayedEntries);
        for (int i = 0; i < count; i++)
        {
            var e = list[i];
            sb.AppendLine($"{i + 1}.  {e.score:N0} pts   {FormatDate(e.date)}");
            sb.AppendLine($"     {e.passengersDelivered} passengers · {e.deliveries} board · " +
                        $"{e.stopsVisited} fare · ${e.moneyEarned:N0} · {e.survivedSeconds:0}s · " +
                        $"{e.objectivesCompleted} objectives");
        }

        rowsLabel.text = sb.ToString();
    }
    
    static string FormatDate(string iso) => DateTime.TryParse(iso, out var dt) ? dt.ToString("dd/MM HH:mm") : iso;

    void OnBack()
    {
        if (screens != null) screens.Pop();
    }
}