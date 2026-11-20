namespace IncrementalExplosions.Model
{
    public static class GameBalanceConfig
    {
        public const int BoardWidth = 20;
        public const int BoardHeight = 20;
        public const float BaseRoundDuration = 20f;
        public const float PlayerMoveCooldown = 0.12f;
        public const float BaseExplosionCooldown = 1.6f;
        public const float ExplosionDuration = 0.10f;
        public const int BaseExplosionRadius = 2;
        public const int BaseExplosionDamage = 20;
        public const float WaveSpawnInterval = 0.2f;
        public const float EnemySpeedJitter = 0.07f;
    }
}
