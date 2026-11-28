using System;

namespace IncrementalExplosions.Model
{
    public class ExplosionCollision : ICollisionResolver
    {
        private readonly Explosion explosion;

        public ExplosionCollision(Explosion explosion)
        {
            this.explosion = explosion ?? throw new ArgumentNullException(nameof(explosion));
        }

        public void Resolve(Cell currentCell, ICombatEventSink eventSink)
        {
            if (currentCell == null)
            {
                return;
            }

            Enemy enemy = currentCell.GetEntity<Enemy>();
            if (enemy != null && enemy.IsAlive && !explosion.HasAlreadyHit(enemy))
            {
                explosion.MarkAsHit(enemy);
                int dealt = enemy.TakeDamage(explosion.Damage, currentCell, eventSink);
                eventSink?.RecordDamageDealt(dealt);
                if (dealt > 0)
                {
                    eventSink?.NotifyEnemyDamaged(currentCell.Coordinates, explosion.Damage, explosion.IsCritical);
                }
            }

            DestroyBrittleCoinIfPresent(currentCell, eventSink);
        }

        public static void DestroyBrittleCoinIfPresent(Cell cell, ICombatEventSink eventSink)
        {
            if (cell == null)
            {
                return;
            }

            Coin coin = cell.GetEntity<Coin>();
            if (coin != null && coin.IsDestructibleByExplosion)
            {
                cell.RemoveEntity(coin);
                eventSink?.OnCoinDestroyed(coin);
            }
        }
    }
}
