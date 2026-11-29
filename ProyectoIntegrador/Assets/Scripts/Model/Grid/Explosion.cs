using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class Explosion : Entity
    {
        private const float ExpirationEpsilon = 1e-5f;
        private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

        public int Damage { get; }
        public float RemainingTime { get; private set; }
        public bool IsCritical { get; }
        public bool IsExpired => RemainingTime <= ExpirationEpsilon;
        public override int Precedence => 1;

        public Explosion(int damage, float duration = GameBalanceConfig.ExplosionDuration, bool isCritical = false)
        {
            Damage = damage;
            RemainingTime = duration;
            IsCritical = isCritical;
            collisionResolver = new ExplosionCollision(this);
        }

        public void Tick(float deltaTime) => RemainingTime -= deltaTime;

        public bool HasAlreadyHit(Enemy enemy) => hitEnemies.Contains(enemy);

        public void MarkAsHit(Enemy enemy) => hitEnemies.Add(enemy);

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitExplosion(this);
    }
}
