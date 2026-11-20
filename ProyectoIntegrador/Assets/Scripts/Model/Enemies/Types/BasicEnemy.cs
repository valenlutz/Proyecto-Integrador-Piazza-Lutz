using System;

namespace IncrementalExplosions.Model
{
    public class BasicEnemy : Enemy
    {
        public override EnemyType Type => EnemyType.Basic;

        public BasicEnemy(int health = 20, System.Random rng = null) : base(health, 1.2f, rng) { }

        public override void Behaviour(GameManager gameManager)
        {
            TryMoveRandomly(gameManager);
        }
    }
}
