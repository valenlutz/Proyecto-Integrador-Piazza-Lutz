using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class Explosion : Entity
    {
        private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

        public int Damage { get; }
        public float RemainingTime { get; private set; }
        public bool IsExpired => RemainingTime <= 0f;
        public override int Precedence => 1;

        public Explosion(int damage, float duration = GameBalanceConfig.ExplosionDuration)
        {
            Damage = damage;
            RemainingTime = duration;
            collisionManager = new ExplosionCollision();
        }

        public void Tick(float deltaTime) => RemainingTime -= deltaTime;

        public bool HasAlreadyHit(Enemy enemy) => hitEnemies.Contains(enemy);

        public void MarkAsHit(Enemy enemy) => hitEnemies.Add(enemy);
    }
}
