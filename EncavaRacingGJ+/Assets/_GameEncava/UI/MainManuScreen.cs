using System;
using Framework.UI;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuScreen : UIScreen
{
    [SerializeField] SaveController saveController;
    [SerializeField] Button deleteProgressButton;
    [SerializeField] Image confirmationPanel;
    [SerializeField] Button confirmationButton;
    [Tooltip("Un pobre gallo le tendría miedo a cancelar el borrado de partida")]
    [SerializeField] Button cancelButton;

    [Header("Leaderboard")]
    [SerializeField] Button LeaderboardButton;
    [SerializeField] ScreenManager screens;
    [SerializeField] LeaderboardScreen LeaderboardScreen;


    protected override void Awake()
    {
        base.Awake();
        if (saveController == null) saveController = FindFirstObjectByType<SaveController>();
        deleteProgressButton.onClick.AddListener(OnDeleteProgressClick);
        confirmationButton.onClick.AddListener(OnConfirmationDelete);
        cancelButton.onClick.AddListener(OnCancelDelete);

        if (screens == null) screens = GetComponentInParent<ScreenManager>();
        if (LeaderboardButton != null) LeaderboardButton.onClick.AddListener(OpenLeaderboard);
    }

    void OnDeleteProgressClick()
    {
        // Mostrar confirmacion
        confirmationPanel.gameObject.SetActive(true);
    }

    public void OnConfirmationDelete()
    {
        if (saveController == null) saveController = FindFirstObjectByType<SaveController>();
        saveController?.ClearSave();
        if (confirmationPanel != null) confirmationPanel.gameObject.SetActive(false);
    }

    public void OnCancelDelete()
    {
        confirmationPanel.gameObject.SetActive(false);
    }

    void OpenLeaderboard()
    {
        if (screens == null || LeaderboardScreen == null) return;
        screens.Push(LeaderboardScreen); // el Back del ranking hace Pop() y vuelve aqui
    }

}