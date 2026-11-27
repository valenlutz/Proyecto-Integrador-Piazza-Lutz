using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class GameManager : ICombatEventSink
    {
        public const int MaxRound = 50;
        public const int MinEnemySpawnDistanceFromPlayer = WaveSpawner.MinEnemySpawnDistanceFromPlayer;

        private readonly List<Enemy> enemies = new List<Enemy>();
        private readonly System.Random rng;
        private readonly IWaveSpawner waveSpawner;
        private readonly IExplosionSystem explosionSystem;
        private bool spawnEnemiesEnabled;

        public Board Board { get; }
        public Player Player { get; }
        public StoreManager Store { get; }
        public TaxManager Tax { get; }
        public IEnemyFactory EnemyFactory { get; }
        public RoundEnemiesData RoundEnemiesData { get; }
        public int CurrentRound { get; private set; } = 1;
        public int CurrentWaveIndex => waveSpawner.CurrentWaveIndex;
        public int PendingWaveSpawnCount => waveSpawner.PendingCount;
        public float RoundDuration { get; set; } = GameBalanceConfig.BaseRoundDuration;
        public float RoundTimeRemaining { get; private set; }
        public bool IsRoundActive { get; private set; }
        public bool IsPaused { get; private set; }
        public int TotalDamageDealtThisRound { get; private set; }
        public bool AutoAdvanceOnRoundEnd { get; set; } = true;
        public bool DeferEarningsSettlement { get; set; }

        public IReadOnlyList<Explosion> ActiveExplosions => explosionSystem.ActiveExplosions;
        public IReadOnlyList<Enemy> Enemies => enemies;

        public event Action OnStateChanged;
        public event Action<int> OnRoundStarted;
        public event Action<IReadOnlyList<Vector2Int>, bool> OnExplosionTriggeredWithCrit;
        public event Action<IReadOnlyList<Vector2Int>> OnImmolatorDetonated;
        public event Action<Coin> OnCoinCollectedEvent;
        public event Action<Coin> OnCoinDestroyedEvent;
        public event Action<Vector2Int, int> OnEnemyDamaged;
        public event Action<Enemy, bool> OnEnemyKilledEvent;
        public event Action<int> OnRoundEnded;

        public GameManager(int width = Board.DefaultWidth, int height = Board.DefaultHeight, System.Random rng = null)
            : this(CreateDefaultDependencies(width, height, rng))
        {
        }

        public GameManager(
            Board board,
            Player player,
            StoreManager store,
            TaxManager tax,
            RoundEnemiesData roundEnemiesData,
            IEnemyFactory enemyFactory,
            IWaveSpawner waveSpawner,
            IExplosionSystem explosionSystem,
            System.Random rng = null)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Store = store ?? throw new ArgumentNullException(nameof(store));
            Tax = tax ?? throw new ArgumentNullException(nameof(tax));
            RoundEnemiesData = roundEnemiesData ?? throw new ArgumentNullException(nameof(roundEnemiesData));
            EnemyFactory = enemyFactory ?? throw new ArgumentNullException(nameof(enemyFactory));
            this.waveSpawner = waveSpawner ?? throw new ArgumentNullException(nameof(waveSpawner));
            this.explosionSystem = explosionSystem ?? throw new ArgumentNullException(nameof(explosionSystem));
            this.rng = rng ?? new System.Random();
        }

        private GameManager((
            Board board,
            Player player,
            StoreManager store,
            TaxManager tax,
            RoundEnemiesData roundEnemiesData,
            IEnemyFactory enemyFactory,
            IWaveSpawner waveSpawner,
            IExplosionSystem explosionSystem,
            System.Random rng) deps)
            : this(
                deps.board,
                deps.player,
                deps.store,
                deps.tax,
                deps.roundEnemiesData,
                deps.enemyFactory,
                deps.waveSpawner,
                deps.explosionSystem,
                deps.rng)
        {
        }

        private static (
            Board board,
            Player player,
            StoreManager store,
            TaxManager tax,
            RoundEnemiesData roundEnemiesData,
            IEnemyFactory enemyFactory,
            IWaveSpawner waveSpawner,
            IExplosionSystem explosionSystem,
            System.Random rng) CreateDefaultDependencies(int width, int height, System.Random rng)
        {
            System.Random sharedRng = rng ?? new System.Random();
            var roundData = new RoundEnemiesData(sharedRng);
            return (
                new Board(width, height),
                new Player(),
                new StoreManager(),
                new TaxManager(),
                roundData,
                new EnemyFactory(roundData, sharedRng),
                new WaveSpawner(roundData, sharedRng),
                new ExplosionSystem(sharedRng),
                sharedRng);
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
            explosionSystem.Clear();
            enemies.Clear();
            waveSpawner.Reset();
            TotalDamageDealtThisRound = 0;

            CurrentRound = ClampInt(roundNumber, 1, MaxRound);
            spawnEnemiesEnabled = spawnEnemies;
            RoundTimeRemaining = RoundDuration;
            IsRoundActive = true;
            IsPaused = false;

            Vector2Int spawnPos = new Vector2Int(Board.Width / 2, Board.Height / 2);
            Player.ResetForRound(spawnPos);
            Board.SpawnEntity(Player, spawnPos, this);

            if (spawnEnemiesEnabled)
            {
                waveSpawner.StartWave(CurrentRound, Board, Player.Position, SpawnWaveEnemy);
            }

            OnRoundStarted?.Invoke(CurrentRound);
            OnStateChanged?.Invoke();
        }

        public void JumpToRound(int roundNumber)
        {
            int clamped = ClampInt(roundNumber, 1, MaxRound);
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
            explosionSystem.Clear();
            enemies.Clear();
            waveSpawner.Reset();
            Board.Clear();
            OnStateChanged?.Invoke();
        }

        public void ApplyUpgradesFromStore(float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)
        {
            PlayerCombatStats stats = PlayerStatsCalculator.Calculate(Store, baseRoundDuration);
            RoundDuration = stats.RoundDuration;
            Player.ExplosionRadius = stats.ExplosionRadius;
            Player.ExplosionDamage = stats.ExplosionDamage;
            Player.ExplosionCooldown = stats.ExplosionCooldown;
            Player.ExplosionCooldownRemaining = Math.Min(Player.ExplosionCooldownRemaining, Player.ExplosionCooldown);
            Player.LuckLevel = stats.LuckLevel;
        }

        public float GetCritChance()
        {
            return PlayerStatsCalculator.CalculateCritChance(Player.LuckLevel);
        }

        public void RecordDamageDealt(int amount)
        {
            TotalDamageDealtThisRound += Math.Max(0, amount);
        }

        public void SettleRoundEarnings(int settledDelta)
        {
            Player.Balance += settledDelta;
            Player.RoundEarnings = 0;
            OnStateChanged?.Invoke();
        }

        public void SetDebugRoundDuration(float duration, bool resetRemainingIfLargerOrChanged = false)
        {
            float clamped = Math.Max(1f, duration);
            bool changed = !Approximately(RoundDuration, clamped);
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

            TickPlayerCooldowns(dt);
            TickExplosions(dt);

            if (spawnEnemiesEnabled)
            {
                waveSpawner.Tick(dt, CurrentRound, enemies.Count, Board, Player.Position, SpawnWaveEnemy);
            }

            TickEnemies(dt);

            RoundTimeRemaining = Math.Max(0f, RoundTimeRemaining - dt);
            if (RoundTimeRemaining <= 0f)
            {
                HandleRoundExpired();
                return;
            }

            OnStateChanged?.Invoke();
        }

        public List<Vector2Int> TriggerCrossExplosion()
        {
            List<Vector2Int> affectedCells = explosionSystem.TriggerCrossExplosion(
                Board,
                Player,
                this,
                out bool isCritical);

            OnExplosionTriggeredWithCrit?.Invoke(affectedCells, isCritical);
            OnStateChanged?.Invoke();
            return affectedCells;
        }

        public bool TryMovePlayer(Vector2Int direction)
        {
            if (!IsRoundActive || IsPaused || explosionSystem.HasActiveExplosions || direction == Vector2Int.zero || Player.MoveCooldownRemaining > 0f)
            {
                return false;
            }

            Player.Direction = direction;
            Vector2Int targetPos = Player.Position + direction;

            if (!Board.IsInside(targetPos) || !Board.TryMoveEntity(Player, targetPos, this))
            {
                return false;
            }

            Player.MoveCooldownRemaining = GameBalanceConfig.PlayerMoveCooldown;
            NotifyEnemiesPlayerMoved(direction);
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
                DropEnemyCoins(enemy);
            }

            OnEnemyKilledEvent?.Invoke(enemy, dropCoins);
        }

        private void TickPlayerCooldowns(float dt)
        {
            Player.MoveCooldownRemaining = Math.Max(0f, Player.MoveCooldownRemaining - dt);
            Player.ExplosionCooldownRemaining = Math.Max(0f, Player.ExplosionCooldownRemaining - dt);
        }

        private void TickExplosions(float dt)
        {
            explosionSystem.Tick(dt, Board);

            if (Player.ExplosionCooldownRemaining <= 0f)
            {
                TriggerCrossExplosion();
                Player.ExplosionCooldownRemaining = Player.ExplosionCooldown;
            }
        }

        private void TickEnemies(float dt)
        {
            var enemySnapshot = new List<Enemy>(enemies);
            foreach (Enemy enemy in enemySnapshot)
            {
                if (enemy.IsAlive)
                {
                    enemy.Tick(dt, this);
                }
            }
        }

        private void HandleRoundExpired()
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
        }

        private void NotifyEnemiesPlayerMoved(Vector2Int direction)
        {
            var enemySnapshot = new List<Enemy>(enemies);
            foreach (Enemy enemy in enemySnapshot)
            {
                if (enemy.IsAlive)
                {
                    enemy.OnPlayerMoved(direction, this);
                }
            }
        }

        private void DropEnemyCoins(Enemy enemy)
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

        private Enemy SpawnWaveEnemy(EnemyType type, Vector2Int pos, bool applyVariation)
        {
            return SpawnEnemy(type, pos, applyVariation);
        }

        private static int ClampInt(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static bool Approximately(float a, float b)
        {
            return Math.Abs(a - b) <= 1e-6f;
        }
    }
}
