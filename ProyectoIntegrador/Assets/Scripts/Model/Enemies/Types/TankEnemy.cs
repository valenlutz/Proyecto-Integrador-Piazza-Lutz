using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class TankEnemy : Enemy
    {
        protected override float BaseSilverChance => 0.45f;
        protected override float BaseGoldChance => 0.30f;

        public override EnemyType Type => EnemyType.Tank;

        public TankEnemy(int health = 90, System.Random rng = null) : base(health, 0.7f, rng) { }

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            Vector2Int center = new Vector2Int(gameManager.Board.Width / 2, gameManager.Board.Height / 2);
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
