using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class EnemyFactory : IEnemyFactory
    {
        private readonly RoundEnemiesData roundEnemiesData;
        private readonly System.Random defaultRng;
        private readonly Dictionary<EnemyType, Enemy> prototypes;
        private readonly Enemy fallbackPrototype;

        public EnemyFactory(
            RoundEnemiesData roundEnemiesData = null,
            System.Random defaultRng = null,
            IEnumerable<Enemy> enemyPrototypes = null)
        {
            this.defaultRng = defaultRng ?? new System.Random();
            List<Enemy> prototypeList = BuildPrototypeList(enemyPrototypes);
            this.roundEnemiesData = roundEnemiesData ?? new RoundEnemiesData(this.defaultRng, prototypeList);
            prototypes = BuildPrototypeMap(prototypeList, out fallbackPrototype);
        }

        public static Enemy[] CreateDefaultPrototypes()
        {
            return new Enemy[]
            {
                new BasicEnemy(),
                new EvasiveEnemy(),
                new GreedyEnemy(),
                new TankEnemy(),
                new GhostEnemy(),
                new FastEnemy(),
                new MimicEnemy(),
                new ImmolatorEnemy(),
                new ToothDecayEnemy(),
                new TeleporterEnemy()
            };
        }

        internal static List<Enemy> BuildPrototypeList(IEnumerable<Enemy> enemyPrototypes)
        {
            IEnumerable<Enemy> source = enemyPrototypes ?? CreateDefaultPrototypes();
            var list = new List<Enemy>();
            foreach (Enemy prototype in source)
            {
                if (prototype == null)
                {
                    throw new ArgumentException("Enemy prototypes cannot contain null entries.", nameof(enemyPrototypes));
                }

                list.Add(prototype);
            }

            if (list.Count == 0)
            {
                throw new ArgumentException("At least one enemy prototype is required.", nameof(enemyPrototypes));
            }

            return list;
        }

        internal static Dictionary<EnemyType, Enemy> BuildPrototypeMap(
            IReadOnlyList<Enemy> prototypeList,
            out Enemy fallbackPrototype)
        {
            if (prototypeList == null || prototypeList.Count == 0)
            {
                throw new ArgumentException("At least one enemy prototype is required.", nameof(prototypeList));
            }

            var map = new Dictionary<EnemyType, Enemy>(prototypeList.Count);
            fallbackPrototype = null;

            foreach (Enemy prototype in prototypeList)
            {
                if (map.ContainsKey(prototype.Type))
                {
                    throw new ArgumentException($"Duplicate enemy prototype for type {prototype.Type}.", nameof(prototypeList));
                }

                map[prototype.Type] = prototype;
                if (prototype.Type == EnemyType.Basic)
                {
                    fallbackPrototype = prototype;
                }
            }

            if (fallbackPrototype == null)
            {
                fallbackPrototype = prototypeList[0];
            }

            return map;
        }

        public int GetBaseHealth(EnemyType type)
        {
            return ResolvePrototype(type).BaseHealth;
        }

        public int GetScaledHealth(EnemyType type, int round)
        {
            int clampedRound = Math.Max(1, round);
            int unlockRound = roundEnemiesData.GetUnlockRound(type);
            int baseHealth = GetBaseHealth(type);
            float scale = 1f + Math.Max(0, clampedRound - unlockRound) * 0.04f;
            return (int)Math.Round(baseHealth * scale);
        }

        public Enemy Create(EnemyType type, GridPos position, int round, System.Random rng = null, bool applyVariation = false)
        {
            int scaledHealth = GetScaledHealth(type, round);
            System.Random enemyRng = rng ?? defaultRng;

            Enemy enemy = ResolvePrototype(type).Create(scaledHealth, enemyRng);
            enemy.Position = position;
            if (applyVariation)
            {
                enemy.ApplySpawnVariation(enemyRng);
            }

            return enemy;
        }

        private Enemy ResolvePrototype(EnemyType type)
        {
            return prototypes.TryGetValue(type, out Enemy prototype) ? prototype : fallbackPrototype;
        }
    }
}
