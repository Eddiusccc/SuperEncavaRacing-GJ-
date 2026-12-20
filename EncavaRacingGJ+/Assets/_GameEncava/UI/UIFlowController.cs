using System.Collections.Generic;
using Framework.Core;
using Framework.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controla el flujo de la interfaz de usuario basándose en el estado global del juego.
/// Utiliza ScreenManager para apilar y desapilar pantallas ordenadamente.
/// </summary>
public class UIFlowController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] ScreenManager screens;

    [Header("Pantallas")]
    [SerializeField] UIScreen hudScreen;
    [SerializeField] UIScreen menuScreen;
    [SerializeField] UIScreen pauseScreen;
    [SerializeField] UIScreen gameOverScreen;
    [SerializeField] UIScreen shopScreen;
    [SerializeField] UIScreen perkSelectionScreen;

    readonly List<Button> audioButtons = new();
    GameObject lastSelectedObject;

    void Awake()
    {
        if (screens == null) screens = GetComponent<ScreenManager>();

        if (screens != null)
        {
            foreach (var button in screens.GetComponentsInChildren<Button>(true))
            {
                button.onClick.AddListener(PlayUIConfirm);
                audioButtons.Add(button);
            }
        }
    }

    void OnDestroy()
    {
        foreach (var button in audioButtons)
            if (button != null)
                button.onClick.RemoveListener(PlayUIConfirm);
    }

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnGameStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnGameStateChanged);

    void Update()
    {
        var selectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject
            : null;

        if (selectedObject == lastSelectedObject) return;
        lastSelectedObject = selectedObject;

        if (selectedObject != null && selectedObject.TryGetComponent<Button>(out var button) && button.interactable)
            AudioManager.Instance?.PlayNavigation();
    }

    void PlayUIConfirm() => AudioManager.Instance?.PlayUIConfirm();

    void Start()
    {
        // Garantiza que al iniciar el juego se muestre la pantalla correcta según GameFlow,
        // incluso si el evento inicial se disparó antes de OnEnable.
        var flow = FindFirstObjectByType<GameFlow>();
        GameState initial = flow != null ? flow.CurrentState : GameState.Menu;
        ApplyState(initial, GameState.Menu);
    }

    void OnGameStateChanged(GameStateChanged e)
    {
        ApplyState(e.Current, e.Previous);
    }

    void ApplyState(GameState current, GameState previous)
    {
        if (screens == null) return;

        switch (current)
        {
            case GameState.Menu:
                screens.Clear();
                if (menuScreen != null) screens.Push(menuScreen);
                break;

            case GameState.Playing:
                // Si venimos de Pausa o de la selección de perks, basta con hacer Pop()
                // de esa pantalla para restaurar el HUD que quedó debajo.
                if ((previous == GameState.Paused || previous == GameState.PerkSelection)
                    && screens.ActiveScreensCount > 1)
                {
                    // Puede haber pantallas abiertas encima de la pausa (por ejemplo el
                    // ranking). Desapilamos hasta dejar solo el HUD para no reanudar
                    // el juego con un overlay todavia visible.
                    while (screens.ActiveScreensCount > 1)
                        screens.Pop();
                }
                else
                {
                    screens.Clear();
                    if (hudScreen != null) screens.Push(hudScreen);
                }
                break;

            case GameState.Paused:
                // Apilar la pausa encima del HUD sin destruirlo
                if (pauseScreen != null)
                {
                    screens.Push(pauseScreen, hidePrevious: false);
                }
                break;

            case GameState.GameOver:
                screens.Clear();
                if (gameOverScreen != null) screens.Push(gameOverScreen);
                break;

            case GameState.Shop:
                screens.Clear();
                if (shopScreen != null) screens.Push(shopScreen);
                break;
            case GameState.PerkSelection:
                if (perkSelectionScreen != null) 
                    screens.Push(perkSelectionScreen, hidePrevious: false); // Sobre HUD

                break;
        }
    }
}
