using System;

namespace IncrementalExplosions.Model
{
    public interface IWaveSpawner
    {
        int CurrentWaveIndex { get; }
        int PendingCount { get; }
        void Reset();
        void StartWave(int round, Board board, GridPos playerPos, Func<EnemyType, GridPos, bool, Enemy> spawnCallback);
        void Tick(float dt, int round, int activeEnemyCount, Board board, GridPos playerPos, Func<EnemyType, GridPos, bool, Enemy> spawnCallback);
    }
}
