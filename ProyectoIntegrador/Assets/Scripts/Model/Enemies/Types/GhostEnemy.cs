using System;

namespace IncrementalExplosions.Model
{
    public class GhostEnemy : Enemy
    {
        public const int DefaultHealth = 40;
        public const float VisibleDuration = 3.0f;
        public const float InvisibleDuration = 2.0f;

        private float phaseTimer = VisibleDuration;

        public override EnemyType Type => EnemyType.Ghost;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 21;

        public GhostEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.6f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new GhostEnemy(health, rng);

        public override void ApplySpawnVariation(System.Random rng = null)
        {
            System.Random random = rng ?? RandomSource;
            base.ApplySpawnVariation(random);

            float cycleDuration = VisibleDuration + InvisibleDuration;
            double cyclePos = random.NextDouble() * cycleDuration;
            if (cyclePos < VisibleDuration)
            {
                IsInvisible = false;
                phaseTimer = VisibleDuration - (float)cyclePos;
            }
            else
            {
                IsInvisible = true;
                phaseTimer = cycleDuration - (float)cyclePos;
            }
        }

        public override void Tick(float deltaTime, GameManager gameManager)
        {
            if (!IsAlive)
            {
                return;
            }

            float dt = deltaTime < 0f ? 0f : deltaTime;
            phaseTimer -= dt;
            while (phaseTimer <= TimerEpsilon)
            {
                IsInvisible = !IsInvisible;
                phaseTimer += IsInvisible ? InvisibleDuration : VisibleDuration;
            }

            base.Tick(dt, gameManager);
        }

        public override void Behaviour(GameManager gameManager)
        {
            TryMoveRandomly(gameManager);
        }

        public override int GetCoinDropCount(System.Random rng) => 2;

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitGhostEnemy(this);
    }
}
