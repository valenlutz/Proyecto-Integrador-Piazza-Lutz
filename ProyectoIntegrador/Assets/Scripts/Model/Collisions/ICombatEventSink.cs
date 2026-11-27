using UnityEngine;

namespace IncrementalExplosions.Model
{
    public interface ICombatEventSink
    {
        Board Board { get; }
        void RecordDamageDealt(int amount);
        void NotifyEnemyDamaged(Vector2Int position, int damage);
        void OnCoinCollected(Coin coin);
        void OnCoinDestroyed(Coin coin);
        void OnEnemyKilled(Enemy enemy, bool dropCoins);
    }
}
