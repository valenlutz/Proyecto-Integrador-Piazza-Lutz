using System;

namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Polymorphic catalog entry for a store upgrade, encapsulating its type, base cost and cost scaling.
    /// Eliminates enum-based switch dispatching in <see cref="StoreManager"/>.
    /// </summary>
    public abstract class UpgradeDefinition
    {
        public abstract UpgradeType Type { get; }
        public abstract int BaseCost { get; }
        public virtual float CostGrowthMultiplier => StoreManager.CostGrowthMultiplier;

        public virtual int CalculateCost(int level)
        {
            int clampedLevel = Math.Max(0, level);
            double rawCost = BaseCost * Math.Pow(CostGrowthMultiplier, clampedLevel);
            if (double.IsNaN(rawCost) || double.IsInfinity(rawCost) || rawCost >= int.MaxValue)
            {
                return int.MaxValue;
            }

            return Math.Max(1, (int)Math.Round(rawCost));
        }
    }

    public sealed class RadiusUpgradeDefinition : UpgradeDefinition
    {
        public override UpgradeType Type => UpgradeType.Radius;
        public override int BaseCost => 25;
    }

    public sealed class TimeUpgradeDefinition : UpgradeDefinition
    {
        public override UpgradeType Type => UpgradeType.Time;
        public override int BaseCost => 30;
    }

    public sealed class SpeedUpgradeDefinition : UpgradeDefinition
    {
        public override UpgradeType Type => UpgradeType.Speed;
        public override int BaseCost => 40;
    }

    public sealed class DamageUpgradeDefinition : UpgradeDefinition
    {
        public override UpgradeType Type => UpgradeType.Damage;
        public override int BaseCost => 35;
    }

    public sealed class LuckUpgradeDefinition : UpgradeDefinition
    {
        public override UpgradeType Type => UpgradeType.Luck;
        public override int BaseCost => 30;
    }
}
