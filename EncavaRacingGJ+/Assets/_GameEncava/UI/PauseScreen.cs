using Framework.UI;
using UnityEngine;
using UnityEngine.UI;

public class PauseScreen : UIScreen
{
    [Header("Leaderboard")]
    [SerializeField] Button leaderboardButton;
    [SerializeField] ScreenManager screens;
    [SerializeField] LeaderboardScreen leaderboardScreen;

    protected override void Awake()
    {
        base.Awake(); // imprescindible: configura el CanvasGroup
        if (screens == null) screens = GetComponentInParent<ScreenManager>();
        if (leaderboardScreen == null) leaderboardScreen = FindFirstObjectByType<LeaderboardScreen>();
        if (leaderboardButton != null) leaderboardButton.onClick.AddListener(OpenLeaderboard);
    }

    void OnDestroy()
    {
        if (leaderboardButton != null)
            leaderboardButton.onClick.RemoveListener(OpenLeaderboard);
    }

    public void OpenLeaderboard()
    {
        if (screens == null || leaderboardScreen == null) return;
        screens.Push(leaderboardScreen); // el Back del ranking hace Pop() y vuelve aqui
    }
}
