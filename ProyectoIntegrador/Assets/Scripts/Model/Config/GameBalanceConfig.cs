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
        public const float BaseCritChance = 0.05f;
        public const float CritChancePerLuckLevel = 0.04f;
        public const float MaxCritChance = 0.60f;
        public const int RadiusPerLevel = 1;
        public const float TimePerLevel = 3f;
        public const float SpeedCooldownMultiplier = 0.88f;
        public const float MinExplosionCooldown = 0.30f;
        public const int DamagePerLevel = 12;
    }
}
