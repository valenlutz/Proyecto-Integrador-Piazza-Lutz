using System;

namespace IncrementalExplosions.Model
{
    public class TankEnemy : Enemy
    {
        public const int DefaultHealth = 90;

        protected override float BaseSilverChance => 0.45f;
        protected override float BaseGoldChance => 0.30f;

        public override EnemyType Type => EnemyType.Tank;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 16;

        public TankEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 0.7f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new TankEnemy(health, rng);

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            GridPos center = new GridPos(gameManager.Board.Width / 2, gameManager.Board.Height / 2);
            if (Position != center && RandomSource.NextDouble() < 0.5)
            {
                if (StepTowards(center, gameManager))
                {
                    return;
                }
            }

            TryMoveRandomly(gameManager);
        }

        public override int GetCoinDropCount(System.Random rng)
        {
            return (rng ?? RandomSource).Next(3, 5);
        }
    }
}
