using System;

namespace IncrementalExplosions.Model
{
    public class BasicEnemy : Enemy
    {
        public const int DefaultHealth = 20;

        public override EnemyType Type => EnemyType.Basic;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 1;
        public override bool IsDefaultFallback => true;

        public BasicEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.2f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new BasicEnemy(health, rng);

        public override void Behaviour(GameManager gameManager)
        {
            TryMoveRandomly(gameManager);
        }
    }
}
