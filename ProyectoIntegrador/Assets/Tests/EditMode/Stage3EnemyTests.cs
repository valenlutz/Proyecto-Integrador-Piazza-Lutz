using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests
{
    [TestFixture]
    public class Stage3EnemyTests
    {
        private class Stage3MockGameView : IGameView
        {
            public bool IsVisible { get; private set; } = true;
            public int RenderBoardCalls { get; private set; }
            public int UpdateHudCalls { get; private set; }
            public int ImmolatorDetonationCalls { get; private set; }
            public int LastRound { get; private set; }
            public IReadOnlyList<GridPos> LastDetonationCells { get; private set; }

            public void Show() => IsVisible = true;

            public void Hide() => IsVisible = false;

            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player)
            {
                RenderBoardCalls++;
            }

            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt)
            {
                UpdateHudCalls++;
                LastRound = round;
            }

            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical) { }

            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells)
            {
                ImmolatorDetonationCalls++;
                LastDetonationCells = cells;
            }

            public void ShowCoinCollectedEffect(GridPos position, int value) { }

            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public event Action OnPauseClicked { add { } remove { } }
        }

        [Test]
        public void EnemyFactory_CreatesAllTenTypesWithExactStatsAndRoundHpScaling()
        {
            var data = new RoundEnemiesData(new System.Random(1));
            var factory = new EnemyFactory(data, new System.Random(1));

            var expected = new (EnemyType type, int baseHp, float speed, int unlockRound)[]
            {
                (EnemyType.Basic, 20, 1.2f, 1),
                (EnemyType.Evasive, 30, 1.8f, 6),
                (EnemyType.Greedy, 30, 1.8f, 11),
                (EnemyType.Tank, 90, 0.7f, 16),
                (EnemyType.Ghost, 40, 1.6f, 21),
                (EnemyType.Fast, 20, 3.2f, 26),
                (EnemyType.Mimic, 45, 0f, 31),
                (EnemyType.Immolator, 40, 1.5f, 36),
                (EnemyType.ToothDecay, 50, 1.3f, 41),
                (EnemyType.Teleporter, 55, 1.7f, 46)
            };

            foreach (var entry in expected)
            {
                Enemy atUnlock = factory.Create(entry.type, new GridPos(2, 2), entry.unlockRound);
                Assert.IsNotNull(atUnlock);
                Assert.AreEqual(entry.type, atUnlock.Type);
                Assert.AreEqual(entry.baseHp, atUnlock.Health);
                Assert.AreEqual(entry.baseHp, atUnlock.MaxHealth);
                Assert.AreEqual(entry.speed, atUnlock.Speed, 0.001f);

                int laterRound = Mathf.Min(50, entry.unlockRound + 10);
                int expectedScaled = Mathf.RoundToInt(entry.baseHp * (1f + (laterRound - entry.unlockRound) * 0.04f));
                Enemy scaled = factory.Create(entry.type, new GridPos(2, 2), laterRound);
                Assert.AreEqual(expectedScaled, scaled.Health);
            }
        }

        [Test]
        public void BasicFastAndTankEnemies_MoveAtConfiguredSpeedsAndTankDropsMoreCoins()
        {
            var rng = new System.Random(123);
            var gm = new GameManager(rng: rng);
            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            var basic = new BasicEnemy(rng: new System.Random(1));
            var fast = new FastEnemy(rng: new System.Random(2));
            var tank = new TankEnemy(rng: new System.Random(3));

            gm.SpawnEnemy(basic, new GridPos(2, 2));
            gm.SpawnEnemy(fast, new GridPos(15, 15));
            gm.SpawnEnemy(tank, new GridPos(5, 15));

            // Before 1/1.2 = 0.833s, Basic has not moved yet; Fast (3.2/s -> 0.3125s) already moved
            GridPos basicStart = basic.Position;
            GridPos fastStart = fast.Position;
            GridPos tankStart = tank.Position;

            basic.Tick(0.4f, gm);
            fast.Tick(0.4f, gm);
            tank.Tick(1.0f, gm);

            Assert.AreEqual(basicStart, basic.Position);
            Assert.AreNotEqual(fastStart, fast.Position);
            Assert.AreEqual(tankStart, tank.Position);

            // Finish Basic move interval (0.4 + 0.5 >= 0.833s) and Tank interval (1.0 + 0.5 >= 1.428s)
            basic.Tick(0.5f, gm);
            tank.Tick(0.5f, gm);
            Assert.AreNotEqual(basicStart, basic.Position);
            Assert.AreNotEqual(tankStart, tank.Position);

            // Tank drops 3-4 coins
            var dropRng = new System.Random(77);
            for (int i = 0; i < 20; i++)
            {
                int count = tank.GetCoinDropCount(dropRng);
                Assert.GreaterOrEqual(count, 3);
                Assert.LessOrEqual(count, 4);
            }
        }

        [Test]
        public void EvasiveEnemy_MovesAwayFromPlayerWhenWithinSixTiles()
        {
            var gm = new GameManager(rng: new System.Random(42));
            gm.StartRound(6, spawnTestCoins: false, spawnEnemies: false);

            var evasive = new EvasiveEnemy(rng: new System.Random(42));
            GridPos startPos = gm.Player.Position + new GridPos(0, 3); // distance 3 <= 6
            gm.SpawnEnemy(evasive, startPos);

            int initialDist = Mathf.Abs(startPos.x - gm.Player.Position.x) + Mathf.Abs(startPos.y - gm.Player.Position.y);
            evasive.Tick(0.6f, gm); // 1 / 1.8 = 0.556s

            int newDist = Mathf.Abs(evasive.Position.x - gm.Player.Position.x) + Mathf.Abs(evasive.Position.y - gm.Player.Position.y);
            Assert.Greater(newDist, initialDist);
        }

        [Test]
        public void GhostEnemy_Alternates3sVisibleAnd2sInvisibleInvulnerability()
        {
            var gm = new GameManager(rng: new System.Random(7));
            gm.StartRound(21, spawnTestCoins: false, spawnEnemies: false);

            var ghost = new GhostEnemy(rng: new System.Random(7));
            var pos = new GridPos(4, 4);
            gm.SpawnEnemy(ghost, pos);

            Assert.IsFalse(ghost.IsInvisible);
            Assert.IsFalse(ghost.IsInvulnerable);

            // Still visible at 2.9s -> takes damage
            ghost.Tick(2.9f, gm);
            Assert.IsFalse(ghost.IsInvisible);
            ghost.TakeDamage(10, gm.Board.GetCell(ghost.Position), gm);
            Assert.AreEqual(30, ghost.Health);

            // Crosses 3.0s -> invisible and invulnerable for 2.0s
            ghost.Tick(0.15f, gm);
            Assert.IsTrue(ghost.IsInvisible);
            Assert.IsTrue(ghost.IsInvulnerable);

            // Direct damage AND Explosion on its cell are ignored while invisible
            ghost.TakeDamage(100, gm.Board.GetCell(ghost.Position), gm);
            gm.Board.SpawnEntity(new Explosion(50), ghost.Position, gm);
            Assert.AreEqual(30, ghost.Health);
            Assert.IsTrue(ghost.IsAlive);

            // After 2.0s invisible phase ends (total > 5.0s) -> vulnerable again
            ghost.Tick(2.0f, gm);
            Assert.IsFalse(ghost.IsInvisible);
            ghost.TakeDamage(30, gm.Board.GetCell(ghost.Position), gm);
            Assert.IsFalse(ghost.IsAlive);
        }

        [Test]
        public void GreedyEnemy_ConsumesCoinWhenAlone_AndCoinSurvivesIfExplosionKillsGreedy()
        {
            // Case 1: Greedy steps toward nearest Coin and consumes it
            var gm = new GameManager(rng: new System.Random(9));
            gm.StartRound(11, spawnTestCoins: false, spawnEnemies: false);

            var coinPos = new GridPos(4, 5);
            gm.Board.SpawnEntity(new Coin(50, CoinType.Gold), coinPos, gm);
            var greedy = new GreedyEnemy(rng: new System.Random(9));
            gm.SpawnEnemy(greedy, new GridPos(3, 5));

            Coin destroyed = null;
            gm.OnCoinDestroyedEvent += c => destroyed = c;

            greedy.Tick(0.6f, gm);
            Assert.AreEqual(coinPos, greedy.Position);
            Assert.IsNull(gm.Board.GetCell(coinPos).GetEntity<Coin>());
            Assert.IsNotNull(destroyed);
            Assert.AreEqual(0, gm.Player.RoundEarnings);

            // Case 2: Explosion + Greedy + Coin in same cell -> Explosion kills Greedy first, Coin survives
            var gm2 = new GameManager(rng: new System.Random(10));
            gm2.StartRound(11, spawnTestCoins: false, spawnEnemies: false);

            var conflictPos = new GridPos(6, 6);
            var survivingCoin = new Coin(50, CoinType.Gold);
            gm2.Board.SpawnEntity(survivingCoin, conflictPos, gm2);
            gm2.Board.SpawnEntity(new Explosion(30), conflictPos, gm2);
            var doomedGreedy = new GreedyEnemy(health: 30, rng: new System.Random(10));
            gm2.SpawnEnemy(doomedGreedy, conflictPos);

            Assert.IsFalse(doomedGreedy.IsAlive);
            Assert.AreSame(survivingCoin, gm2.Board.GetCell(conflictPos).GetEntity<Coin>());
        }

        [Test]
        public void MimicEnemy_MirrorsValidPlayerMoveAndRespectsBlocking()
        {
            var gm = new GameManager(rng: new System.Random(15));
            gm.StartRound(31, spawnTestCoins: false, spawnEnemies: false);

            var mimic = new MimicEnemy(rng: new System.Random(15));
            gm.SpawnEnemy(mimic, new GridPos(5, 5));

            // Reactive immediate opposite movement (-direction) without needing mimic.Tick
            Assert.IsTrue(gm.TryMovePlayer(GridPos.left));
            Assert.AreEqual(new GridPos(6, 5), mimic.Position);

            // Does not move on its own tick
            mimic.Tick(2.0f, gm);
            Assert.AreEqual(new GridPos(6, 5), mimic.Position);

            // Reset player cooldown and block mimic's opposite (+right) cell with another enemy
            gm.Tick(GameBalanceConfig.PlayerMoveCooldown);
            var blocker = new BasicEnemy();
            gm.SpawnEnemy(blocker, new GridPos(7, 5));

            Assert.IsTrue(gm.TryMovePlayer(GridPos.left));
            Assert.AreEqual(new GridPos(6, 5), mimic.Position);

            // Blocked step is NOT queued as a stale move once the blocker is removed
            gm.Board.RemoveEntity(blocker);
            mimic.Tick(2.0f, gm);
            Assert.AreEqual(new GridPos(6, 5), mimic.Position);

            // Wall blocking at east edge without queuing a stale move
            var edgeMimic = new MimicEnemy(rng: new System.Random(16));
            gm.SpawnEnemy(edgeMimic, new GridPos(19, 5));
            gm.Tick(GameBalanceConfig.PlayerMoveCooldown);
            Assert.IsTrue(gm.TryMovePlayer(GridPos.left));
            Assert.AreEqual(new GridPos(19, 5), edgeMimic.Position);
            Assert.AreEqual(new GridPos(7, 5), mimic.Position);
            edgeMimic.Tick(2.0f, gm);
            Assert.AreEqual(new GridPos(19, 5), edgeMimic.Position);

            // When player movement is frozen during an active explosion, neither player nor mimic moves
            gm.Tick(GameBalanceConfig.PlayerMoveCooldown);
            gm.TriggerCrossExplosion();
            Assert.Greater(gm.ActiveExplosions.Count, 0);
            Assert.IsFalse(gm.TryMovePlayer(GridPos.up));
            Assert.AreEqual(new GridPos(7, 5), mimic.Position);
        }

        [Test]
        public void ImmolatorEnemy_DetonatesAfter5s_KillsNearbyWithoutCoinsDestroysBrittleSparesPlayer()
        {
            var gm = new GameManager(rng: new System.Random(21));
            gm.StartRound(36, spawnTestCoins: false, spawnEnemies: false);

            // Player is at (10, 10); place Immolator at (10, 11) so Player is inside radius-2 cross
            var immolatorPos = new GridPos(10, 11);
            var immolator = new ImmolatorEnemy(rng: new System.Random(21));
            gm.SpawnEnemy(immolator, immolatorPos);

            var victimInCross = new BasicEnemy();
            var survivorOutsideArm = new BasicEnemy();
            var survivorDiagonal = new BasicEnemy();
            gm.SpawnEnemy(victimInCross, new GridPos(12, 11));     // 2 east (in cross)
            gm.SpawnEnemy(survivorOutsideArm, new GridPos(13, 11)); // 3 east (out)
            gm.SpawnEnemy(survivorDiagonal, new GridPos(11, 12));   // diagonal (out)

            var brittleCoin = new Coin(15, CoinType.Silver) { IsBrittle = true };
            var normalCoin = new Coin(50, CoinType.Gold) { IsBrittle = false };
            gm.Board.SpawnEntity(brittleCoin, new GridPos(10, 12), gm);
            gm.Board.SpawnEntity(normalCoin, new GridPos(8, 11), gm);

            IReadOnlyList<GridPos> detonatedCells = null;
            var killedDrops = new List<(Enemy enemy, bool dropCoins)>();
            gm.OnImmolatorDetonated += cells => detonatedCells = cells;
            gm.OnEnemyKilledEvent += (enemy, drop) => killedDrops.Add((enemy, drop));

            // Keep immolator in place before detonation to test deterministic cross
            immolator.Tick(0.5f, gm);
            Assert.IsTrue(immolator.IsAlive);
            Assert.Greater(immolator.DetonationTimeRemaining, 0f);

            // Advance remaining 4.5s to trigger detonation
            immolator.Tick(4.5f, gm);

            Assert.AreEqual(0f, immolator.DetonationTimeRemaining, 0.0001f);
            Assert.IsFalse(immolator.IsAlive);
            Assert.IsFalse(victimInCross.IsAlive);
            Assert.IsTrue(survivorOutsideArm.IsAlive);
            Assert.IsTrue(survivorDiagonal.IsAlive);

            // Player must remain unharmed on the board
            Assert.AreSame(gm.Player, gm.Board.GetCell(10, 10).GetEntity<Player>());

            // Brittle coin destroyed, normal coin preserved
            Assert.IsNull(gm.Board.GetCell(10, 12).GetEntity<Coin>());
            Assert.AreSame(normalCoin, gm.Board.GetCell(8, 11).GetEntity<Coin>());

            // Neither Immolator nor victim dropped coins
            Assert.IsNotNull(detonatedCells);
            CollectionAssert.Contains(detonatedCells, immolatorPos);
            CollectionAssert.Contains(detonatedCells, new GridPos(12, 11));
            CollectionAssert.Contains(detonatedCells, new GridPos(10, 10));
            foreach (var entry in killedDrops)
            {
                Assert.IsFalse(entry.dropCoins);
            }

            // If killed by player's Explosion BEFORE detonating, Immolator DOES drop coins
            var gm2 = new GameManager(rng: new System.Random(22));
            gm2.StartRound(36, spawnTestCoins: false, spawnEnemies: false);
            var earlyImmolator = new ImmolatorEnemy(health: 20, rng: new System.Random(22));
            gm2.SpawnEnemy(earlyImmolator, new GridPos(4, 4));
            bool earlyDropFlag = false;
            gm2.OnEnemyKilledEvent += (_, drop) => earlyDropFlag = drop;
            gm2.Board.SpawnEntity(new Explosion(20), new GridPos(4, 4), gm2);
            Assert.IsFalse(earlyImmolator.IsAlive);
            Assert.IsTrue(earlyDropFlag);
        }

        [Test]
        public void ToothDecayEnemy_MarksCoinsBrittleOnSpawnAndMove_AndExplosionDestroysBrittleCoins()
        {
            var gm = new GameManager(rng: new System.Random(33));
            gm.StartRound(41, spawnTestCoins: false, spawnEnemies: false);

            var nearCoin = new Coin(15, CoinType.Silver);
            var farCoin = new Coin(50, CoinType.Gold);
            gm.Board.SpawnEntity(nearCoin, new GridPos(6, 5), gm);
            gm.Board.SpawnEntity(farCoin, new GridPos(9, 5), gm);

            var decay = new ToothDecayEnemy(rng: new System.Random(33));
            gm.SpawnEnemy(decay, new GridPos(5, 5));

            // Adjacent coin turns brittle immediately on spawn; far coin remains intact
            Assert.IsTrue(nearCoin.IsBrittle);
            Assert.IsTrue(nearCoin.IsDestructibleByExplosion);
            Assert.IsFalse(farCoin.IsBrittle);

            // Destroy nearCoin via Explosion so ToothDecay seeks farCoin
            Coin destroyedNear = null;
            gm.OnCoinDestroyedEvent += c => destroyedNear = c;
            gm.Board.SpawnEntity(new Explosion(20), new GridPos(6, 5), gm);
            Assert.AreSame(nearCoin, destroyedNear);
            Assert.IsNull(gm.Board.GetCell(6, 5).GetEntity<Coin>());

            // Tick ToothDecay until it steps close enough to turn farCoin brittle
            for (int i = 0; i < 6 && !farCoin.IsBrittle; i++)
            {
                decay.Tick(0.8f, gm);
            }

            Assert.IsTrue(farCoin.IsBrittle);
        }

        [Test]
        public void TeleporterEnemy_TeleportsToFreeCellOnNonLethalDamage_AndDiesOnLethalDamage()
        {
            var gm = new GameManager(rng: new System.Random(55));
            gm.StartRound(46, spawnTestCoins: false, spawnEnemies: false);

            var teleporter = new TeleporterEnemy(health: 55, rng: new System.Random(55));
            var startPos = new GridPos(5, 5);
            gm.SpawnEnemy(teleporter, startPos);
            Assert.AreEqual(0f, teleporter.TeleportAppearRemaining, 0.001f);

            gm.Board.SpawnEntity(new Explosion(20), startPos, gm);

            Assert.IsTrue(teleporter.IsAlive);
            Assert.AreEqual(35, teleporter.Health);
            Assert.AreNotEqual(startPos, teleporter.Position);
            Assert.AreEqual(TeleporterEnemy.TeleportAppearDuration, teleporter.TeleportAppearRemaining, 0.001f);
            Assert.IsNull(gm.Board.GetCell(startPos).GetEntity<TeleporterEnemy>());
            Assert.AreSame(teleporter, gm.Board.GetCell(teleporter.Position).GetEntity<TeleporterEnemy>());
            Assert.AreNotEqual(gm.Player.Position, teleporter.Position);

            teleporter.Tick(0.2f, gm);
            Assert.AreEqual(TeleporterEnemy.TeleportAppearDuration - 0.2f, teleporter.TeleportAppearRemaining, 0.001f);
            teleporter.Tick(0.3f, gm);
            Assert.AreEqual(0f, teleporter.TeleportAppearRemaining, 0.001f);

            // Lethal damage kills instead of teleporting
            GridPos preLethalPos = teleporter.Position;
            gm.Board.SpawnEntity(new Explosion(40), preLethalPos, gm);
            Assert.IsFalse(teleporter.IsAlive);
            Assert.IsNull(gm.Board.GetCell(preLethalPos).GetEntity<TeleporterEnemy>());
        }

        [Test]
        public void RoundEnemiesData_UnlocksAtExpectedRounds_GuaranteesNewType_AndCapsAt35()
        {
            var data = new RoundEnemiesData(new System.Random(99));

            var unlockMap = new (EnemyType type, int round)[]
            {
                (EnemyType.Basic, 1),
                (EnemyType.Evasive, 6),
                (EnemyType.Greedy, 11),
                (EnemyType.Tank, 16),
                (EnemyType.Ghost, 21),
                (EnemyType.Fast, 26),
                (EnemyType.Mimic, 31),
                (EnemyType.Immolator, 36),
                (EnemyType.ToothDecay, 41),
                (EnemyType.Teleporter, 46)
            };

            for (int i = 0; i < unlockMap.Length; i++)
            {
                EnemyType type = unlockMap[i].type;
                int unlockRound = unlockMap[i].round;

                Assert.AreEqual(unlockRound, data.GetUnlockRound(type));
                Assert.AreEqual(i + 1, data.GetUnlockedTypes(unlockRound).Count);

                Dictionary<EnemyType, int> wave = data.BuildWave(unlockRound, 0);
                Assert.IsTrue(wave.ContainsKey(type));
                Assert.GreaterOrEqual(wave[type], 1);
            }

            Dictionary<EnemyType, int> maxWave = data.BuildWave(50, 10);
            int total = 0;
            foreach (int count in maxWave.Values)
            {
                total += count;
            }

            Assert.LessOrEqual(total, RoundEnemiesData.MaxSimultaneousEnemies);
            Assert.AreEqual(35, total);
        }

        [Test]
        public void CoinDrops_OnEnemyKill_SpawnCoinsAndGoldenTicketWithDeterministicSeed()
        {
            // Find a deterministic seed whose first NextDouble() is < 0.01 for GoldenTicket drop
            int goldenSeed = -1;
            for (int s = 0; s < 5000; s++)
            {
                if (new System.Random(s).NextDouble() < 0.01)
                {
                    goldenSeed = s;
                    break;
                }
            }

            Assert.GreaterOrEqual(goldenSeed, 0);

            var gm = new GameManager(rng: new System.Random(goldenSeed));
            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            var enemyPos = new GridPos(5, 5);
            var enemy = new BasicEnemy(health: 20, rng: new System.Random(goldenSeed));
            gm.SpawnEnemy(enemy, enemyPos);

            // Kill enemy via Explosion; RNG first NextDouble() < 0.01 rolls GoldenTicket
            gm.Board.SpawnEntity(new Explosion(20), enemyPos, gm);
            Assert.IsFalse(enemy.IsAlive);

            Coin dropped = FindFirstCoinInNeighborhood(gm.Board, enemyPos);
            Assert.IsNotNull(dropped);
            Assert.AreEqual(CoinType.GoldenTicket, dropped.Type);
            Assert.AreEqual(100, dropped.Value);

            // Verify ~1% GoldenTicket rate across 2000 deterministic rolls
            var statRng = new System.Random(12345);
            int tickets = 0;
            for (int i = 0; i < 2000; i++)
            {
                if (enemy.RollCoinType(0, statRng) == CoinType.GoldenTicket)
                {
                    tickets++;
                }
            }

            Assert.Greater(tickets, 0);
            Assert.Less(tickets, 60);
        }

        [Test]
        public void ApplySpawnVariation_JittersSpeedOffsetsTimersAndRandomizesSpecialPhases()
        {
            var data = new RoundEnemiesData(new System.Random(7));
            var factory = new EnemyFactory(data, new System.Random(7));

            // BasicEnemy: Speed within +/-7% of 1.2f, MoveTimerValue in [0, 1/Speed)
            float minSpeed = 1.2f * (1f - GameBalanceConfig.EnemySpeedJitter) - 0.0001f;
            float maxSpeed = 1.2f * (1f + GameBalanceConfig.EnemySpeedJitter) + 0.0001f;
            float observedMinSpeed = float.MaxValue;
            float observedMaxSpeed = float.MinValue;
            float observedMaxTimer = 0f;

            for (int i = 0; i < 20; i++)
            {
                Enemy basic = factory.Create(EnemyType.Basic, new GridPos(2, 2), 1, new System.Random(100 + i), applyVariation: true);
                Assert.GreaterOrEqual(basic.Speed, minSpeed);
                Assert.LessOrEqual(basic.Speed, maxSpeed);
                Assert.GreaterOrEqual(basic.MoveTimerValue, 0f);
                Assert.Less(basic.MoveTimerValue, 1f / basic.Speed);

                observedMinSpeed = Mathf.Min(observedMinSpeed, basic.Speed);
                observedMaxSpeed = Mathf.Max(observedMaxSpeed, basic.Speed);
                observedMaxTimer = Mathf.Max(observedMaxTimer, basic.MoveTimerValue);
            }

            Assert.Greater(observedMaxSpeed - observedMinSpeed, 0.01f);
            Assert.Greater(observedMaxTimer, 0.1f);

            // MimicEnemy: keeps Speed == 0f and MoveTimerValue == 0f even with applyVariation: true
            Enemy mimic = factory.Create(EnemyType.Mimic, new GridPos(3, 3), 31, new System.Random(55), applyVariation: true);
            Assert.AreEqual(0f, mimic.Speed);
            Assert.AreEqual(0f, mimic.MoveTimerValue);

            // ImmolatorEnemy: fuse randomized within [4.2f, 5.8f]
            float minFuse = float.MaxValue;
            float maxFuse = float.MinValue;
            for (int i = 0; i < 20; i++)
            {
                var immolator = (ImmolatorEnemy)factory.Create(EnemyType.Immolator, new GridPos(4, 4), 36, new System.Random(200 + i), applyVariation: true);
                Assert.GreaterOrEqual(immolator.DetonationTimeRemaining, 4.2f);
                Assert.LessOrEqual(immolator.DetonationTimeRemaining, 5.8f);
                minFuse = Mathf.Min(minFuse, immolator.DetonationTimeRemaining);
                maxFuse = Mathf.Max(maxFuse, immolator.DetonationTimeRemaining);
            }

            Assert.Less(minFuse, 5.0f);
            Assert.Greater(maxFuse, 5.0f);

            // GhostEnemy: phase randomized across the 5s cycle (both visible and invisible starts occur)
            bool sawVisible = false;
            bool sawInvisible = false;
            for (int i = 0; i < 30; i++)
            {
                var ghost = (GhostEnemy)factory.Create(EnemyType.Ghost, new GridPos(5, 5), 21, new System.Random(300 + i), applyVariation: true);
                if (ghost.IsInvisible)
                {
                    sawInvisible = true;
                }
                else
                {
                    sawVisible = true;
                }
            }

            Assert.IsTrue(sawVisible);
            Assert.IsTrue(sawInvisible);
        }

        [Test]
        public void Stage3RoundProgression_AndPresenterDebugControls_WorkEndToEnd()
        {
            var gm = new GameManager(rng: new System.Random(101));
            var view = new Stage3MockGameView();
            var gamePresenter = new GamePresenter(gm, view);
            var inputPresenter = new InputPresenter(gm, gamePresenter);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: true);
            // Round 1 wave 0 has 4 enemies: 1 spawns immediately, 3 remain queued for staggered 0.2s spawns
            Assert.AreEqual(1, gm.Enemies.Count);
            Assert.AreEqual(3, gm.PendingWaveSpawnCount);
            foreach (Enemy e in gm.Enemies)
            {
                int dist = Mathf.Abs(e.Position.x - gm.Player.Position.x) + Mathf.Abs(e.Position.y - gm.Player.Position.y);
                Assert.GreaterOrEqual(dist, GameManager.MinEnemySpawnDistanceFromPlayer);
            }

            // Killing the initial enemy while PendingWaveSpawnCount > 0 must NOT advance to Wave 1 yet
            Enemy firstEnemy = gm.Enemies[0];
            firstEnemy.TakeDamage(firstEnemy.MaxHealth, gm.Board.GetCell(firstEnemy.Position), gm, dropCoins: false);
            Assert.AreEqual(0, gm.Enemies.Count);

            gm.Tick(0.05f);
            Assert.AreEqual(0, gm.CurrentWaveIndex);
            Assert.AreEqual(3, gm.PendingWaveSpawnCount);

            // Draining in 0.2s intervals spawns all remaining queued enemies
            gm.Tick(0.15f);
            Assert.AreEqual(2, gm.PendingWaveSpawnCount);
            Assert.AreEqual(1, gm.Enemies.Count);

            gm.Tick(0.2f);
            Assert.AreEqual(1, gm.PendingWaveSpawnCount);
            Assert.AreEqual(2, gm.Enemies.Count);

            gm.Tick(0.2f);
            Assert.AreEqual(0, gm.PendingWaveSpawnCount);
            Assert.AreEqual(3, gm.Enemies.Count);
            Assert.AreEqual(0, gm.CurrentWaveIndex);

            foreach (Enemy e in gm.Enemies)
            {
                int dist = Mathf.Abs(e.Position.x - gm.Player.Position.x) + Mathf.Abs(e.Position.y - gm.Player.Position.y);
                Assert.GreaterOrEqual(dist, GameManager.MinEnemySpawnDistanceFromPlayer);
            }

            // Only after Enemies.Count == 0 && PendingWaveSpawnCount == 0 does Tick advance to Wave 1
            var remainingWaveEnemies = new List<Enemy>(gm.Enemies);
            foreach (Enemy e in remainingWaveEnemies)
            {
                e.TakeDamage(e.MaxHealth, gm.Board.GetCell(e.Position), gm, dropCoins: false);
            }

            Assert.AreEqual(0, gm.Enemies.Count);
            Assert.AreEqual(0, gm.PendingWaveSpawnCount);
            gm.Tick(0.05f);
            Assert.AreEqual(1, gm.CurrentWaveIndex);
            Assert.AreEqual(1, gm.Enemies.Count);
            Assert.Greater(gm.PendingWaveSpawnCount, 0);

            // Round timer reaching 0 adds RoundEarnings to Balance and advances to Round 2
            gm.Player.AddEarnings(75);
            int endedRound = -1;
            gm.OnRoundEnded += r => endedRound = r;

            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            Assert.AreEqual(1, endedRound);
            Assert.AreEqual(75, gm.Player.Balance);
            Assert.AreEqual(2, gm.CurrentRound);
            Assert.AreEqual(0, gm.Player.RoundEarnings);

            // Debug jump/step presenters clamp 1..50 and wrap 50 -> 1 on timer end
            inputPresenter.OnDebugJumpRound(46);
            Assert.AreEqual(46, gm.CurrentRound);
            Assert.AreEqual(46, view.LastRound);

            inputPresenter.OnDebugStepRound(10); // clamps to 50
            Assert.AreEqual(50, gm.CurrentRound);

            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            Assert.AreEqual(1, gm.CurrentRound);

            inputPresenter.OnDebugStepRound(-5); // clamps to 1
            Assert.AreEqual(1, gm.CurrentRound);

            // GamePresenter forwards OnImmolatorDetonated and stops after Dispose
            int detonationsBefore = view.ImmolatorDetonationCalls;
            var sampleCells = new List<GridPos> { new GridPos(5, 5) };
            gm.NotifyImmolatorDetonated(sampleCells);
            Assert.AreEqual(detonationsBefore + 1, view.ImmolatorDetonationCalls);
            Assert.AreSame(sampleCells, view.LastDetonationCells);

            gamePresenter.Dispose();
            gm.NotifyImmolatorDetonated(sampleCells);
            Assert.AreEqual(detonationsBefore + 1, view.ImmolatorDetonationCalls);
        }

        private sealed class CustomPrototypeEnemy : Enemy
        {
            public override EnemyType Type => EnemyType.Teleporter;
            public override int BaseHealth => 77;
            public override int UnlockRound => 3;

            public CustomPrototypeEnemy(int health = 77, System.Random rng = null) : base(health, 2.0f, rng) { }

            public override Enemy Create(int health, System.Random rng = null) => new CustomPrototypeEnemy(health, rng);
            public override void Behaviour(GameManager gameManager) { }
        }

        [Test]
        public void EnemyPrototypes_ExposeMetadataAndCreateIndependentInstances()
        {
            Enemy[] prototypes = EnemyFactory.CreateDefaultPrototypes();
            Assert.AreEqual(10, prototypes.Length);

            var rng = new System.Random(42);
            foreach (Enemy prototype in prototypes)
            {
                int requestedHealth = prototype.BaseHealth + 13;
                Enemy created = prototype.Create(requestedHealth, rng);

                Assert.IsNotNull(created);
                Assert.AreNotSame(prototype, created);
                Assert.AreEqual(prototype.GetType(), created.GetType());
                Assert.AreEqual(prototype.Type, created.Type);
                Assert.AreEqual(requestedHealth, created.Health);
                Assert.AreEqual(requestedHealth, created.MaxHealth);
            }
        }

        [Test]
        public void EnemyFactoryAndRoundData_SupportCustomPrototypesAndFallbackWithoutSwitch()
        {
            var customPrototypes = new Enemy[] { new CustomPrototypeEnemy() };
            var customRoundData = new RoundEnemiesData(new System.Random(1), customPrototypes);
            var customFactory = new EnemyFactory(customRoundData, new System.Random(1), customPrototypes);

            Assert.AreEqual(3, customRoundData.GetUnlockRound(EnemyType.Teleporter));
            Assert.AreEqual(0, customRoundData.GetUnlockedTypes(2).Count);
            Assert.AreEqual(1, customRoundData.GetUnlockedTypes(3).Count);
            Assert.AreEqual(77, customFactory.GetBaseHealth(EnemyType.Teleporter));

            int expectedScaledHp = Mathf.RoundToInt(77 * (1f + (13 - 3) * 0.04f));
            Enemy customCreated = customFactory.Create(EnemyType.Teleporter, new GridPos(4, 5), 13);
            Assert.IsInstanceOf<CustomPrototypeEnemy>(customCreated);
            Assert.AreEqual(expectedScaledHp, customCreated.Health);
            Assert.AreEqual(new GridPos(4, 5), customCreated.Position);

            // Unknown EnemyType falls back cleanly to BasicEnemy in default configuration
            var defaultData = new RoundEnemiesData(new System.Random(2));
            var defaultFactory = new EnemyFactory(defaultData, new System.Random(2));
            EnemyType unknownType = (EnemyType)999;

            Assert.AreEqual(1, defaultData.GetUnlockRound(unknownType));
            Assert.AreEqual(20, defaultFactory.GetBaseHealth(unknownType));
            Enemy fallbackCreated = defaultFactory.Create(unknownType, new GridPos(1, 1), 1);
            Assert.IsInstanceOf<BasicEnemy>(fallbackCreated);

            Assert.Throws<ArgumentException>(() => new RoundEnemiesData(enemyPrototypes: Array.Empty<Enemy>()));
            Assert.Throws<ArgumentException>(() => new EnemyFactory(enemyPrototypes: Array.Empty<Enemy>()));
        }

        private static Coin FindFirstCoinInNeighborhood(Board board, GridPos center)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    GridPos pos = new GridPos(center.x + dx, center.y + dy);
                    if (!board.IsInside(pos))
                    {
                        continue;
                    }

                    Coin coin = board.GetCell(pos).GetEntity<Coin>();
                    if (coin != null)
                    {
                        return coin;
                    }
                }
            }

            return null;
        }
    }
}
