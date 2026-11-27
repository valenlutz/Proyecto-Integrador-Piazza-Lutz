using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Infrastructure
{
    public static class GridPosExtensions
    {
        public static Vector2Int ToVector2Int(this GridPos pos) => new Vector2Int(pos.x, pos.y);
        public static GridPos ToGridPos(this Vector2Int pos) => new GridPos(pos.x, pos.y);
    }
}
