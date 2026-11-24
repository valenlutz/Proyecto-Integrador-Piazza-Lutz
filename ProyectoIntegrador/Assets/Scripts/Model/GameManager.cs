using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class GameManager
    {
        public const int MaxRound = 50;
        public const int MinEnemySpawnDistanceFromPlayer = 3;
        private const float TimerEpsilon = 1e-5f;

        private static readonly Vector2Int[] CardinalDirections =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private readonly List<Explosion> activeExplosions = new List<Explosion>();
        private readonly List<Enemy> enemies = new List<Enemy>();
        private readonly Queue<EnemyType> pendingWaveSpawns = new Queue<EnemyType>();
        private readonly System.Random rng;
        private bool spawnEnemiesEnabled;
        private float waveSpawnTimer;

        public Board Board { get; }
        public Player Player { get; }
        public StoreManager Store { get; }
        public TaxManager Tax { get; }
        public IEnemyFactory EnemyFactory { get; }
        public RoundEnemiesData RoundEnemiesData { get; }
        public int CurrentRound { get; private set; } = 1;
        public int CurrentWaveIndex { get; private set; }
        public int PendingWaveSpawnCount => pendingWaveSpawns.Count;
        public float RoundDuration { get; set; } = GameBalanceConfig.BaseRoundDuration;
        public float RoundTimeRemaining { get; private set; }
        public bool IsRoundActive { get; private set; }
        public bool IsPaused { get; private set; }
        public int TotalDamageDealtThisRound { get; private set; }
        public bool AutoAdvanceOnRoundEnd { get; set; } = true;
        public bool DeferEarningsSettlement { get; set; }

        public IReadOnlyList<Explosion> ActiveExplosions => activeExplosions;
        public IReadOnlyList<Enemy> Enemies => enemies;

        public event Action OnStateChanged;
        public event Action<int> OnRoundStarted;
        public event Action<IReadOnlyList<Vector2Int>> OnExplosionTriggered;
        public event Action<IReadOnlyList<Vector2Int>, bool> OnExplosionTriggeredWithCrit;
        public event Action<IReadOnlyList<Vector2Int>> OnImmolatorDetonated;
        public event Action<Coin> OnCoinCollectedEvent;
        public event Action<Coin> OnCoinDestroyedEvent;
        public event Action<Vector2Int, int> OnEnemyDamaged;
        public event Action<Enemy, bool> OnEnemyKilledEvent;
        public event Action<int> OnRoundEnded;

        public GameManager(int width = Board.DefaultWidth, int height = Board.DefaultHeight, System.Random rng = null)
        {
            this.rng = rng ?? new System.Random();
            Board = new Board(width, height);
            Player = new Player();
            Store = new StoreManager();
            Tax = new TaxManager();
            RoundEnemiesData = new RoundEnemiesData(this.rng);
            EnemyFactory = new EnemyFactory(RoundEnemiesData, this.rng);
        }

        public void StartNewGame(bool spawnEnemies = true, float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)
        {
            Store.Reset();
            Tax.Reset();
            Player.Balance = 0;
            ApplyUpgradesFromStore(baseRoundDuration);
            StartRound(1, spawnTestCoins: false, spawnEnemies: spawnEnemies);
        }

        public void StartRound(int roundNumber = 1, bool spawnTestCoins = false, bool spawnEnemies = false)
        {
            Board.Clear();
            activeExplosions.Clear();
            enemies.Clear();
            pendingWaveSpawns.Clear();
            waveSpawnTimer = 0f;
            TotalDamageDealtThisRound = 0;

            CurrentRound = Mathf.Clamp(roundNumber, 1, MaxRound);
            CurrentWaveIndex = 0;
            spawnEnemiesEnabled = spawnEnemies;
            RoundTimeRemaining = RoundDuration;
            IsRoundActive = true;
            IsPaused = false;

            Vector2Int spawnPos = new Vector2Int(Board.Width / 2, Board.Height / 2);
            Player.ResetForRound(spawnPos);
            Board.SpawnEntity(Player, spawnPos, this);

            if (spawnTestCoins)
            {
                SpawnStage2TestCoins(spawnPos);
            }

            if (spawnEnemiesEnabled)
            {
                SpawnCurrentWave();
            }

            OnRoundStarted?.Invoke(CurrentRound);
            OnStateChanged?.Invoke();
        }

        public void JumpToRound(int roundNumber)
        {
            int clamped = Mathf.Clamp(roundNumber, 1, MaxRound);
            Tax.SyncForRound(clamped);
            StartRound(clamped, spawnTestCoins: false, spawnEnemies: true);
        }

        public void SetPaused(bool paused)
        {
            if (!IsRoundActive)
            {
                IsPaused = false;
                return;
            }

            IsPaused = paused;
            OnStateChanged?.Invoke();
        }

        public void StopRound()
        {
            IsRoundActive = false;
            IsPaused = false;
            activeExplosions.Clear();
            enemies.Clear();
            pendingWaveSpawns.Clear();
            waveSpawnTimer = 0f;
            Board.Clear();
            OnStateChanged?.Invoke();
        }

        public void ApplyUpgradesFromStore(float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)
        {
            int radiusLevel = Store.GetLevel(UpgradeType.Radius);
            int timeLevel = Store.GetLevel(UpgradeType.Time);
            int speedLevel = Store.GetLevel(UpgradeType.Speed);
            int damageLevel = Store.GetLevel(UpgradeType.Damage);
            int luckLevel = Store.GetLevel(UpgradeType.Luck);

            RoundDuration = Mathf.Max(1f, baseRoundDuration + timeLevel * GameBalanceConfig.TimePerLevel);
            Player.ExplosionRadius = GameBalanceConfig.BaseExplosionRadius + radiusLevel * GameBalanceConfig.RadiusPerLevel;
            Player.ExplosionDamage = GameBalanceConfig.BaseExplosionDamage + damageLevel * GameBalanceConfig.DamagePerLevel;
            Player.ExplosionCooldown = Mathf.Max(
                GameBalanceConfig.MinExplosionCooldown,
                GameBalanceConfig.BaseExplosionCooldown * Mathf.Pow(GameBalanceConfig.SpeedCooldownMultiplier, speedLevel));
            Player.ExplosionCooldownRemaining = Mathf.Min(Player.ExplosionCooldownRemaining, Player.ExplosionCooldown);
            Player.LuckLevel = luckLevel;
        }

        public float GetCritChance()
        {
            return Mathf.Min(
                GameBalanceConfig.MaxCritChance,
                GameBalanceConfig.BaseCritChance + Player.LuckLevel * GameBalanceConfig.CritChancePerLuckLevel);
        }

        public void RecordDamageDealt(int amount)
        {
            TotalDamageDealtThisRound += Mathf.Max(0, amount);
        }

        public void SettleRoundEarnings(int settledDelta)
        {
            Player.Balance += settledDelta;
            Player.RoundEarnings = 0;
            OnStateChanged?.Invoke();
        }

        public void SetDebugRoundDuration(float duration, bool resetRemainingIfLargerOrChanged = false)
        {
            float clamped = Mathf.Max(1f, duration);
            bool changed = !Mathf.Approximately(RoundDuration, clamped);
            RoundDuration = clamped;

            if (resetRemainingIfLargerOrChanged && changed)
            {
                RoundTimeRemaining = clamped;
            }
            else if (RoundTimeRemaining > clamped)
            {
                RoundTimeRemaining = clamped;
            }
        }

        public void ApplyDebugPlayerStats(int explosionRadius, int explosionDamage, float explosionCooldown, int luckLevel)
        {
            Player.ExplosionRadius = Mathf.Max(1, explosionRadius);
            Player.ExplosionDamage = Mathf.Max(1, explosionDamage);
            Player.ExplosionCooldown = Mathf.Max(0.1f, explosionCooldown);
            Player.ExplosionCooldownRemaining = Mathf.Min(Player.ExplosionCooldownRemaining, Player.ExplosionCooldown);
            Player.LuckLevel = Mathf.Max(0, luckLevel);
        }

        public Enemy SpawnEnemy(EnemyType type, Vector2Int pos, bool applyVariation = false)
        {
            if (!Board.IsInside(pos) || Board.GetCell(pos).HasBlockingEntity())
            {
                return null;
            }

            Enemy enemy = EnemyFactory.Create(type, pos, CurrentRound, rng, applyVariation);
            enemies.Add(enemy);
            Board.SpawnEntity(enemy, pos, this);
            enemy.OnSpawned(this);
            return enemy;
        }

        public bool SpawnEnemy(Enemy enemy, Vector2Int pos)
        {
            if (enemy == null || !Board.IsInside(pos) || Board.GetCell(pos).HasBlockingEntity())
            {
                return false;
            }

            if (!enemies.Contains(enemy))
            {
                enemies.Add(enemy);
            }

            Board.SpawnEntity(enemy, pos, this);
            enemy.OnSpawned(this);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRoundActive || IsPaused)
            {
                return;
            }

            float dt = deltaTime < 0f ? 0f : deltaTime;

            Player.MoveCooldownRemaining = Mathf.Max(0f, Player.MoveCooldownRemaining - dt);
            Player.ExplosionCooldownRemaining = Mathf.Max(0f, Player.ExplosionCooldownRemaining - dt);

            for (int i = activeExplosions.Count - 1; i >= 0; i--)
            {
                Explosion explosion = activeExplosions[i];
                explosion.Tick(dt);
                if (explosion.IsExpired)
                {
                    Board.RemoveEntity(explosion);
                    activeExplosions.RemoveAt(i);
                }
            }

            if (Player.ExplosionCooldownRemaining <= 0f)
            {
                TriggerCrossExplosion();
                Player.ExplosionCooldownRemaining = Player.ExplosionCooldown;
            }

            if (spawnEnemiesEnabled && pendingWaveSpawns.Count > 0)
            {
                waveSpawnTimer -= dt;
                while (pendingWaveSpawns.Count > 0 && waveSpawnTimer <= TimerEpsilon)
                {
                    TrySpawnNextPendingEnemy();
                    waveSpawnTimer += GameBalanceConfig.WaveSpawnInterval;
                }

                if (pendingWaveSpawns.Count == 0)
                {
                    waveSpawnTimer = 0f;
                }
            }

            var enemySnapshot = new List<Enemy>(enemies);
            foreach (Enemy enemy in enemySnapshot)
            {
                if (enemy.IsAlive)
                {
                    enemy.Tick(dt, this);
                }
            }

            if (spawnEnemiesEnabled && enemies.Count == 0 && pendingWaveSpawns.Count == 0)
            {
                CurrentWaveIndex++;
                SpawnCurrentWave();
            }

            RoundTimeRemaining = Mathf.Max(0f, RoundTimeRemaining - dt);
            if (RoundTimeRemaining <= 0f)
            {
                int endedRound = CurrentRound;
                IsRoundActive = false;

                if (!AutoAdvanceOnRoundEnd)
                {
                    if (spawnEnemiesEnabled && !DeferEarningsSettlement)
                    {
                        Player.Balance += Player.RoundEarnings;
                    }

                    OnRoundEnded?.Invoke(endedRound);
                    return;
                }

                if (spawnEnemiesEnabled)
                {
                    Player.Balance += Player.RoundEarnings;
                    OnRoundEnded?.Invoke(endedRound);
                    int nextRound = endedRound >= MaxRound ? 1 : endedRound + 1;
                    StartRound(nextRound, spawnTestCoins: false, spawnEnemies: true);
                }
                else
                {
                    OnRoundEnded?.Invoke(endedRound);
                    StartRound(1, spawnTestCoins: false, spawnEnemies: false);
                }

                return;
            }

            OnStateChanged?.Invoke();
        }

        public List<Vector2Int> TriggerCrossExplosion()
        {
            var affectedCells = new List<Vector2Int>();
            Vector2Int center = Player.Position;
            bool isCritical = rng.NextDouble() < GetCritChance();
            int damage = isCritical ? Player.ExplosionDamage * 2 : Player.ExplosionDamage;

            SpawnExplosionAt(center, damage, isCritical, affectedCells);

            foreach (Vector2Int dir in CardinalDirections)
            {
                for (int step = 1; step <= Player.ExplosionRadius; step++)
                {
                    Vector2Int targetPos = center + dir * step;
                    if (!Board.IsInside(targetPos))
                    {
                        break;
                    }

                    SpawnExplosionAt(targetPos, damage, isCritical, affectedCells);
                }
            }

            OnExplosionTriggeredWithCrit?.Invoke(affectedCells, isCritical);
            OnExplosionTriggered?.Invoke(affectedCells);
            OnStateChanged?.Invoke();
            return affectedCells;
        }

        public bool TryMovePlayer(Vector2Int direction)
        {
            if (!IsRoundActive || IsPaused || activeExplosions.Count > 0 || direction == Vector2Int.zero || Player.MoveCooldownRemaining > 0f)
            {
                return false;
            }

            Player.Direction = direction;
            Vector2Int targetPos = Player.Position + direction;

            if (!Board.IsInside(targetPos))
            {
                return false;
            }

            if (!Board.TryMoveEntity(Player, targetPos, this))
            {
                return false;
            }

            Player.MoveCooldownRemaining = GameBalanceConfig.PlayerMoveCooldown;

            var enemySnapshot = new List<Enemy>(enemies);
            foreach (Enemy enemy in enemySnapshot)
            {
                if (enemy.IsAlive)
                {
                    enemy.OnPlayerMoved(direction, this);
                }
            }

            OnStateChanged?.Invoke();
            return true;
        }

        public void NotifyImmolatorDetonated(IReadOnlyList<Vector2Int> cells)
        {
            OnImmolatorDetonated?.Invoke(cells);
        }

        public void NotifyEnemyDamaged(Vector2Int position, int damage)
        {
            if (damage > 0)
            {
                OnEnemyDamaged?.Invoke(position, damage);
            }
        }

        public void OnCoinCollected(Coin coin)
        {
            OnCoinCollectedEvent?.Invoke(coin);
        }

        public void OnCoinDestroyed(Coin coin)
        {
            OnCoinDestroyedEvent?.Invoke(coin);
        }

        public void OnEnemyKilled(Enemy enemy, bool dropCoins)
        {
            enemies.Remove(enemy);

            if (dropCoins && enemy != null)
            {
                int dropCount = enemy.GetCoinDropCount(rng);
                for (int i = 0; i < dropCount; i++)
                {
                    CoinType coinType = enemy.RollCoinType(Player.LuckLevel, rng);
                    Cell dropCell = Board.GetRandomCoinDropCell(enemy.Position, rng);
                    if (dropCell != null)
                    {
                        Board.SpawnEntity(new Coin((int)coinType, coinType), dropCell.Coordinates, this);
                    }
                }
            }

            OnEnemyKilledEvent?.Invoke(enemy, dropCoins);
        }

        private void SpawnCurrentWave()
        {
            Dictionary<EnemyType, int> wave = RoundEnemiesData.BuildWave(CurrentRound, CurrentWaveIndex, rng);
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

            foreach (EnemyType type in waveList)
            {
                pendingWaveSpawns.Enqueue(type);
            }

            TrySpawnNextPendingEnemy();
            waveSpawnTimer = pendingWaveSpawns.Count > 0 ? GameBalanceConfig.WaveSpawnInterval : 0f;
        }

        private bool TrySpawnNextPendingEnemy()
        {
            if (pendingWaveSpawns.Count == 0)
            {
                return false;
            }

            EnemyType nextType = pendingWaveSpawns.Dequeue();
            List<Vector2Int> candidates = GetAvailableEnemySpawnCells();

            if (candidates.Count > 0)
            {
                Vector2Int pos = candidates[rng.Next(candidates.Count)];
                return SpawnEnemy(nextType, pos, applyVariation: true) != null;
            }

            Cell fallback = Board.GetRandomCellWithoutBlockingEntity(Player.Position, rng);
            if (fallback != null)
            {
                return SpawnEnemy(nextType, fallback.Coordinates, applyVariation: true) != null;
            }

            return false;
        }

        private List<Vector2Int> GetAvailableEnemySpawnCells()
        {
            var candidates = new List<Vector2Int>();
            Vector2Int playerPos = Player.Position;

            for (int x = 0; x < Board.Width; x++)
            {
                for (int y = 0; y < Board.Height; y++)
                {
                    int manhattan = Mathf.Abs(x - playerPos.x) + Mathf.Abs(y - playerPos.y);
                    if (manhattan < MinEnemySpawnDistanceFromPlayer)
                    {
                        continue;
                    }

                    Cell cell = Board.GetCell(x, y);
                    if (!cell.HasBlockingEntity())
                    {
                        candidates.Add(cell.Coordinates);
                    }
                }
            }

            return candidates;
        }

        private void SpawnExplosionAt(Vector2Int pos, int damage, bool isCritical, List<Vector2Int> affectedCells)
        {
            if (!Board.IsInside(pos))
            {
                return;
            }

            var explosion = new Explosion(damage, GameBalanceConfig.ExplosionDuration, isCritical);
            activeExplosions.Add(explosion);
            Board.SpawnEntity(explosion, pos, this);
            affectedCells.Add(pos);
        }

        private void SpawnStage2TestCoins(Vector2Int playerPos)
        {
            var testCoins = new (Vector2Int offset, CoinType type)[]
            {
                (new Vector2Int(2, 0), CoinType.Bronze),
                (new Vector2Int(-2, 0), CoinType.Bronze),
                (new Vector2Int(0, 3), CoinType.Silver),
                (new Vector2Int(0, -3), CoinType.Silver),
                (new Vector2Int(4, 4), CoinType.Gold),
                (new Vector2Int(-4, -4), CoinType.Gold),
                (new Vector2Int(-5, 5), CoinType.GoldenTicket)
            };

            foreach ((Vector2Int offset, CoinType type) in testCoins)
            {
                Vector2Int pos = playerPos + offset;
                if (Board.IsInside(pos) && pos != playerPos)
                {
                    Board.SpawnEntity(new Coin((int)type, type), pos, this);
                }
            }
        }
    }
}
