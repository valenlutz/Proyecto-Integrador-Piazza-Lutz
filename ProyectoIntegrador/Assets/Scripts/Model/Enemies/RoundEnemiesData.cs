using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class RoundEnemiesData
    {
        public const int MaxSimultaneousEnemies = 35;

        private static readonly EnemyType[] OrderedTypes =
        {
            EnemyType.Basic,
            EnemyType.Evasive,
            EnemyType.Greedy,
            EnemyType.Tank,
            EnemyType.Ghost,
            EnemyType.Fast,
            EnemyType.Mimic,
            EnemyType.Immolator,
            EnemyType.ToothDecay,
            EnemyType.Teleporter
        };

        private readonly System.Random defaultRng;

        public RoundEnemiesData(System.Random rng = null)
        {
            defaultRng = rng ?? new System.Random();
        }

        public int GetUnlockRound(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.Basic: return 1;
                case EnemyType.Evasive: return 6;
                case EnemyType.Greedy: return 11;
                case EnemyType.Tank: return 16;
                case EnemyType.Ghost: return 21;
                case EnemyType.Fast: return 26;
                case EnemyType.Mimic: return 31;
                case EnemyType.Immolator: return 36;
                case EnemyType.ToothDecay: return 41;
                case EnemyType.Teleporter: return 46;
                default: return 1;
            }
        }

        public List<EnemyType> GetUnlockedTypes(int round)
        {
            int clampedRound = Mathf.Max(1, round);
            var unlocked = new List<EnemyType>();

            foreach (EnemyType type in OrderedTypes)
            {
                if (GetUnlockRound(type) <= clampedRound)
                {
                    unlocked.Add(type);
                }
            }

            return unlocked;
        }

        public int GetWaveEnemyCount(int round, int waveIndex)
        {
            int clampedRound = Mathf.Max(1, round);
            int clampedWave = Mathf.Max(0, waveIndex);
            return Mathf.Min(MaxSimultaneousEnemies, 4 + Mathf.FloorToInt(clampedRound * 0.65f) + clampedWave * 2);
        }

        public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex)
        {
            return BuildWave(round, waveIndex, defaultRng);
        }

        public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex, System.Random rng)
        {
            int clampedRound = Mathf.Max(1, round);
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
