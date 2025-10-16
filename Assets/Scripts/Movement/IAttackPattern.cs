using System.Collections.Generic;
using UnityEngine;

public interface IAttackPattern
{
    List<GameObject> GetAttackableTiles(Vector2Int position, TileComponent[,] board);
}