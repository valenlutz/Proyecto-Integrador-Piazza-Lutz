using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class ExplosionSystem : IExplosionSystem
    {
        private static readonly Vector2Int[] CardinalDirections =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private readonly List<Explosion> activeExplosions = new List<Explosion>();
        private readonly System.Random rng;

        public IReadOnlyList<Explosion> ActiveExplosions => activeExplosions;
        public bool HasActiveExplosions => activeExplosions.Count > 0;

        public ExplosionSystem(System.Random rng = null)
        {
            this.rng = rng ?? new System.Random();
        }

        public void Clear()
        {
            activeExplosions.Clear();
        }

        public void Tick(float dt, Board board)
        {
            for (int i = activeExplosions.Count - 1; i >= 0; i--)
            {
                Explosion explosion = activeExplosions[i];
                explosion.Tick(dt);
                if (explosion.IsExpired)
                {
                    board?.RemoveEntity(explosion);
                    activeExplosions.RemoveAt(i);
                }
            }
        }

        public List<Vector2Int> TriggerCrossExplosion(
            Board board,
            Player player,
            GameManager gameManager,
            out bool isCritical)
        {
            var affectedCells = new List<Vector2Int>();
            if (board == null || player == null)
            {
                isCritical = false;
                return affectedCells;
            }

            Vector2Int center = player.Position;
            isCritical = rng.NextDouble() < PlayerStatsCalculator.CalculateCritChance(player.LuckLevel);
            int damage = isCritical ? player.ExplosionDamage * 2 : player.ExplosionDamage;

            SpawnExplosionAt(board, center, damage, isCritical, affectedCells, gameManager);

            foreach (Vector2Int dir in CardinalDirections)
            {
                for (int step = 1; step <= player.ExplosionRadius; step++)
                {
                    Vector2Int targetPos = center + dir * step;
                    if (!board.IsInside(targetPos))
                    {
                        break;
                    }

                    SpawnExplosionAt(board, targetPos, damage, isCritical, affectedCells, gameManager);
                }
            }

            return affectedCells;
        }

        private void SpawnExplosionAt(
            Board board,
            Vector2Int pos,
            int damage,
            bool isCritical,
            List<Vector2Int> affectedCells,
            GameManager gameManager)
        {
            if (!board.IsInside(pos))
            {
                return;
            }

            var explosion = new Explosion(damage, GameBalanceConfig.ExplosionDuration, isCritical);
            activeExplosions.Add(explosion);
            board.SpawnEntity(explosion, pos, gameManager);
            affectedCells.Add(pos);
        }
    }
}
