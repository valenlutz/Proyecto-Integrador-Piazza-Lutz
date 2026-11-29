using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class RoundEnemiesData
    {
        public const int MaxSimultaneousEnemies = 35;

        private readonly System.Random defaultRng;
        private readonly List<Enemy> orderedPrototypes;
        private readonly Dictionary<EnemyType, Enemy> prototypesByType;
        private readonly Enemy fallbackPrototype;

        public IReadOnlyList<Enemy> OrderedPrototypes => orderedPrototypes;

        public RoundEnemiesData(System.Random rng = null, IEnumerable<Enemy> enemyPrototypes = null)
        {
            defaultRng = rng ?? new System.Random();
            orderedPrototypes = EnemyFactory.BuildPrototypeList(enemyPrototypes);
            orderedPrototypes.Sort((a, b) => a.UnlockRound.CompareTo(b.UnlockRound));
            prototypesByType = EnemyFactory.BuildPrototypeMap(orderedPrototypes, out fallbackPrototype);
        }

        public int GetUnlockRound(EnemyType type)
        {
            return ResolvePrototype(type).UnlockRound;
        }

        public List<EnemyType> GetUnlockedTypes(int round)
        {
            int clampedRound = Math.Max(1, round);
            var unlocked = new List<EnemyType>();

            foreach (Enemy prototype in orderedPrototypes)
            {
                if (prototype.UnlockRound <= clampedRound)
                {
                    unlocked.Add(prototype.Type);
                }
            }

            return unlocked;
        }

        public List<EnemyType> GetNewlyUnlockedTypes(int round)
        {
            int clampedRound = Math.Max(1, round);
            var newlyUnlocked = new List<EnemyType>();

            foreach (Enemy prototype in orderedPrototypes)
            {
                if (prototype.UnlockRound == clampedRound)
                {
                    newlyUnlocked.Add(prototype.Type);
                }
            }

            return newlyUnlocked;
        }

        public int GetWaveEnemyCount(int round, int waveIndex)
        {
            int clampedRound = Math.Max(1, round);
            int clampedWave = Math.Max(0, waveIndex);
            return Math.Min(MaxSimultaneousEnemies, 4 + (int)Math.Floor(clampedRound * 0.65f) + clampedWave * 2);
        }

        public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex)
        {
            return BuildWave(round, waveIndex, defaultRng);
        }

        public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex, System.Random rng)
        {
            int clampedRound = Math.Max(1, round);
            int totalCount = GetWaveEnemyCount(clampedRound, waveIndex);
            List<EnemyType> unlocked = GetUnlockedTypes(clampedRound);
            System.Random random = rng ?? defaultRng;

            var counts = new Dictionary<EnemyType, int>();
            int remaining = totalCount;

            // Guarantee at least 1 instance of the newly unlocked type on its unlock round.
            foreach (EnemyType type in unlocked)
            {
                if (remaining <= 0)
                {
                    break;
                }

                if (GetUnlockRound(type) == clampedRound)
                {
                    counts[type] = 1;
                    remaining--;
                }
            }

            int totalWeight = 0;
            for (int i = 0; i < unlocked.Count; i++)
            {
                totalWeight += i + 1;
            }

            for (int n = 0; n < remaining; n++)
            {
                EnemyType chosen = PickWeightedType(unlocked, totalWeight, random);
                counts[chosen] = counts.TryGetValue(chosen, out int current) ? current + 1 : 1;
            }

            return counts;
        }

        private Enemy ResolvePrototype(EnemyType type)
        {
            return prototypesByType.TryGetValue(type, out Enemy prototype) ? prototype : fallbackPrototype;
        }

        private static EnemyType PickWeightedType(List<EnemyType> unlocked, int totalWeight, System.Random random)
        {
            int roll = random.Next(totalWeight);
            int cumulative = 0;

            for (int i = 0; i < unlocked.Count; i++)
            {
                cumulative += i + 1;
                if (roll < cumulative)
                {
                    return unlocked[i];
                }
            }

            return unlocked[unlocked.Count - 1];
        }
    }
}
