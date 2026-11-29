using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class ImmolatorEnemy : Enemy
    {
        public const int DefaultHealth = 40;
        public const float DefaultDetonationTime = 5.0f;
        public const int DetonationRadius = 2;

        public override EnemyType Type => EnemyType.Immolator;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 36;
        public float DetonationTimeRemaining { get; private set; } = DefaultDetonationTime;

        public ImmolatorEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.5f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new ImmolatorEnemy(health, rng);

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
            DetonationTimeRemaining = Math.Max(0f, DetonationTimeRemaining - dt);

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

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitImmolatorEnemy(this);

        private void Detonate(GameManager gameManager)
        {
            if (gameManager == null)
            {
                Health = 0;
                return;
            }

            Board board = gameManager.Board;
            GridPos center = Position;
            List<GridPos> affectedCells = board.GetCrossCells(center, DetonationRadius);

            foreach (GridPos pos in affectedCells)
            {
                Cell cell = board.GetCell(pos);

                Enemy other = cell.GetEntity<Enemy>();
                if (other != null && other != this && other.IsAlive)
                {
                    other.TakeDamage(Math.Max(other.Health, other.MaxHealth), cell, gameManager, dropCoins: false);
                }

                ExplosionCollision.DestroyBrittleCoinIfPresent(cell, gameManager);
            }

            Cell selfCell = board.IsInside(center) ? board.GetCell(center) : null;
            Health = 0;
            Die(selfCell, gameManager, dropCoins: false);
            gameManager.NotifyImmolatorDetonated(affectedCells);
        }
    }
}
