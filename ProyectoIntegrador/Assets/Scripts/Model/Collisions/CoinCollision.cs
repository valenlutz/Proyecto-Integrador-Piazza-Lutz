namespace IncrementalExplosions.Model
{
    public class CoinCollision : CollisionManager
    {
        public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
        {
            var coin = self as Coin;
            if (coin == null)
            {
                return;
            }

            Player player = currentCell.GetEntity<Player>();
            if (player != null)
            {
                player.AddEarnings(coin.Value);
                currentCell.RemoveEntity(coin);
                gameManager?.OnCoinCollected(coin);
                return;
            }

            Enemy enemy = currentCell.GetEntity<Enemy>();
            if (enemy != null && enemy.IsAlive && enemy.CanConsumeCoins)
            {
                currentCell.RemoveEntity(coin);
                gameManager?.OnCoinDestroyed(coin);
            }
        }
    }
}
