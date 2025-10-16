using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    public TMP_Text turnText;
    public TMP_Text staminaText;
    public TMP_Text gameEndText;
    public GameObject gameEndHud;
    public Button endTurnButton;

    void Awake()
    {
        Instance = this;
        gameEndHud.SetActive(false);
        endTurnButton.onClick.AddListener(() => TurnManager.Instance.EndTurn());
    }

    public void UpdateTurnInfo()
    {
        if (TurnManager.Instance == null) return;

        TurnManager tm = TurnManager.Instance;
        string teamName = tm.currentTeam == 0 ? "Белые" : "Чёрные";
        turnText.text = $"Ход: {teamName}";
        staminaText.text = $"Стамина: {tm.GetCurrentStamina()}/{tm.maxStamina}";

        endTurnButton.interactable = true; // всегда можно завершить
    }

    public void ResetUI()
    {
        staminaText.text = "0";
        turnText.text = "";
        EnemyInfoPanel.Instance.Hide();
        UnitInfoPanel.Instance.Hide();
    }

    public void ShowGameOver(string winner)
    {
        ResetUI();
        gameEndHud.SetActive(true);
        endTurnButton.interactable = false;

        gameEndText.text = $"Игра окончена! Победили: {winner}";
    }
}