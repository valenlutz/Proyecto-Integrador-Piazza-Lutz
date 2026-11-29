using IncrementalExplosions.Model;

namespace IncrementalExplosions.ViewContracts
{
    public readonly struct TutorialEnemyEntryDto
    {
        public EnemyType Type { get; }
        public string Name { get; }
        public string Description { get; }
        public string RewardText { get; }

        public TutorialEnemyEntryDto(EnemyType type, string name, string description, string rewardText)
        {
            Type = type;
            Name = name;
            Description = description;
            RewardText = rewardText;
        }
    }
}
