using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance;

    public int currentTeam = 0;
    private int[] teamStamina = new int[2];
    public int maxStamina = 15;
    public int staminaGainPerTurn = 5;
    public int manaGainPerTurn = 15;

    public List<PieceComponent> team0Units = new List<PieceComponent>();
    public List<PieceComponent> team1Units = new List<PieceComponent>();

    public bool testMode = true;
    public UnityEvent<bool> OnTurnChanged = new UnityEvent<bool>();

    // Флаг: ждём окончания поворота камеры, затем применим эффекты начала хода
    private bool pendingStartTurnEffects = false;

    void Start()
    {
        BeginGame();

        // Подпишемся на событие окончания поворота камеры
#if UNITY_2023_1_OR_NEWER
        CameraController cam = UnityEngine.Object.FindFirstObjectByType<CameraController>();
#else
        CameraController cam = FindObjectOfType<CameraController>();
#endif
        if (cam != null)
        {
            cam.OnRotationEnd.AddListener(OnCameraRotationEnd);
        }
    }

    void Awake()
    {
        Instance = this;
    }

    public void BeginGame()
    {
        currentTeam = 0;

        teamStamina[0] = 10; // стартовое значение белых
        teamStamina[1] = 12; // можно 0, но для теста = 10

        UIManager.Instance?.UpdateTurnInfo();
        Debug.Log("Игра началась. Ход белых, стамина = 10");
    }

    public void EndTurn()
    {
        // Прибавляем стамину ТЕКУЩЕЙ команде (которая уже сходила)
        teamStamina[currentTeam] = Mathf.Min(teamStamina[currentTeam] + staminaGainPerTurn, maxStamina);

        // Переключаем команду
        currentTeam = 1 - currentTeam;

        Debug.Log($"Новый ход: {(currentTeam == 0 ? "Белые" : "Чёрные")}, стамина = {teamStamina[currentTeam]}");
        UIManager.Instance?.UpdateTurnInfo();

        // Устанавливаем флаг — эффекты должны быть применены после завершения поворота камеры
        pendingStartTurnEffects = true;

        // Сообщаем подписчикам (например, CameraController) — поворот начнётся
        OnTurnChanged.Invoke(currentTeam == 0);

        PieceMover_NewInput mover = PieceMover_NewInput.FindFirstObjectByType<PieceMover_NewInput>();
        if (mover != null)
            mover.ClearSelectionAfterTurn();
    }

    // Обработчик: вызывается CameraController после того, как поворот завершён
    private void OnCameraRotationEnd()
    {
        if (!pendingStartTurnEffects) return;

        pendingStartTurnEffects = false;
        ApplyStartTurnEffects();
    }

    // Применение эффектов, которые должны происходить в начале хода (RestoreMana, TickCooldown и т.д.)
    private void ApplyStartTurnEffects()
    {
        // Применяем эффекты для команды, которая сейчас ходит (currentTeam уже обновлён)
        foreach (var piece in BoardManager.Instance.GetAllPiecesForTeam(currentTeam))
        {
            var component = piece.GetComponent<PieceComponent>();
            if (component != null)
            {
                component.RestoreMana(manaGainPerTurn);
                component.TickCooldown(); // внутри может быть Heal/DOT и показывать popups
            }
        }

        // Обновление UI (если нужно)
        UIManager.Instance?.UpdateTurnInfo();
    }

    public bool CanControl(PieceComponent piece)
    {
        return testMode || piece.team == currentTeam;
    }

    public bool HasEnoughStamina(int amount)
    {
        return teamStamina[currentTeam] >= amount;
    }

    public void SpendStamina(int amount)
    {
        teamStamina[currentTeam] -= amount;
        if (teamStamina[currentTeam] < 0)
            teamStamina[currentTeam] = 0;

        UIManager.Instance?.UpdateTurnInfo();
    }

    public int GetCurrentStamina()
    {
        return teamStamina[currentTeam];
    }

    /// <summary>
    /// Получить стамину команды (для AI)
    /// </summary>
    public int GetTeamStamina(int team)
    {
        if (team < 0 || team >= teamStamina.Length) return 0;
        return teamStamina[team];
    }

    public void ResetTurn()
    {
        currentTeam = 0;
        teamStamina[0] = 10;
        teamStamina[1] = 10;
        UIManager.Instance?.UpdateTurnInfo();
    }

    public void RemoveUnit(PieceComponent piece)
    {
        if (piece.team == 0)
        {
            team0Units.Remove(piece);
        }
        else if (piece.team == 1)
        {
            team1Units.Remove(piece);
        }

        // Получаем все фигуры для текущей команды
        List<GameObject> teamPieces = BoardManager.Instance.GetAllPiecesForTeam(piece.team);

        // Удаляем уничтоженную фигуру из списка
        teamPieces.Remove(piece.gameObject);

        Debug.Log($"Фигура {piece.GetDisplayName()} удалена из игры.");
    }

    private void OnDestroy()
    {
        // отписка от события камеры (безопасно, если камера была найдена)
        CameraController cam = UnityEngine.Object.FindFirstObjectByType<CameraController>();

        if (cam != null)
        {
            cam.OnRotationEnd.RemoveListener(OnCameraRotationEnd);
        }
    }
}
