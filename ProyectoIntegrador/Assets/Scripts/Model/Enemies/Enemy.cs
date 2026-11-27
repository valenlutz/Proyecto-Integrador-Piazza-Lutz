using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public abstract class Enemy : Entity
    {
        protected const float TimerEpsilon = 1e-5f;

        protected static readonly Vector2Int[] CardinalDirections =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        protected virtual float BaseSilverChance => 0.20f;
        protected virtual float BaseGoldChance => 0.05f;

        public virtual EnemyType Type => EnemyType.Basic;
        public int Health { get; protected set; }
        public int MaxHealth { get; protected set; }
        public float Speed { get; protected set; }
        public bool IsAlive => Health > 0;
        public bool IsInvisible { get; protected set; }
        public bool IsInvulnerable => IsInvisible;
        public float MoveTimerValue => MoveTimer;

        protected float MoveTimer { get; set; }
        protected System.Random RandomSource { get; }

        public override int Precedence => 2;
        public override bool BlocksMovement => true;

        protected Enemy(int health, float speed, System.Random rng = null)
        {
            Health = health;
            MaxHealth = health;
            Speed = speed;
            RandomSource = rng ?? new System.Random();
            entryRule = new SolidBodyEntryRule();
        }

        public virtual void Tick(float deltaTime, GameManager gameManager)
        {
            if (!IsAlive || Speed <= 0f)
            {
                return;
            }

            float dt = deltaTime < 0f ? 0f : deltaTime;
            MoveTimer += dt;

            float moveInterval = 1f / Speed;
            while (MoveTimer + TimerEpsilon >= moveInterval && IsAlive)
            {
                MoveTimer -= moveInterval;
                if (MoveTimer < 0f)
                {
                    MoveTimer = 0f;
                }

                Behaviour(gameManager);
            }
        }

        public virtual void OnSpawned(GameManager gameManager) { }

        public virtual void OnPlayerMoved(Vector2Int playerDirection, GameManager gameManager) { }

        public virtual void ApplySpawnVariation(System.Random rng = null)
        {
            System.Random random = rng ?? RandomSource;
            float multiplier = 1f + ((float)random.NextDouble() * 2f - 1f) * GameBalanceConfig.EnemySpeedJitter;
            Speed = Mathf.Max(0.05f, Speed * multiplier);
            MoveTimer = (float)random.NextDouble() * (1f / Speed);
        }

        protected virtual void OnMoved(GameManager gameManager) { }

        public virtual int GetCoinDropCount(System.Random rng) => 1;

        public virtual CoinType RollCoinType(int luckLevel, System.Random rng)
        {
            System.Random random = rng ?? RandomSource;
            if (random.NextDouble() < 0.01)
            {
                return CoinType.GoldenTicket;
            }

            double roll = random.NextDouble();
            CoinType baseTier;
            if (roll < BaseGoldChance)
            {
                baseTier = CoinType.Gold;
            }
            else if (roll < BaseGoldChance + BaseSilverChance)
            {
                baseTier = CoinType.Silver;
            }
            else
            {
                baseTier = CoinType.Bronze;
            }

            float upgradeChance = Mathf.Max(0, luckLevel) * 0.04f;
            if (upgradeChance > 0f && baseTier != CoinType.Gold && random.NextDouble() < upgradeChance)
            {
                baseTier = baseTier == CoinType.Bronze ? CoinType.Silver : CoinType.Gold;
            }

            return baseTier;
        }

        public virtual int TakeDamage(int damage, Cell cell, ICombatEventSink eventSink, bool dropCoins = true)
        {
            if (!IsAlive || IsInvulnerable || damage <= 0)
            {
                return 0;
            }

            int dealt = Math.Min(Health, damage);
            Health -= damage;
            if (Health <= 0)
            {
                Die(cell, eventSink, dropCoins);
            }

            return dealt;
        }

        protected virtual void Die(Cell cell, ICombatEventSink eventSink, bool dropCoins)
        {
            cell?.RemoveEntity(this);
            eventSink?.OnEnemyKilled(this, dropCoins);
        }

        public abstract void Behaviour(GameManager gameManager);

        protected List<Vector2Int> GetValidCardinalMoves(Board board)
        {
            var validMoves = new List<Vector2Int>(4);
            if (board == null)
            {
                return validMoves;
            }

            foreach (Vector2Int dir in CardinalDirections)
            {
                Vector2Int candidate = Position + dir;
                if (board.IsInside(candidate) && board.GetCell(candidate).CanEnter(this))
                {
                    validMoves.Add(candidate);
                }
            }

            return validMoves;
        }

        protected bool TryMoveTo(Vector2Int targetPos, GameManager gameManager)
        {
            if (gameManager == null || !gameManager.Board.TryMoveEntity(this, targetPos, gameManager))
            {
                return false;
            }

            OnMoved(gameManager);
            return true;
        }

        protected bool TryMoveRandomly(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return false;
            }

            List<Vector2Int> moves = GetValidCardinalMoves(gameManager.Board);
            if (moves.Count == 0)
            {
                return false;
            }

            Vector2Int target = moves[RandomSource.Next(moves.Count)];
            return TryMoveTo(target, gameManager);
        }

        protected static int GetManhattanDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        }

        protected T FindNearestEntity<T>(Board board, Func<T, bool> predicate = null) where T : Entity
        {
            if (board == null)
            {
                return null;
            }

            T nearest = null;
            int bestDistance = int.MaxValue;

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    Cell cell = board.GetCell(x, y);
                    foreach (Entity entity in cell.Entities)
                    {
                        if (entity is T candidate && (predicate == null || predicate(candidate)))
                        {
                            int distance = GetManhattanDistance(Position, candidate.Position);
                            if (distance < bestDistance)
                            {
                                bestDistance = distance;
                                nearest = candidate;
                            }
                        }
                    }
                }
            }

            return nearest;
        }

        protected bool StepTowards(Vector2Int targetPos, GameManager gameManager)
        {
            return TryMoveByDistance(targetPos, gameManager, minimizeDistance: true);
        }

        protected bool StepAwayFrom(Vector2Int threatPos, GameManager gameManager)
        {
            return TryMoveByDistance(threatPos, gameManager, minimizeDistance: false);
        }

        private bool TryMoveByDistance(Vector2Int referencePos, GameManager gameManager, bool minimizeDistance)
        {
            if (gameManager == null)
            {
                return false;
            }

            List<Vector2Int> moves = GetValidCardinalMoves(gameManager.Board);
            if (moves.Count == 0)
            {
                return false;
            }

            int bestScore = minimizeDistance ? int.MaxValue : int.MinValue;
            var bestMoves = new List<Vector2Int>(4);

            foreach (Vector2Int candidate in moves)
            {
                int distance = GetManhattanDistance(candidate, referencePos);
                bool isBetter = minimizeDistance ? distance < bestScore : distance > bestScore;
                if (isBetter)
                {
                    bestScore = distance;
                    bestMoves.Clear();
                    bestMoves.Add(candidate);
                }
                else if (distance == bestScore)
                {
                    bestMoves.Add(candidate);
                }
            }

            Vector2Int chosen = bestMoves[RandomSource.Next(bestMoves.Count)];
            return TryMoveTo(chosen, gameManager);
        }
    }
}
