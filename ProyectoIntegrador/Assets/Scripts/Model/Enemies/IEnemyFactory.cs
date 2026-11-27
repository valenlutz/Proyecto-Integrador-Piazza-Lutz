using System;

namespace IncrementalExplosions.Model
{
    public interface IEnemyFactory
    {
        Enemy Create(EnemyType type, GridPos position, int round, System.Random rng = null, bool applyVariation = false);
    }
}
