using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class Board
    {
        public const int DefaultWidth = GameBalanceConfig.BoardWidth;
        public const int DefaultHeight = GameBalanceConfig.BoardHeight;

        private readonly Cell[,] cells;
        private readonly System.Random fallbackRandom = new System.Random();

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

        public bool TryMoveEntity(Entity entity, Vector2Int targetPos, ICombatEventSink eventSink)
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
            targetCell.AddEntity(entity, eventSink);
            return true;
        }

        public void SpawnEntity(Entity entity, Vector2Int pos, ICombatEventSink eventSink)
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

            cell.AddEntity(entity, eventSink);
        }

        public List<Vector2Int> GetCrossCells(Vector2Int center, int radius)
        {
            var affected = new List<Vector2Int>();
            if (IsInside(center))
            {
                affected.Add(center);
            }

            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            foreach (Vector2Int dir in dirs)
            {
                for (int step = 1; step <= radius; step++)
                {
                    Vector2Int targetPos = center + dir * step;
                    if (!IsInside(targetPos))
                    {
                        break;
                    }

                    affected.Add(targetPos);
                }
            }

            return affected;
        }

        public void RemoveEntity(Entity entity)
        {
            if (entity == null || !IsInside(entity.Position))
            {
                return;
            }

            GetCell(entity.Position).RemoveEntity(entity);
        }

        public List<Cell> GetAdjacentValidCellsForEnemy(Vector2Int origin)
        {
            var valid = new List<Cell>(4);
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            foreach (Vector2Int dir in dirs)
            {
                Vector2Int pos = origin + dir;
                if (IsInside(pos))
                {
                    Cell cell = cells[pos.x, pos.y];
                    if (!cell.HasBlockingEntity())
                    {
                        valid.Add(cell);
                    }
                }
            }

            return valid;
        }

        public Cell GetRandomCellWithoutBlockingEntity(Vector2Int? excludePos = null, System.Random rng = null)
        {
            var candidates = new List<Cell>();

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (excludePos.HasValue && excludePos.Value.x == x && excludePos.Value.y == y)
                    {
                        continue;
                    }

                    Cell cell = cells[x, y];
                    if (!cell.HasBlockingEntity())
                    {
                        candidates.Add(cell);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            System.Random random = rng ?? fallbackRandom;
            return candidates[random.Next(candidates.Count)];
        }

        public Cell GetRandomCoinDropCell(Vector2Int origin, System.Random rng = null)
        {
            var preferredNoCoinNoPlayer = new List<Cell>();
            var noCoin = new List<Cell>();
            var allValid = new List<Cell>();

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    Vector2Int pos = new Vector2Int(origin.x + dx, origin.y + dy);
                    if (!IsInside(pos))
                    {
                        continue;
                    }

                    Cell cell = cells[pos.x, pos.y];
                    allValid.Add(cell);

                    if (cell.GetEntity<Coin>() == null)
                    {
                        noCoin.Add(cell);
                        if (cell.GetEntity<Player>() == null)
                        {
                            preferredNoCoinNoPlayer.Add(cell);
                        }
                    }
                }
            }

            List<Cell> pool = preferredNoCoinNoPlayer.Count > 0
                ? preferredNoCoinNoPlayer
                : (noCoin.Count > 0 ? noCoin : allValid);

            if (pool.Count == 0)
            {
                return null;
            }

            System.Random random = rng ?? fallbackRandom;
            return pool[random.Next(pool.Count)];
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
