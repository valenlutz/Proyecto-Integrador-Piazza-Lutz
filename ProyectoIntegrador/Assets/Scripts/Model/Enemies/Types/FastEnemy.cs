using System;

namespace IncrementalExplosions.Model
{
    public class FastEnemy : Enemy
    {
        public const int DefaultHealth = 20;

        public override EnemyType Type => EnemyType.Fast;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 26;

        public FastEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 3.2f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new FastEnemy(health, rng);

        public override void Behaviour(GameManager gameManager)
        {
            TryMoveRandomly(gameManager);
        }

        public override int GetCoinDropCount(System.Random rng)
        {
            return (rng ?? RandomSource).Next(1, 3);
        }
    }
}
