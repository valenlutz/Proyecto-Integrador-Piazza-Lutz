using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public interface IWaveSpawner
    {
        int CurrentWaveIndex { get; }
        int PendingCount { get; }
        void Reset();
        void StartWave(int round, Board board, Vector2Int playerPos, Func<EnemyType, Vector2Int, bool, Enemy> spawnCallback);
        void Tick(float dt, int round, int activeEnemyCount, Board board, Vector2Int playerPos, Func<EnemyType, Vector2Int, bool, Enemy> spawnCallback);
    }
}
