using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class EnemyFactory : IEnemyFactory
    {
        private readonly RoundEnemiesData roundEnemiesData;
        private readonly System.Random defaultRng;

        public EnemyFactory(RoundEnemiesData roundEnemiesData = null, System.Random defaultRng = null)
        {
            this.defaultRng = defaultRng ?? new System.Random();
            this.roundEnemiesData = roundEnemiesData ?? new RoundEnemiesData(this.defaultRng);
        }

        public int GetBaseHealth(EnemyType type)
        {
            switch (type)
            {
                case EnemyType.Basic: return 20;
                case EnemyType.Evasive: return 30;
                case EnemyType.Greedy: return 30;
                case EnemyType.Tank: return 90;
                case EnemyType.Ghost: return 40;
                case EnemyType.Fast: return 20;
                case EnemyType.Mimic: return 45;
                case EnemyType.Immolator: return 40;
                case EnemyType.ToothDecay: return 50;
                case EnemyType.Teleporter: return 55;
                default: return 20;
            }
        }

        public int GetScaledHealth(EnemyType type, int round)
        {
            int clampedRound = Mathf.Max(1, round);
            int unlockRound = roundEnemiesData.GetUnlockRound(type);
            int baseHealth = GetBaseHealth(type);
            float scale = 1f + Mathf.Max(0, clampedRound - unlockRound) * 0.04f;
            return Mathf.RoundToInt(baseHealth * scale);
        }

        public Enemy Create(EnemyType type, Vector2Int position, int round, System.Random rng = null, bool applyVariation = false)
        {
            int scaledHealth = GetScaledHealth(type, round);
            System.Random enemyRng = rng ?? defaultRng;

            Enemy enemy;
            switch (type)
            {
                case EnemyType.Basic: enemy = new BasicEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Evasive: enemy = new EvasiveEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Greedy: enemy = new GreedyEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Tank: enemy = new TankEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Ghost: enemy = new GhostEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Fast: enemy = new FastEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Mimic: enemy = new MimicEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Immolator: enemy = new ImmolatorEnemy(scaledHealth, enemyRng); break;
                case EnemyType.ToothDecay: enemy = new ToothDecayEnemy(scaledHealth, enemyRng); break;
                case EnemyType.Teleporter: enemy = new TeleporterEnemy(scaledHealth, enemyRng); break;
                default: enemy = new BasicEnemy(scaledHealth, enemyRng); break;
            }

            enemy.Position = position;
            if (applyVariation)
            {
                enemy.ApplySpawnVariation(enemyRng);
            }

            return enemy;
        }
    }
}
