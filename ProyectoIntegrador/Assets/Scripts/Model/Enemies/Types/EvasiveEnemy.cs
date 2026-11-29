using System;

namespace IncrementalExplosions.Model
{
    public class EvasiveEnemy : Enemy
    {
        public const int DefaultHealth = 30;
        public const int FleeDistanceThreshold = 6;

        public override EnemyType Type => EnemyType.Evasive;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 6;

        public EvasiveEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.8f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new EvasiveEnemy(health, rng);

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            int distanceToPlayer = GetManhattanDistance(Position, gameManager.Player.Position);
            if (distanceToPlayer <= FleeDistanceThreshold)
            {
                StepAwayFrom(gameManager.Player.Position, gameManager);
                return;
            }

            TryMoveRandomly(gameManager);
        }

        public override int GetCoinDropCount(System.Random rng)
        {
            return (rng ?? RandomSource).Next(1, 3);
        }
    }
}
