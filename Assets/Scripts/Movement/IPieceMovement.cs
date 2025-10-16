using System.Collections.Generic;
using UnityEngine;

public interface IPieceMovement
{
    List<GameObject> GetAvailableTiles(Vector2Int currentPos, TileComponent[,] board);
}
