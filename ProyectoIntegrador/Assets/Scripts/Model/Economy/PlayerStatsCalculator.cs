using System;

namespace IncrementalExplosions.Model
{
    public readonly struct PlayerCombatStats
    {
        public float RoundDuration { get; }
        public int ExplosionRadius { get; }
        public int ExplosionDamage { get; }
        public float ExplosionCooldown { get; }
        public int LuckLevel { get; }

        public PlayerCombatStats(
            float roundDuration,
            int explosionRadius,
            int explosionDamage,
            float explosionCooldown,
            int luckLevel)
        {
            RoundDuration = roundDuration;
            ExplosionRadius = explosionRadius;
            ExplosionDamage = explosionDamage;
            ExplosionCooldown = explosionCooldown;
            LuckLevel = luckLevel;
        }
    }

    public static class PlayerStatsCalculator
    {
        public static PlayerCombatStats Calculate(
            StoreManager store,
            float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            int radiusLevel = store.GetLevel(UpgradeType.Radius);
            int timeLevel = store.GetLevel(UpgradeType.Time);
            int speedLevel = store.GetLevel(UpgradeType.Speed);
            int damageLevel = store.GetLevel(UpgradeType.Damage);
            int luckLevel = store.GetLevel(UpgradeType.Luck);

            float roundDuration = Math.Max(1f, baseRoundDuration + timeLevel * GameBalanceConfig.TimePerLevel);
            long rawRadius = GameBalanceConfig.BaseExplosionRadius + (long)Math.Max(0, radiusLevel) * GameBalanceConfig.RadiusPerLevel;
            int explosionRadius = (int)Math.Min(int.MaxValue, Math.Max(1L, rawRadius));
            long rawDamage = GameBalanceConfig.BaseExplosionDamage + (long)Math.Max(0, damageLevel) * GameBalanceConfig.DamagePerLevel;
            int explosionDamage = (int)Math.Min(int.MaxValue, Math.Max(1L, rawDamage));
            float scaledCooldown = GameBalanceConfig.BaseExplosionCooldown
                * (float)Math.Pow(GameBalanceConfig.SpeedCooldownMultiplier, speedLevel);
            float explosionCooldown = Math.Max(GameBalanceConfig.MinExplosionCooldown, scaledCooldown);

            return new PlayerCombatStats(
                roundDuration,
                explosionRadius,
                explosionDamage,
                explosionCooldown,
                luckLevel);
        }

        public static float CalculateCritChance(int luckLevel)
        {
            int clampedLuck = Math.Max(0, luckLevel);
            return Math.Min(
                GameBalanceConfig.MaxCritChance,
                GameBalanceConfig.BaseCritChance + clampedLuck * GameBalanceConfig.CritChancePerLuckLevel);
        }
    }
}
