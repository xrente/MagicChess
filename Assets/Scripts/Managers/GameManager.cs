using UnityEngine;
using UnityEngine.SceneManagement; // если нужен перезапуск

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public bool gameOver = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
            Destroy(gameObject);
        else
            Instance = this;
    }

    public void EndGame(int loserTeam)
    {
        if (gameOver) return;
        gameOver = true;

        string winner = loserTeam == 0 ? "Чёрные" : "Белые";

        int winner2 = 1 - loserTeam; // Противоположная команда
        Debug.Log($"King captured! Winner: team {winner2}");

        DataCollector.Instance?.EndGame(winner2);


        // Блокируем ввод (переход в пассивный режим)
        Time.timeScale = 0;

        // Можно показать UI
        UIManager.Instance.ShowGameOver(winner);
    }

    public bool IsGameOver()
    {
        return gameOver;
    }

    public void RestartGame()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ResetGame()
    {
        // Удалить всех врагов и союзников
        foreach (var piece in FindObjectsByType<PieceComponent>(FindObjectsSortMode.None))
        {
            Destroy(piece.gameObject);
        }

        // Очистить доску
        var tiles = FindObjectsByType<TileComponent>(FindObjectsSortMode.None);
        foreach (var tile in tiles)
        {
            tile.ClearTile(); // Ты должен реализовать ClearTile()
        }

        // Сброс хода
        FindFirstObjectByType<TurnManager>()?.ResetTurn();

        // Сброс UI
        FindFirstObjectByType<UIManager>()?.ResetUI();

        // Сброс лога
        FindFirstObjectByType<LoggerManager>()?.Clear();
    }
}
