using System;

namespace IncrementalExplosions.Model
{
    public class CoinCollision : ICollisionResolver
    {
        private readonly Coin coin;

        public CoinCollision(Coin coin)
        {
            this.coin = coin ?? throw new ArgumentNullException(nameof(coin));
        }

        public void Resolve(Cell currentCell, ICombatEventSink eventSink)
        {
            if (currentCell == null)
            {
                return;
            }

            Player player = currentCell.GetEntity<Player>();
            if (player != null)
            {
                player.AddEarnings(coin.Value);
                currentCell.RemoveEntity(coin);
                eventSink?.OnCoinCollected(coin);
                return;
            }

            Enemy enemy = currentCell.GetEntity<Enemy>();
            if (enemy != null && enemy.IsAlive && enemy.CanConsumeCoins)
            {
                currentCell.RemoveEntity(coin);
                eventSink?.OnCoinDestroyed(coin);
            }
        }
    }
}
