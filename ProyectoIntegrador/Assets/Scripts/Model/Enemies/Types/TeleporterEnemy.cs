using System;

namespace IncrementalExplosions.Model
{
    public class TeleporterEnemy : Enemy
    {
        public const int EvasiveDistanceThreshold = 4;

        public override EnemyType Type => EnemyType.Teleporter;

        public TeleporterEnemy(int health = 55, System.Random rng = null) : base(health, 1.7f, rng) { }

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

        public override void TakeDamage(int damage, Cell cell, GameManager gameManager, bool dropCoins = true)
        {
            if (!IsAlive || IsInvulnerable || damage <= 0)
            {
                return;
            }

            base.TakeDamage(damage, cell, gameManager, dropCoins);

            if (IsAlive && gameManager != null)
            {
                Cell destination = gameManager.Board.GetRandomCellWithoutBlockingEntity(Position, RandomSource);
                if (destination != null)
                {
                    gameManager.Board.TryMoveEntity(this, destination.Coordinates, gameManager);
                }
            }
        }

        public override int GetCoinDropCount(System.Random rng) => 3;
    }
}
