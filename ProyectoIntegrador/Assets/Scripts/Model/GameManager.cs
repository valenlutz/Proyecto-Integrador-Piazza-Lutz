using System;
using System.Collections.Generic;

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
        public float RoundDuration { get; private set; } = GameBalanceConfig.BaseRoundDuration;
        public float RoundTimeRemaining { get; private set; }
        public bool IsRoundActive { get; private set; }
        public bool IsPaused { get; private set; }
        public int TotalDamageDealtThisRound { get; private set; }
        public RoundEndBehavior RoundEndBehavior { get; }

        public IReadOnlyList<Explosion> ActiveExplosions => explosionSystem.ActiveExplosions;
        public IReadOnlyList<Enemy> Enemies => enemies;

        public event Action OnStateChanged;
        public event Action<int> OnRoundStarted;
        public event Action<IReadOnlyList<GridPos>, bool> OnExplosionTriggeredWithCrit;
        public event Action<IReadOnlyList<GridPos>> OnImmolatorDetonated;
        public event Action<Coin> OnCoinCollectedEvent;
        public event Action<Coin> OnCoinDestroyedEvent;
        public event Action<GridPos, int, bool> OnEnemyDamaged;
        public event Action<Enemy, bool> OnEnemyKilledEvent;
        public event Action<int> OnRoundEnded;

        public GameManager(
            int width = Board.DefaultWidth,
            int height = Board.DefaultHeight,
            System.Random rng = null,
            RoundEndBehavior roundEndBehavior = RoundEndBehavior.AutoAdvance)
            : this(CreateDefaultDependencies(width, height, rng), roundEndBehavior)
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
            System.Random rng = null,
            RoundEndBehavior roundEndBehavior = RoundEndBehavior.AutoAdvance)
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
            RoundEndBehavior = roundEndBehavior;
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
            System.Random rng) deps,
            RoundEndBehavior roundEndBehavior)
            : this(
                deps.board,
                deps.player,
                deps.store,
                deps.tax,
                deps.roundEnemiesData,
                deps.enemyFactory,
                deps.waveSpawner,
                deps.explosionSystem,
                deps.rng,
                roundEndBehavior)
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
            Player.SetBalance(0);
            ApplyUpgradesFromStore(baseRoundDuration);
            StartRound(1, spawnTestCoins: false, spawnEnemies: spawnEnemies);
        }

        public SaveData ExportSaveData(string languageCode = "es")
        {
            return new SaveData
            {
                CurrentRound = CurrentRound,
                Balance = Player.Balance,
                NextTaxAmount = Tax.CurrentTax,
                RadiusLevel = Store.GetLevel(UpgradeType.Radius),
                TimeLevel = Store.GetLevel(UpgradeType.Time),
                SpeedLevel = Store.GetLevel(UpgradeType.Speed),
                DamageLevel = Store.GetLevel(UpgradeType.Damage),
                LuckLevel = Store.GetLevel(UpgradeType.Luck),
                LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? "es" : languageCode
            };
        }

        public bool LoadGame(
            SaveData data,
            bool spawnEnemies = true,
            float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)
        {
            if (data == null || !data.IsValid())
            {
                return false;
            }

            var levels = new Dictionary<UpgradeType, int>
            {
                { UpgradeType.Radius, Math.Max(0, data.RadiusLevel) },
                { UpgradeType.Time, Math.Max(0, data.TimeLevel) },
                { UpgradeType.Speed, Math.Max(0, data.SpeedLevel) },
                { UpgradeType.Damage, Math.Max(0, data.DamageLevel) },
                { UpgradeType.Luck, Math.Max(0, data.LuckLevel) }
            };

            Store.LoadLevels(levels);
            ApplyUpgradesFromStore(baseRoundDuration);
            Player.SetBalance(data.Balance);
            Tax.RestoreTax(data.CurrentRound, data.NextTaxAmount);

            StartRound(data.CurrentRound, spawnTestCoins: false, spawnEnemies: spawnEnemies);
            return true;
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

            GridPos spawnPos = new GridPos(Board.Width / 2, Board.Height / 2);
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

        public void ApplyUpgradesFromStore(
            float baseRoundDuration = GameBalanceConfig.BaseRoundDuration,
            bool resetRemainingIfChanged = false)
        {
            PlayerCombatStats stats = PlayerStatsCalculator.Calculate(Store, baseRoundDuration);
            bool durationChanged = !Approximately(RoundDuration, stats.RoundDuration);
            RoundDuration = stats.RoundDuration;

            if (resetRemainingIfChanged && durationChanged)
            {
                RoundTimeRemaining = stats.RoundDuration;
            }
            else if (RoundTimeRemaining > stats.RoundDuration)
            {
                RoundTimeRemaining = stats.RoundDuration;
            }

            Player.ApplyCombatStats(stats);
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
            Player.SettleEarnings(settledDelta);
            OnStateChanged?.Invoke();
        }

        public Enemy SpawnEnemy(EnemyType type, GridPos pos, bool applyVariation = false)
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

        public bool SpawnEnemy(Enemy enemy, GridPos pos)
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

        public List<GridPos> TriggerCrossExplosion()
        {
            List<GridPos> affectedCells = explosionSystem.TriggerCrossExplosion(
                Board,
                Player,
                this,
                out bool isCritical);

            OnExplosionTriggeredWithCrit?.Invoke(affectedCells, isCritical);
            OnStateChanged?.Invoke();
            return affectedCells;
        }

        public bool TryMovePlayer(GridPos direction)
        {
            if (!IsRoundActive || IsPaused || explosionSystem.HasActiveExplosions || direction == GridPos.zero || Player.MoveCooldownRemaining > 0f)
            {
                return false;
            }

            Player.SetDirection(direction);
            GridPos targetPos = Player.Position + direction;

            if (!Board.IsInside(targetPos) || !Board.TryMoveEntity(Player, targetPos, this))
            {
                return false;
            }

            Player.StartMoveCooldown(GameBalanceConfig.PlayerMoveCooldown);
            NotifyEnemiesPlayerMoved(direction);
            OnStateChanged?.Invoke();
            return true;
        }

        public void NotifyImmolatorDetonated(IReadOnlyList<GridPos> cells)
        {
            OnImmolatorDetonated?.Invoke(cells);
        }

        public void NotifyEnemyDamaged(GridPos position, int damage, bool isCritical)
        {
            if (damage > 0)
            {
                OnEnemyDamaged?.Invoke(position, damage, isCritical);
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
            Player.TickCooldowns(dt);
        }

        private void TickExplosions(float dt)
        {
            explosionSystem.Tick(dt, Board);

            if (Player.ExplosionCooldownRemaining <= 0f)
            {
                TriggerCrossExplosion();
                Player.ResetExplosionCooldown();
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

            if (RoundEndBehavior != RoundEndBehavior.AutoAdvance)
            {
                if (spawnEnemiesEnabled && RoundEndBehavior == RoundEndBehavior.WaitAndSettle)
                {
                    Player.SettleRoundEarningsToBalance();
                }

                OnRoundEnded?.Invoke(endedRound);
                return;
            }

            if (spawnEnemiesEnabled)
            {
                Player.SettleRoundEarningsToBalance();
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

        private void NotifyEnemiesPlayerMoved(GridPos direction)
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

        private Enemy SpawnWaveEnemy(EnemyType type, GridPos pos, bool applyVariation)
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
