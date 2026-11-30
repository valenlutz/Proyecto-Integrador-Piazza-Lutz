using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public abstract class Enemy : Entity
    {
        protected const float TimerEpsilon = 1e-5f;

        protected static readonly GridPos[] CardinalDirections =
        {
            GridPos.up,
            GridPos.down,
            GridPos.left,
            GridPos.right
        };

        protected virtual float BaseSilverChance => 0.20f;
        protected virtual float BaseGoldChance => 0.05f;

        public abstract EnemyType Type { get; }
        public abstract int BaseHealth { get; }
        public abstract int UnlockRound { get; }
        public virtual bool IsDefaultFallback => false;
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

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitEnemy(this);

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

        public virtual void OnPlayerMoved(GridPos playerDirection, GameManager gameManager) { }

        public virtual void ApplySpawnVariation(System.Random rng = null)
        {
            System.Random random = rng ?? RandomSource;
            float multiplier = 1f + ((float)random.NextDouble() * 2f - 1f) * GameBalanceConfig.EnemySpeedJitter;
            Speed = Math.Max(0.05f, Speed * multiplier);
            MoveTimer = (float)random.NextDouble() * (1f / Speed);
        }

        protected virtual void OnMoved(GameManager gameManager) { }

        public virtual int GetCoinDropCount(System.Random rng) => 1;

        public virtual CoinType RollCoinType(int luckLevel, System.Random rng)
        {
            System.Random random = rng ?? RandomSource;
            if (random.NextDouble() < 0.01)
            {
                return GoldenTicketCoinTier.Instance.Type;
            }

            double roll = random.NextDouble();
            CoinTier baseTier;
            if (roll < BaseGoldChance)
            {
                baseTier = GoldCoinTier.Instance;
            }
            else if (roll < BaseGoldChance + BaseSilverChance)
            {
                baseTier = SilverCoinTier.Instance;
            }
            else
            {
                baseTier = BronzeCoinTier.Instance;
            }

            float upgradeChance = Math.Max(0, luckLevel) * 0.04f;
            if (upgradeChance > 0f && baseTier.CanUpgradeByLuck && random.NextDouble() < upgradeChance)
            {
                baseTier = baseTier.Upgrade();
            }

            return baseTier.Type;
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
        public abstract Enemy Create(int health, System.Random rng = null);

        protected List<GridPos> GetValidCardinalMoves(Board board)
        {
            var validMoves = new List<GridPos>(4);
            if (board == null)
            {
                return validMoves;
            }

            foreach (GridPos dir in CardinalDirections)
            {
                GridPos candidate = Position + dir;
                if (board.IsInside(candidate) && board.GetCell(candidate).CanEnter(this))
                {
                    validMoves.Add(candidate);
                }
            }

            return validMoves;
        }

        protected bool TryMoveTo(GridPos targetPos, GameManager gameManager)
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

            List<GridPos> moves = GetValidCardinalMoves(gameManager.Board);
            if (moves.Count == 0)
            {
                return false;
            }

            GridPos target = moves[RandomSource.Next(moves.Count)];
            return TryMoveTo(target, gameManager);
        }

        protected static int GetManhattanDistance(GridPos a, GridPos b)
        {
            return Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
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

        protected bool StepTowards(GridPos targetPos, GameManager gameManager)
        {
            return TryMoveByDistance(targetPos, gameManager, minimizeDistance: true);
        }

        protected bool StepAwayFrom(GridPos threatPos, GameManager gameManager)
        {
            return TryMoveByDistance(threatPos, gameManager, minimizeDistance: false);
        }

        private bool TryMoveByDistance(GridPos referencePos, GameManager gameManager, bool minimizeDistance)
        {
            if (gameManager == null)
            {
                return false;
            }

            List<GridPos> moves = GetValidCardinalMoves(gameManager.Board);
            if (moves.Count == 0)
            {
                return false;
            }

            int bestScore = minimizeDistance ? int.MaxValue : int.MinValue;
            var bestMoves = new List<GridPos>(4);

            foreach (GridPos candidate in moves)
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

            GridPos chosen = bestMoves[RandomSource.Next(bestMoves.Count)];
            return TryMoveTo(chosen, gameManager);
        }
    }
}
