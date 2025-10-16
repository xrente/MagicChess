using System;
using UnityEngine.SceneManagement;

public static class UIEvents
{
    /// <summary>
    /// Вызывается когда основная панель (DeckPanel/EventsPanel/ClanPanel/Gameplay и т.п.) меняется.
    /// Аргумент — имя панели или null.
    /// </summary>
    public static event Action<string> OnPrimaryPanelChanged;

    /// <summary>
    /// Принудительно закрыть все popups.
    /// </summary>
    public static event Action OnCloseAllPopups;

    public static void NotifyPrimaryPanelChanged(string panelName)
    {
        OnPrimaryPanelChanged?.Invoke(panelName);
    }

    public static void CloseAllPopups()
    {
        OnCloseAllPopups?.Invoke();
    }
}
