using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using System.Globalization;

public class DataCollector : MonoBehaviour
{
    private static DataCollector _instance;
    public static DataCollector Instance => _instance;

    private string gamesFilePath;
    private string movesFilePath;

    private int currentGameId;
    private int currentMoveId = 0;
    private int moveNumberInGame = 0;
    private string gameStartTime;

    // Статистика для текущей игры
    private List<MoveRecord> moveRecords = new List<MoveRecord>();
    private GameRecord currentGameRecord;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
        SetupFiles();
    }

    private void SetupFiles()
    {
        string directory = Application.dataPath + "/ExperimentData/";
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        gamesFilePath = directory + "Games.csv";
        movesFilePath = directory + "Moves.csv";

        // Создаем заголовки файлов если их нет
        if (!File.Exists(gamesFilePath))
        {
            File.WriteAllText(gamesFilePath,
                "gameId,datetime,whiteConfig,blackConfig,winner,totalMoves,avgNodes,avgTime,avgDepth,seed\n");
        }

        if (!File.Exists(movesFilePath))
        {
            File.WriteAllText(movesFilePath,
                "id,gameId,moveNumber,team,fromX,fromY,toX,toY,moveType,isCapture,eval,nodes,searchTime,depth,remainingStamina\n");
        }
    }

    // Начать новую партию
    public void StartGame(string whiteConfig, string blackConfig, int seed = 0)
    {
        currentGameId = System.DateTime.Now.GetHashCode();
        gameStartTime = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        moveNumberInGame = 0;
        moveRecords.Clear();

        // Если seed не передан, используем текущее состояние Random
        if (seed == 0)
        {
            seed = Random.state.GetHashCode(); // Современный способ
        }

        currentGameRecord = new GameRecord
        {
            gameId = currentGameId,
            startTime = gameStartTime,
            whiteConfig = whiteConfig,
            blackConfig = blackConfig,
            seed = seed
        };
    }

    // Записать ход
    public void RecordMove(MoveData data)
    {
        var record = new MoveRecord
        {
            id = currentMoveId++,
            gameId = currentGameId,
            moveNumber = ++moveNumberInGame,
            team = data.team,
            from = data.from,
            to = data.to,
            moveType = data.moveType,
            isCapture = data.isCapture,
            eval = data.eval,
            nodes = data.nodes,
            searchTime = data.searchTime,
            depth = data.depth,
            remainingStamina = data.remainingStamina
        };

        moveRecords.Add(record);

        // Запись в CSV сразу (опционально)
        AppendMoveToCSV(record);
    }

    public void EndGame(int winner)
    {
        if (currentGameRecord == null)
        {
            Debug.LogWarning("Attempting to end game that wasn't started");
            return;
        }

        currentGameRecord.winner = winner;
        currentGameRecord.totalMoves = moveNumberInGame;

        // Рассчитать средние значения (только если были ходы)
        if (moveRecords.Count > 0)
        {
            float totalNodes = 0, totalTime = 0, totalDepth = 0;
            foreach (var move in moveRecords)
            {
                totalNodes += move.nodes;
                totalTime += move.searchTime;
                totalDepth += move.depth;
            }

            currentGameRecord.avgNodes = totalNodes / moveRecords.Count;
            currentGameRecord.avgTime = totalTime / moveRecords.Count;
            currentGameRecord.avgDepth = totalDepth / moveRecords.Count;
        }
        else
        {
            currentGameRecord.avgNodes = 0;
            currentGameRecord.avgTime = 0;
            currentGameRecord.avgDepth = 0;
        }

        // Запись в файл Games.csv
        AppendGameToCSV(currentGameRecord);

        Debug.Log($"Game {currentGameRecord.gameId} ended. Winner: {winner}, Moves: {moveNumberInGame}");

        // Очищаем для следующей игры
        currentGameRecord = null;
        moveRecords.Clear();
    }

    public bool IsGameRecording()
    {
        return currentGameRecord != null;
    }

    private void AppendMoveToCSV(MoveRecord record)
    {
        // Форматируем числа с точкой как разделителем
        string evalStr = record.eval.ToString("F2", CultureInfo.InvariantCulture);
        string timeStr = record.searchTime.ToString("F1", CultureInfo.InvariantCulture);

        string line = $"{record.id},{record.gameId},{record.moveNumber},{record.team}," +
                      $"{record.from.x},{record.from.y},{record.to.x},{record.to.y}," +
                      $"{record.moveType},{record.isCapture.ToString().ToLower()}," +
                      $"{evalStr},{record.nodes},{timeStr},{record.depth},{record.remainingStamina}\n";

        File.AppendAllText(movesFilePath, line, Encoding.UTF8);
    }

    private void AppendGameToCSV(GameRecord record)
    {
        string avgNodesStr = record.avgNodes.ToString("F0", CultureInfo.InvariantCulture);
        string avgTimeStr = record.avgTime.ToString("F1", CultureInfo.InvariantCulture);
        string avgDepthStr = record.avgDepth.ToString("F1", CultureInfo.InvariantCulture);

        string line = $"{record.gameId},{record.startTime},{record.whiteConfig},{record.blackConfig}," +
                      $"{record.winner},{record.totalMoves},{avgNodesStr},{avgTimeStr}," +
                      $"{avgDepthStr},{record.seed}\n";

        File.AppendAllText(gamesFilePath, line, Encoding.UTF8);
    }

    // В DataCollector добавьте:
    public void ResetForNewGame()
    {
        currentGameRecord = null;
        moveRecords.Clear();
        moveNumberInGame = 0;
    }

    void OnDestroy()
    {
        // Если игра была начата, но не завершена - завершаем ее
        if (currentGameRecord != null)
        {
            EndGame(-1); // -1 = игра прервана
        }
    }

    void OnApplicationQuit()
    {
        // Тоже при выходе из игры
        if (currentGameRecord != null)
        {
            EndGame(-1);
        }
    }

    // Классы для данных
    public class MoveData
    {
        public int team;
        public Vector2Int from;
        public Vector2Int to;
        public GameMove.MoveType moveType;
        public bool isCapture;
        public float eval;
        public int nodes;
        public float searchTime;
        public int depth;
        public int remainingStamina;
    }

    private class MoveRecord
    {
        public int id;
        public int gameId;
        public int moveNumber;
        public int team;
        public Vector2Int from;
        public Vector2Int to;
        public GameMove.MoveType moveType;
        public bool isCapture;
        public float eval;
        public int nodes;
        public float searchTime;
        public int depth;
        public int remainingStamina;
    }

    private class GameRecord
    {
        public int gameId;
        public string startTime;
        public string whiteConfig;
        public string blackConfig;
        public int winner;
        public int totalMoves;
        public float avgNodes;
        public float avgTime;
        public float avgDepth;
        public int seed;
    }
}