using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BoardManager : MonoBehaviour
{
    public static BoardManager Instance;

    public GameObject tilePrefab;
    public TileComponent[,] board = new TileComponent[8, 8];
    public int boardSize = 8;
    public float tileSize = 1.1f;

    private List<GameObject> allPieces = new();

    void Awake()
    {
        Instance = this;
    }

    public void StartMatch()
    {
        GenerateBoard();
        GeneratePieces();
    }

    public TileComponent FindTileByPosition(Vector2Int position)
    {
        if (position.x >= 0 && position.x < boardSize &&
            position.y >= 0 && position.y < boardSize)
        {
            return board[position.x, position.y];
        }
        return null;
    }

    void SpawnAndPlacePiece(PieceType type, int x, int z, bool isWhite)
    {
        float yOffset = 0.5f;
        Vector3 position = BoardToWorld(x, z, yOffset);

        // Получаем PieceDataSO из DeckManager
        PieceDataSO pieceData = DeckManager.Instance.GetPieceData(type, isWhite);
        if (pieceData == null)
        {
            Debug.LogWarning($"Фигура {type} не найдена в {(isWhite ? "белой" : "чёрной")} колоде.");
            return;
        }

        GameObject piece = Instantiate(pieceData.prefab, position, Quaternion.identity, transform);
        allPieces.Add(piece);

        // Поворот для чёрных
        if (!isWhite)
            piece.transform.rotation = Quaternion.Euler(0, 180f, 0f);

        // Установка компонентов
        PieceComponent pc = piece.GetComponent<PieceComponent>();
        if (pc != null)
        {
            pc.SetData(pieceData);
            pc.SetTeam(isWhite ? 0 : 1);
            pc.SetPosition(position, tileSize);

            // Связываем клетку и фигуру — безопасно, вычислив индексы из позиции (или просто использовать x,z)
            Vector2Int gridPos = WorldToBoard(position); // или new Vector2Int(x, z);
            if (gridPos.x >= 0 && gridPos.x < boardSize && gridPos.y >= 0 && gridPos.y < boardSize)
            {
                TileComponent tile = board[gridPos.x, gridPos.y];
                tile.currentPiece = piece;

                // Обновим pc.boardPosition на корректные индексы (чтобы pc имел правильные значения)
                pc.boardPosition = gridPos;
            }
            else
            {
                Debug.LogError($"SpawnAndPlacePiece: computed gridPos {gridPos} out of range for piece {type} at world pos {position}. x,z params: {x},{z}");
            }
        }
    }

    void GeneratePieces()
    {
        for (int x = 0; x < boardSize; x++)
        {
            // Белые фигуры
            SpawnAndPlacePiece(PieceType.Pawn, x, 1, true);
            SpawnAndPlacePiece(GetBackRowType(x), x, 0, true);

            // Чёрные фигуры
            SpawnAndPlacePiece(PieceType.Pawn, x, 6, false);
            SpawnAndPlacePiece(GetBackRowType(x), x, 7, false);
        }
    }

    PieceType GetBackRowType(int x)
    {
        return x switch
        {
            0 => PieceType.Rook,
            1 => PieceType.Knight,
            2 => PieceType.Bishop,
            3 => PieceType.Queen,
            4 => PieceType.King,
            5 => PieceType.Bishop,
            6 => PieceType.Knight,
            7 => PieceType.Rook,
            _ => PieceType.Pawn
        };
    }

    public List<GameObject> GetAllPiecesForTeam(int team)
    {
        // Например:
        return allPieces.Where(p => p != null && p.GetComponent<PieceComponent>()?.team == team).ToList();
    }

    void GenerateBoard()
    {
        for (int x = 0; x < boardSize; x++)
        {
            for (int z = 0; z < boardSize; z++)
            {
                Vector3 position = BoardToWorld(x, z, 0f);
                GameObject tileObj = Instantiate(tilePrefab, position, Quaternion.identity, transform);

                // Чередование цветов
                Renderer rend = tileObj.GetComponent<Renderer>();
                rend.material.color = (x + z) % 2 == 0 ? Color.black : Color.white;

                // Установка позиции
                TileComponent tile = tileObj.GetComponent<TileComponent>();
                tile.boardPosition = new Vector2Int(x, z);
                tile.currentPiece = null;  // Очищаем ссылку на фигуру

                board[x, z] = tile;
            }
        }

        // Установка в PieceMover
        PieceMover_NewInput mover = PieceMover_NewInput.FindFirstObjectByType<PieceMover_NewInput>();
        if (mover != null)
        {
            mover.board = board;
        }
    }

    public Vector2Int WorldToBoard(Vector3 worldPos)
    {
        int xi = Mathf.FloorToInt(worldPos.x / tileSize);
        int zi = Mathf.FloorToInt(worldPos.z / tileSize);
        return new Vector2Int(xi, zi);
    }

    public Vector3 BoardToWorld(int x, int z, float y = 0f)
    {
        return new Vector3(x * tileSize + tileSize * 0.5f, y, z * tileSize + tileSize * 0.5f);
    }
}