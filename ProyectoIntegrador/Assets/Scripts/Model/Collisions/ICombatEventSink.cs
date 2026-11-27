namespace IncrementalExplosions.Model
{
    public interface ICombatEventSink
    {
        Board Board { get; }
        void RecordDamageDealt(int amount);
        void NotifyEnemyDamaged(GridPos position, int damage);
        void OnCoinCollected(Coin coin);
        void OnCoinDestroyed(Coin coin);
        void OnEnemyKilled(Enemy enemy, bool dropCoins);
    }
}
