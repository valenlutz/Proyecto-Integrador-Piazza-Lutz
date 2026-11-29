using IncrementalExplosions.Model;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// Immutable view-model entry representing a single store upgrade row.
    /// </summary>
    public class StoreItemDto
    {
        public UpgradeType Type { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int Level { get; }
        public int Cost { get; }
        public bool CanAfford { get; }

        public StoreItemDto(
            UpgradeType type,
            string displayName,
            string description,
            int level,
            int cost,
            bool canAfford)
        {
            Type = type;
            DisplayName = displayName;
            Description = description;
            Level = level;
            Cost = cost;
            CanAfford = canAfford;
        }
    }
}
