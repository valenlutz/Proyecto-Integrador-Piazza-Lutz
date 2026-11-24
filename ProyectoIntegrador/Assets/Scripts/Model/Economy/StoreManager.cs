using System;
using System.Collections.Generic;
using UnityEngine;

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
            int level = GetLevel(type);
            return Mathf.RoundToInt(baseCost * Mathf.Pow(CostGrowthMultiplier, level));
        }

        public bool CanAfford(UpgradeType type, Player player)
        {
            return player != null && player.Balance >= GetCost(type);
        }

        public bool BuyUpgrade(UpgradeType type, Player player)
        {
            if (player == null)
            {
                return false;
            }

            int cost = GetCost(type);
            if (player.Balance < cost)
            {
                return false;
            }

            player.Balance -= cost;
            levels[type] = GetLevel(type) + 1;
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
                levels[entry.Key] = Mathf.Max(0, entry.Value);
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
