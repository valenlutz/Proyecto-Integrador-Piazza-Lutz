using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class Board
    {
        public const int DefaultWidth = GameBalanceConfig.BoardWidth;
        public const int DefaultHeight = GameBalanceConfig.BoardHeight;

        private readonly Cell[,] cells;

        public int Width { get; }
        public int Height { get; }

        public Board(int width = DefaultWidth, int height = DefaultHeight)
        {
            Width = width;
            Height = height;
            cells = new Cell[width, height];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    cells[x, y] = new Cell(x, y);
                }
            }
        }

        public bool IsInside(Vector2Int pos)
        {
            return pos.x >= 0 && pos.x < Width && pos.y >= 0 && pos.y < Height;
        }

        public Cell GetCell(Vector2Int pos)
        {
            int x = Mathf.Clamp(pos.x, 0, Width - 1);
            int y = Mathf.Clamp(pos.y, 0, Height - 1);
            return cells[x, y];
        }

        public Cell GetCell(int x, int y)
        {
            return GetCell(new Vector2Int(x, y));
        }

        public bool TryMoveEntity(Entity entity, Vector2Int targetPos, GameManager gameManager)
        {
            if (entity == null || !IsInside(targetPos))
            {
                return false;
            }

            Cell currentCell = GetCell(entity.Position);
            Cell targetCell = GetCell(targetPos);

            if (currentCell == targetCell || !targetCell.CanEnter(entity))
            {
                return false;
            }

            currentCell.RemoveEntity(entity);
            targetCell.AddEntity(entity, gameManager);
            return true;
        }

        public void SpawnEntity(Entity entity, Vector2Int pos, GameManager gameManager)
        {
            if (entity == null || !IsInside(pos))
            {
                return;
            }

            Cell cell = GetCell(pos);

            if (entity is Coin newCoin)
            {
                Coin existingCoin = cell.GetEntity<Coin>();
                if (existingCoin != null)
                {
                    existingCoin.AddValue(newCoin.Value);
                    return;
                }
            }

            cell.AddEntity(entity, gameManager);
        }

        public void RemoveEntity(Entity entity)
        {
            if (entity == null || !IsInside(entity.Position))
            {
                return;
            }

            GetCell(entity.Position).RemoveEntity(entity);
        }

        public void Clear()
        {
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    cells[x, y].Clear();
                }
            }
        }
    }
}
