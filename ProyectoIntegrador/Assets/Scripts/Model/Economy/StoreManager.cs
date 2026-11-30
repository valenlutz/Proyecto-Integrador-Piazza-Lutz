using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class StoreManager
    {
        public const float CostGrowthMultiplier = 1.5f;
        private const int DefaultBaseCost = 30;

        private readonly Dictionary<UpgradeType, UpgradeDefinition> definitions = new Dictionary<UpgradeType, UpgradeDefinition>();
        private readonly List<UpgradeDefinition> orderedDefinitions = new List<UpgradeDefinition>();
        private readonly Dictionary<UpgradeType, int> levels = new Dictionary<UpgradeType, int>();

        public IReadOnlyList<UpgradeDefinition> Definitions => orderedDefinitions;

        public StoreManager()
            : this(CreateDefaultDefinitions())
        {
        }

        public StoreManager(IEnumerable<UpgradeDefinition> upgradeDefinitions)
        {
            if (upgradeDefinitions == null)
            {
                throw new ArgumentNullException(nameof(upgradeDefinitions));
            }

            foreach (UpgradeDefinition definition in upgradeDefinitions)
            {
                if (definition == null)
                {
                    throw new ArgumentException("Upgrade definitions cannot contain null entries.", nameof(upgradeDefinitions));
                }

                if (definitions.ContainsKey(definition.Type))
                {
                    throw new ArgumentException($"Duplicate upgrade definition for type {definition.Type}.", nameof(upgradeDefinitions));
                }

                definitions[definition.Type] = definition;
                orderedDefinitions.Add(definition);
            }

            if (orderedDefinitions.Count == 0)
            {
                throw new ArgumentException("At least one upgrade definition is required.", nameof(upgradeDefinitions));
            }

            Reset();
        }

        public static IReadOnlyList<UpgradeDefinition> CreateDefaultDefinitions()
        {
            return new UpgradeDefinition[]
            {
                new RadiusUpgradeDefinition(),
                new TimeUpgradeDefinition(),
                new SpeedUpgradeDefinition(),
                new DamageUpgradeDefinition(),
                new LuckUpgradeDefinition()
            };
        }

        public int GetLevel(UpgradeType type)
        {
            return levels.TryGetValue(type, out int level) ? level : 0;
        }

        public int GetBaseCost(UpgradeType type)
        {
            return definitions.TryGetValue(type, out UpgradeDefinition definition)
                ? definition.BaseCost
                : DefaultBaseCost;
        }

        public int GetCost(UpgradeType type)
        {
            int level = Math.Max(0, GetLevel(type));
            if (definitions.TryGetValue(type, out UpgradeDefinition definition))
            {
                return definition.CalculateCost(level);
            }

            double rawCost = DefaultBaseCost * Math.Pow(CostGrowthMultiplier, level);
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
            foreach (UpgradeDefinition definition in orderedDefinitions)
            {
                levels[definition.Type] = 0;
            }
        }
    }
}
