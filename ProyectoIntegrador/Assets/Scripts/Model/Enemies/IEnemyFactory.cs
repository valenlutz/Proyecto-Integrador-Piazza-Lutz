using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public interface IEnemyFactory
    {
        Enemy Create(EnemyType type, Vector2Int position, int round, System.Random rng = null, bool applyVariation = false);
    }
}
