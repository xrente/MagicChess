using UnityEngine;

public class TileComponent : MonoBehaviour
{
    public Vector2Int boardPosition; // позиция на доске
    public GameObject currentPiece; // текущая фигура на клетке (если есть)

    public void ClearTile()
    {
        currentPiece = null;
        // Можно также сбросить визуальные маркеры, если есть
    }
}
