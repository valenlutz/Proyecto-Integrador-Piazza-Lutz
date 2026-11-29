using System;

namespace IncrementalExplosions.Model
{
    public class GreedyEnemy : Enemy
    {
        public const int DefaultHealth = 30;

        public override EnemyType Type => EnemyType.Greedy;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 11;
        public override bool CanConsumeCoins => true;

        public GreedyEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.8f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new GreedyEnemy(health, rng);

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
