using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class StoreManager
    {
        public const float CostGrowthMultiplier = 1.5f;

        private static readonly UpgradeType[] AllUpgradeTypes =
        {
            UpgradeType.Radius,
            UpgradeType.Time,
            UpgradeType.Speed,
            UpgradeType.Damage,
            UpgradeType.Luck
        };

        private readonly Dictionary<UpgradeType, int> levels = new Dictionary<UpgradeType, int>();

        public StoreManager()
        {
            Reset();
        }

        public int GetLevel(UpgradeType type)
        {
            return levels.TryGetValue(type, out int level) ? level : 0;
        }

        public int GetBaseCost(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.Radius: return 25;
                case UpgradeType.Time: return 30;
                case UpgradeType.Speed: return 40;
                case UpgradeType.Damage: return 35;
                case UpgradeType.Luck: return 30;
                default: return 30;
            }
        }

        public int GetCost(UpgradeType type)
        {
            int baseCost = GetBaseCost(type);
            int level = Math.Max(0, GetLevel(type));
            double rawCost = baseCost * Math.Pow(CostGrowthMultiplier, level);
            if (double.IsNaN(rawCost) || double.IsInfinity(rawCost) || rawCost >= int.MaxValue)
            {
                return int.MaxValue;
            }

            return Math.Max(1, (int)Math.Round(rawCost));
        }

        public bool CanAfford(UpgradeType type, Player player)
        {
            if (player == null)
            {
                return false;
            }

            int cost = GetCost(type);
            return cost > 0 && player.Balance >= cost;
        }

        public bool BuyUpgrade(UpgradeType type, Player player)
        {
            if (player == null)
            {
                return false;
            }

            int currentLevel = GetLevel(type);
            if (currentLevel >= int.MaxValue)
            {
                return false;
            }

            int cost = GetCost(type);
            if (cost <= 0 || !player.TryDebit(cost))
            {
                return false;
            }

            levels[type] = currentLevel + 1;
            return true;
        }

        public Dictionary<UpgradeType, int> ExportLevels()
        {
            return new Dictionary<UpgradeType, int>(levels);
        }

        public void LoadLevels(Dictionary<UpgradeType, int> saved)
        {
            Reset();
            if (saved == null)
            {
                return;
            }

            foreach (KeyValuePair<UpgradeType, int> entry in saved)
            {
                levels[entry.Key] = Math.Max(0, entry.Value);
            }
        }

        public void Reset()
        {
            foreach (UpgradeType type in AllUpgradeTypes)
            {
                levels[type] = 0;
            }
        }
    }
}
