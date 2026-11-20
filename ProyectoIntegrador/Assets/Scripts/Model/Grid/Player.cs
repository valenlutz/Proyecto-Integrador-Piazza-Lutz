using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class Player : Entity
    {
        public Vector2Int Direction { get; set; } = Vector2Int.up;
        public int Balance { get; set; }
        public int RoundEarnings { get; set; }
        public float MoveCooldownRemaining { get; set; }
        public float ExplosionCooldownRemaining { get; set; }
        public int ExplosionRadius { get; set; } = GameBalanceConfig.BaseExplosionRadius;
        public int ExplosionDamage { get; set; } = GameBalanceConfig.BaseExplosionDamage;
        public float ExplosionCooldown { get; set; } = GameBalanceConfig.BaseExplosionCooldown;
        public int LuckLevel { get; set; }

        public override int Precedence => 2;
        public override bool BlocksMovement => true;

        public Player()
        {
            collisionManager = new EnemyCollision();
        }

        public void AddEarnings(int amount) => RoundEarnings += amount;

        public void ResetForRound(Vector2Int spawnPos)
        {
            Position = spawnPos;
            RoundEarnings = 0;
            MoveCooldownRemaining = 0f;
            ExplosionCooldownRemaining = ExplosionCooldown;
        }
    }
}
