using System;

namespace IncrementalExplosions.Model
{
    public class TeleporterEnemy : Enemy
    {
        public const int DefaultHealth = 55;
        public const int EvasiveDistanceThreshold = 4;
        public const float TeleportAppearDuration = 0.45f;

        public override EnemyType Type => EnemyType.Teleporter;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 46;
        public float TeleportAppearRemaining { get; private set; }

        public TeleporterEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.7f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new TeleporterEnemy(health, rng);

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            int distanceToPlayer = GetManhattanDistance(Position, gameManager.Player.Position);
            if (distanceToPlayer <= EvasiveDistanceThreshold)
            {
                StepAwayFrom(gameManager.Player.Position, gameManager);
                return;
            }

            TryMoveRandomly(gameManager);
        }

        public override void Tick(float deltaTime, GameManager gameManager)
        {
            if (!IsAlive)
            {
                return;
            }

            float dt = deltaTime < 0f ? 0f : deltaTime;
            if (TeleportAppearRemaining > 0f)
            {
                TeleportAppearRemaining = Math.Max(0f, TeleportAppearRemaining - dt);
            }

            base.Tick(dt, gameManager);
        }

        public override int TakeDamage(int damage, Cell cell, ICombatEventSink eventSink, bool dropCoins = true)
        {
            int dealt = base.TakeDamage(damage, cell, eventSink, dropCoins);
            if (dealt <= 0)
            {
                return 0;
            }

            if (IsAlive && eventSink?.Board != null)
            {
                Cell destination = eventSink.Board.GetRandomCellWithoutBlockingEntity(Position, RandomSource);
                if (destination != null && eventSink.Board.TryMoveEntity(this, destination.Coordinates, eventSink))
                {
                    TeleportAppearRemaining = TeleportAppearDuration;
                }
            }

            return dealt;
        }

        public override int GetCoinDropCount(System.Random rng) => 3;

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitTeleporterEnemy(this);
    }
}
