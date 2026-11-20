using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class ImmolatorEnemy : Enemy
    {
        public const float DefaultDetonationTime = 5.0f;
        public const int DetonationRadius = 2;

        public override EnemyType Type => EnemyType.Immolator;
        public float DetonationTimeRemaining { get; private set; } = DefaultDetonationTime;

        public ImmolatorEnemy(int health = 40, System.Random rng = null) : base(health, 1.5f, rng) { }

        public override void ApplySpawnVariation(System.Random rng = null)
        {
            System.Random random = rng ?? RandomSource;
            base.ApplySpawnVariation(random);
            DetonationTimeRemaining = 4.2f + (float)random.NextDouble() * 1.6f;
        }

        public override void Tick(float deltaTime, GameManager gameManager)
        {
            if (!IsAlive)
            {
                return;
            }

            float dt = deltaTime < 0f ? 0f : deltaTime;
            DetonationTimeRemaining = Mathf.Max(0f, DetonationTimeRemaining - dt);

            if (DetonationTimeRemaining <= TimerEpsilon)
            {
                DetonationTimeRemaining = 0f;
                Detonate(gameManager);
                return;
            }

            base.Tick(dt, gameManager);
        }

        public override void Behaviour(GameManager gameManager)
        {
            TryMoveRandomly(gameManager);
        }

        public override int GetCoinDropCount(System.Random rng) => 2;

        private void Detonate(GameManager gameManager)
        {
            if (gameManager == null)
            {
                Health = 0;
                return;
            }

            Board board = gameManager.Board;
            var affectedCells = new List<Vector2Int>();
            Vector2Int center = Position;

            if (board.IsInside(center))
            {
                affectedCells.Add(center);
            }

            foreach (Vector2Int dir in CardinalDirections)
            {
                for (int step = 1; step <= DetonationRadius; step++)
                {
                    Vector2Int targetPos = center + dir * step;
                    if (!board.IsInside(targetPos))
                    {
                        break;
                    }

                    affectedCells.Add(targetPos);
                }
            }

            foreach (Vector2Int pos in affectedCells)
            {
                Cell cell = board.GetCell(pos);

                Enemy other = cell.GetEntity<Enemy>();
                if (other != null && other != this && other.IsAlive)
                {
                    other.TakeDamage(Mathf.Max(other.Health, other.MaxHealth), cell, gameManager, dropCoins: false);
                }

                Coin coin = cell.GetEntity<Coin>();
                if (coin != null && coin.IsDestructibleByExplosion)
                {
                    cell.RemoveEntity(coin);
                    gameManager.OnCoinDestroyed(coin);
                }
            }

            Cell selfCell = board.IsInside(center) ? board.GetCell(center) : null;
            Health = 0;
            Die(selfCell, gameManager, dropCoins: false);
            gameManager.NotifyImmolatorDetonated(affectedCells);
        }
    }
}
