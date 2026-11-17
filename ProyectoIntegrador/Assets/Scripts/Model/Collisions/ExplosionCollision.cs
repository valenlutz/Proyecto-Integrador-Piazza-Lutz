namespace IncrementalExplosions.Model
{
    public class ExplosionCollision : CollisionManager
    {
        public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
        {
            var explosion = self as Explosion;
            if (explosion == null)
            {
                return;
            }

            Enemy enemy = currentCell.GetEntity<Enemy>();
            if (enemy != null && enemy.IsAlive && !explosion.HasAlreadyHit(enemy))
            {
                explosion.MarkAsHit(enemy);
                enemy.TakeDamage(explosion.Damage, currentCell, gameManager);
            }

            Coin coin = currentCell.GetEntity<Coin>();
            if (coin != null && coin.IsDestructibleByExplosion)
            {
                currentCell.RemoveEntity(coin);
                gameManager?.OnCoinDestroyed(coin);
            }
        }
    }
}
