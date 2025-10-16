using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Управление основными вкладками/панелями главного меню.
/// При переключении панелей посылает события UIEvents для безопасного закрытия попапов (SkillSelector/SkillPreview и т.д.).
/// </summary>
public class MainMenuUIManager : MonoBehaviour
{
    [Header("Buttons")]
    public Button shopButton;
    public Button deckButton;
    public Button mainButton;
    public Button clanButton;
    public Button eventsButton;
    public Button startGameButton; // Кнопка "Играть" на MainPanel
    public Button returnToMainMenuButton;

    [Header("Panels")]
    public GameObject shopPanel;
    public GameObject deckPanel;
    public GameObject mainPanel;
    public GameObject clanPanel;
    public GameObject eventsPanel;

    [Header("Gameplay Root Objects")]
    public GameObject gameplayRoot; // Родитель всех игровых объектов

    private void Start()
    {
        // Кнопки вкладок
        shopButton.onClick.AddListener(() => ShowPanel(shopPanel));
        deckButton.onClick.AddListener(() => ShowPanel(deckPanel));
        mainButton.onClick.AddListener(() => ShowPanel(mainPanel));
        clanButton.onClick.AddListener(() => ShowPanel(clanPanel));
        eventsButton.onClick.AddListener(() => ShowPanel(eventsPanel));

        // Кнопка начала игры
        startGameButton.onClick.AddListener(StartGame);
        returnToMainMenuButton.onClick.AddListener(ReturnToMainMenu);

        // Скрыть игровой мир при старте
        if (gameplayRoot != null) gameplayRoot.SetActive(false);

        // По умолчанию — главное меню
        ShowPanel(mainPanel);
    }

    /// <summary>
    /// Скрывает все основные панели и показывает заданную.
    /// Также закрывает все попапы и уведомляет систему о новой активной панели.
    /// </summary>
    private void ShowPanel(GameObject panelToShow)
    {
        // защитные проверки
        if (panelToShow == null)
        {
            Debug.LogWarning("[MainMenuUIManager] ShowPanel called with null panelToShow.");
            return;
        }

        // 1) Закрываем все popups (SkillSelector, SkillPreview и т.п.)
        UIEvents.CloseAllPopups();

        // 2) Скрываем все основные панели
        shopPanel.SetActive(false);
        deckPanel.SetActive(false);
        mainPanel.SetActive(false);
        clanPanel.SetActive(false);
        eventsPanel.SetActive(false);

        // 3) Показываем нужную и оповещаем систему
        panelToShow.SetActive(true);

        // Передаём понятное имя панели (можно взять panelToShow.name или задать строкой)
        string panelName = panelToShow.name;
        UIEvents.NotifyPrimaryPanelChanged(panelName);
    }

    private void StartGame()
    {
        // Закрываем попапы на всякий случай
        UIEvents.CloseAllPopups();

        // Включаем игровой мир и запускаем матч
        if (gameplayRoot != null) gameplayRoot.SetActive(true);

        BoardManager.Instance.StartMatch();

        // Оповещаем, что теперь активна игровая сцена (это дополнительно закрывает попапы у подписчиков)
        UIEvents.NotifyPrimaryPanelChanged("Gameplay");

        // Скрываем главное меню (Root)
        this.gameObject.SetActive(false);
    }

    public void ReturnToMainMenu()
    {
        // Сброс игры
        FindFirstObjectByType<GameManager>()?.RestartGame();

        // Закрываем все попапы
        UIEvents.CloseAllPopups();

        // Покажем главное меню (если оно было скрыто)
        // Предполагается, что this.gameObject активируется где-то извне или сейчас надо включить вручную:
        this.gameObject.SetActive(true);

        // По умолчанию вернёмся на MainPanel
        ShowPanel(mainPanel);
    }
}
