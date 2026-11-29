using System;

namespace IncrementalExplosions.Model
{
    public class MimicEnemy : Enemy
    {
        public const int DefaultHealth = 45;

        public override EnemyType Type => EnemyType.Mimic;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 31;

        public MimicEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 0f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new MimicEnemy(health, rng);

        public override void Tick(float deltaTime, GameManager gameManager) { }

        public override void Behaviour(GameManager gameManager) { }

        public override void ApplySpawnVariation(System.Random rng = null) { }

        public override void OnPlayerMoved(GridPos playerDirection, GameManager gameManager)
        {
            if (!IsAlive || gameManager == null || playerDirection == GridPos.zero)
            {
                return;
            }

            TryMoveTo(Position - playerDirection, gameManager);
        }

        public override int GetCoinDropCount(System.Random rng) => 2;
    }
}
