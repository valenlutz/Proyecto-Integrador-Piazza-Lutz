using System;

namespace IncrementalExplosions.Model
{
    public class GreedyEnemy : Enemy
    {
        public override EnemyType Type => EnemyType.Greedy;
        public override bool CanConsumeCoins => true;

        public GreedyEnemy(int health = 30, System.Random rng = null) : base(health, 1.8f, rng) { }

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            Coin nearestCoin = FindNearestEntity<Coin>(gameManager.Board);
            if (nearestCoin != null)
            {
                StepTowards(nearestCoin.Position, gameManager);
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
