using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class WaveSpawner : IWaveSpawner
    {
        public const int MinEnemySpawnDistanceFromPlayer = 3;
        private const float TimerEpsilon = 1e-5f;

        private readonly RoundEnemiesData roundEnemiesData;
        private readonly System.Random rng;
        private readonly Queue<EnemyType> pendingWaveSpawns = new Queue<EnemyType>();
        private float waveSpawnTimer;

        public int CurrentWaveIndex { get; private set; }
        public int PendingCount => pendingWaveSpawns.Count;

        public WaveSpawner(RoundEnemiesData roundEnemiesData, System.Random rng = null)
        {
            this.roundEnemiesData = roundEnemiesData ?? throw new ArgumentNullException(nameof(roundEnemiesData));
            this.rng = rng ?? new System.Random();
        }

        public void Reset()
        {
            CurrentWaveIndex = 0;
            pendingWaveSpawns.Clear();
            waveSpawnTimer = 0f;
        }

        public void StartWave(
            int round,
            Board board,
            GridPos playerPos,
            Func<EnemyType, GridPos, bool, Enemy> spawnCallback)
        {
            if (board == null || spawnCallback == null)
            {
                return;
            }

            Dictionary<EnemyType, int> wave = roundEnemiesData.BuildWave(round, CurrentWaveIndex, rng);
            List<EnemyType> waveList = FlattenAndShuffleWave(wave);

            foreach (EnemyType type in waveList)
            {
                pendingWaveSpawns.Enqueue(type);
            }

            TrySpawnNextPendingEnemy(board, playerPos, spawnCallback);
            waveSpawnTimer = pendingWaveSpawns.Count > 0 ? GameBalanceConfig.WaveSpawnInterval : 0f;
        }

        public void Tick(
            float dt,
            int round,
            int activeEnemyCount,
            Board board,
            GridPos playerPos,
            Func<EnemyType, GridPos, bool, Enemy> spawnCallback)
        {
            if (board == null || spawnCallback == null)
            {
                return;
            }

            if (pendingWaveSpawns.Count > 0)
            {
                waveSpawnTimer -= dt;
                while (pendingWaveSpawns.Count > 0 && waveSpawnTimer <= TimerEpsilon)
                {
                    TrySpawnNextPendingEnemy(board, playerPos, spawnCallback);
                    waveSpawnTimer += GameBalanceConfig.WaveSpawnInterval;
                }

                if (pendingWaveSpawns.Count == 0)
                {
                    waveSpawnTimer = 0f;
                }
            }

            if (activeEnemyCount == 0 && pendingWaveSpawns.Count == 0)
            {
                CurrentWaveIndex++;
                StartWave(round, board, playerPos, spawnCallback);
            }
        }

        private List<EnemyType> FlattenAndShuffleWave(Dictionary<EnemyType, int> wave)
        {
            var waveList = new List<EnemyType>();
            foreach (KeyValuePair<EnemyType, int> entry in wave)
            {
                for (int i = 0; i < entry.Value; i++)
                {
                    waveList.Add(entry.Key);
                }
            }

            for (int i = waveList.Count - 1; i > 0; i--)
            {
                int swapIndex = rng.Next(i + 1);
                EnemyType temp = waveList[i];
                waveList[i] = waveList[swapIndex];
                waveList[swapIndex] = temp;
            }

            return waveList;
        }

        private bool TrySpawnNextPendingEnemy(
            Board board,
            GridPos playerPos,
            Func<EnemyType, GridPos, bool, Enemy> spawnCallback)
        {
            if (pendingWaveSpawns.Count == 0)
            {
                return false;
            }

            EnemyType nextType = pendingWaveSpawns.Dequeue();
            List<GridPos> candidates = GetAvailableEnemySpawnCells(board, playerPos);

            if (candidates.Count > 0)
            {
                GridPos pos = candidates[rng.Next(candidates.Count)];
                return spawnCallback(nextType, pos, true) != null;
            }

            Cell fallback = board.GetRandomCellWithoutBlockingEntity(playerPos, rng);
            if (fallback != null)
            {
                return spawnCallback(nextType, fallback.Coordinates, true) != null;
            }

            return false;
        }

        private static List<GridPos> GetAvailableEnemySpawnCells(Board board, GridPos playerPos)
        {
            var candidates = new List<GridPos>();

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    int manhattan = Math.Abs(x - playerPos.x) + Math.Abs(y - playerPos.y);
                    if (manhattan < MinEnemySpawnDistanceFromPlayer)
                    {
                        continue;
                    }

                    Cell cell = board.GetCell(x, y);
                    if (!cell.HasBlockingEntity())
                    {
                        candidates.Add(cell.Coordinates);
                    }
                }
            }

            return candidates;
        }
    }
}
