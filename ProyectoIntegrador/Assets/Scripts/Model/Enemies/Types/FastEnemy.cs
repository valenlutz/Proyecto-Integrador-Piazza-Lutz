using System;

namespace IncrementalExplosions.Model
{
    public class FastEnemy : Enemy
    {
        public override EnemyType Type => EnemyType.Fast;

        public FastEnemy(int health = 20, System.Random rng = null) : base(health, 3.2f, rng) { }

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
