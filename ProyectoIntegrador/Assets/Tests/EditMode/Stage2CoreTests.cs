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
    public class Stage2CoreTests
    {
        private class MockBasicEnemy : Enemy
        {
            public override EnemyType Type => EnemyType.Basic;
            public override int BaseHealth => 20;
            public override int UnlockRound => 1;
            public MockBasicEnemy(int health = 20, float speed = 1f) : base(health, speed) { }

            public override Enemy Create(int health, System.Random rng = null) => new MockBasicEnemy(health, Speed);
            public override void Behaviour(GameManager gameManager) { }
        }

        private class MockGreedyEnemy : Enemy
        {
            public override EnemyType Type => EnemyType.Greedy;
            public override int BaseHealth => 30;
            public override int UnlockRound => 11;
            public override bool CanConsumeCoins => true;

            public MockGreedyEnemy(int health = 20, float speed = 2f) : base(health, speed) { }

            public override Enemy Create(int health, System.Random rng = null) => new MockGreedyEnemy(health, Speed);
            public override void Behaviour(GameManager gameManager) { }
        }

        private class MockGameView : IGameView
        {
            public bool IsVisible { get; private set; } = true;
            public int RenderBoardCalls { get; private set; }
            public int UpdateHudCalls { get; private set; }
            public int ExplosionEffectCalls { get; private set; }
            public int ImmolatorDetonationEffectCalls { get; private set; }
            public int CoinCollectedEffectCalls { get; private set; }

            public IReadOnlyBoard LastBoard { get; private set; }
            public IReadOnlyPlayerState LastPlayer { get; private set; }
            public int LastRound { get; private set; }
            public float LastTimeRemaining { get; private set; }
            public int LastBalance { get; private set; }
            public int LastRoundEarnings { get; private set; }
            public int LastTotalDamageDealt { get; private set; }
            public IReadOnlyList<GridPos> LastExplosionCells { get; private set; }
            public bool LastExplosionIsCritical { get; private set; }
            public IReadOnlyList<GridPos> LastImmolatorDetonationCells { get; private set; }
            public GridPos LastCollectedPosition { get; private set; }
            public int LastCollectedValue { get; private set; }

            public void Show() => IsVisible = true;

            public void Hide() => IsVisible = false;

            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player)
            {
                RenderBoardCalls++;
                LastBoard = board;
                LastPlayer = player;
            }

            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt)
            {
                UpdateHudCalls++;
                LastRound = round;
                LastTimeRemaining = timeRemaining;
                LastBalance = balance;
                LastRoundEarnings = roundEarnings;
                LastTotalDamageDealt = totalDamageDealt;
            }

            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical)
            {
                ExplosionEffectCalls++;
                LastExplosionCells = cells;
                LastExplosionIsCritical = isCritical;
            }

            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells)
            {
                ImmolatorDetonationEffectCalls++;
                LastImmolatorDetonationCells = cells;
            }

            public void ShowCoinCollectedEffect(GridPos position, int value)
            {
                CoinCollectedEffectCalls++;
                LastCollectedPosition = position;
                LastCollectedValue = value;
            }

            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public event Action OnPauseClicked { add { } remove { } }
        }

        [Test]
        public void Board_DimensionsAndBounds_Enforce20x20AndClampOrRejectOutOfBounds()
        {
            var board = new Board();

            Assert.AreEqual(20, board.Width);
            Assert.AreEqual(20, board.Height);
            Assert.IsTrue(board.IsInside(new GridPos(0, 0)));
            Assert.IsTrue(board.IsInside(new GridPos(19, 19)));
            Assert.IsFalse(board.IsInside(new GridPos(-1, 0)));
            Assert.IsFalse(board.IsInside(new GridPos(0, -1)));
            Assert.IsFalse(board.IsInside(new GridPos(20, 0)));
            Assert.IsFalse(board.IsInside(new GridPos(0, 20)));

            Assert.AreEqual(new GridPos(0, 0), board.GetCell(-5, -10).Coordinates);
            Assert.AreEqual(new GridPos(19, 19), board.GetCell(25, 30).Coordinates);

            var gameManager = new GameManager();
            var outOfBoundsCoin = new Coin(10, CoinType.Bronze);
            board.SpawnEntity(outOfBoundsCoin, new GridPos(20, 5), gameManager);
            Assert.IsTrue(board.GetCell(19, 5).IsEmpty);

            var player = new Player();
            board.SpawnEntity(player, new GridPos(0, 0), gameManager);
            Assert.IsFalse(board.TryMoveEntity(player, new GridPos(-1, 0), gameManager));
            Assert.AreEqual(new GridPos(0, 0), player.Position);
        }

        [Test]
        public void Cell_PrecedenceOrderingAndIsEmpty_SortsExplosionThenSolidThenCoin()
        {
            var gameManager = new GameManager();
            var cell = new Cell(5, 5);

            Assert.IsTrue(cell.IsEmpty);
            Assert.AreEqual(0, cell.Entities.Count);

            var coin = new Coin(5, CoinType.Bronze);
            var enemy = new MockBasicEnemy(health: 100);
            var explosion = new Explosion(damage: 10);

            // Add in reverse precedence order: Coin (3), Enemy (2), Explosion (1)
            cell.AddEntity(coin, gameManager);
            cell.AddEntity(enemy, gameManager);
            cell.AddEntity(explosion, gameManager);

            Assert.IsFalse(cell.IsEmpty);
            Assert.AreEqual(3, cell.Entities.Count);
            Assert.AreSame(explosion, cell.Entities[0]);
            Assert.AreSame(enemy, cell.Entities[1]);
            Assert.AreSame(coin, cell.Entities[2]);
            Assert.AreEqual(1, cell.Entities[0].Precedence);
            Assert.AreEqual(2, cell.Entities[1].Precedence);
            Assert.AreEqual(3, cell.Entities[2].Precedence);

            cell.RemoveEntity(explosion);
            cell.RemoveEntity(enemy);
            cell.RemoveEntity(coin);
            Assert.IsTrue(cell.IsEmpty);
        }

        [Test]
        public void CollisionPrecedence_GreedyEnemyKilledByExplosion_CoinSurvives()
        {
            var gameManager = new GameManager();
            var pos = new GridPos(4, 4);
            var coin = new Coin(50, CoinType.Gold);
            var explosion = new Explosion(damage: 20);
            var greedy = new MockGreedyEnemy(health: 20);

            bool destroyedEventFired = false;
            bool killedEventFired = false;
            gameManager.OnCoinDestroyedEvent += _ => destroyedEventFired = true;
            gameManager.OnEnemyKilledEvent += (_, _) => killedEventFired = true;

            gameManager.Board.SpawnEntity(coin, pos, gameManager);
            gameManager.Board.SpawnEntity(explosion, pos, gameManager);
            gameManager.Board.SpawnEntity(greedy, pos, gameManager);

            Cell cell = gameManager.Board.GetCell(pos);
            Assert.IsFalse(greedy.IsAlive);
            Assert.IsNull(cell.GetEntity<Enemy>());
            Assert.AreSame(coin, cell.GetEntity<Coin>());
            Assert.IsTrue(killedEventFired);
            Assert.IsFalse(destroyedEventFired);
        }

        [Test]
        public void CollisionPrecedence_GreedyEnemySurvivesExplosion_GreedyConsumesCoin()
        {
            var gameManager = new GameManager();
            var pos = new GridPos(4, 4);
            var coin = new Coin(50, CoinType.Gold);
            var explosion = new Explosion(damage: 20);
            var greedy = new MockGreedyEnemy(health: 50);

            Coin destroyedCoin = null;
            gameManager.OnCoinDestroyedEvent += c => destroyedCoin = c;

            gameManager.Board.SpawnEntity(coin, pos, gameManager);
            gameManager.Board.SpawnEntity(explosion, pos, gameManager);
            gameManager.Board.SpawnEntity(greedy, pos, gameManager);

            Cell cell = gameManager.Board.GetCell(pos);
            Assert.IsTrue(greedy.IsAlive);
            Assert.AreEqual(30, greedy.Health);
            Assert.AreSame(greedy, cell.GetEntity<Enemy>());
            Assert.IsNull(cell.GetEntity<Coin>());
            Assert.AreSame(coin, destroyedCoin);
        }

        [Test]
        public void EnemyCollision_BlocksPlayerAndEnemyOverlap()
        {
            var gameManager = new GameManager();
            gameManager.StartRound(1, spawnTestCoins: false);

            GridPos playerPos = gameManager.Player.Position;
            GridPos enemyPos = playerPos + GridPos.right;
            var enemy1 = new MockBasicEnemy(health: 40);
            gameManager.Board.SpawnEntity(enemy1, enemyPos, gameManager);

            // Player cannot move into a cell occupied by an Enemy
            Assert.IsFalse(gameManager.TryMovePlayer(GridPos.right));
            Assert.AreEqual(playerPos, gameManager.Player.Position);

            // Enemy cannot move into a cell occupied by Player
            Assert.IsFalse(gameManager.Board.TryMoveEntity(enemy1, playerPos, gameManager));
            Assert.AreEqual(enemyPos, enemy1.Position);

            // Enemy cannot move into a cell occupied by another Enemy
            GridPos enemy2Pos = enemyPos + GridPos.right;
            var enemy2 = new MockBasicEnemy(health: 40);
            gameManager.Board.SpawnEntity(enemy2, enemy2Pos, gameManager);

            Assert.IsFalse(gameManager.Board.TryMoveEntity(enemy2, enemyPos, gameManager));
            Assert.AreEqual(enemy2Pos, enemy2.Position);
        }

        [Test]
        public void Board_SpawnEntity_StacksCoinValueInsteadOfDuplicating()
        {
            var gameManager = new GameManager();
            var pos = new GridPos(7, 8);

            gameManager.Board.SpawnEntity(new Coin(5, CoinType.Bronze), pos, gameManager);
            gameManager.Board.SpawnEntity(new Coin(15, CoinType.Silver), pos, gameManager);

            Cell cell = gameManager.Board.GetCell(pos);
            Assert.AreEqual(1, cell.Entities.Count);
            Coin stacked = cell.GetEntity<Coin>();
            Assert.IsNotNull(stacked);
            Assert.AreEqual(20, stacked.Value);
        }

        [Test]
        public void Player_MoveCooldownAndCoinCollection_Enforce012sAndAddRoundEarnings()
        {
            var gameManager = new GameManager();
            gameManager.StartRound(1, spawnTestCoins: false);

            GridPos startPos = gameManager.Player.Position;
            GridPos coinPos = startPos + new GridPos(2, 0);
            gameManager.Board.SpawnEntity(new Coin(15, CoinType.Silver), coinPos, gameManager);

            Coin collectedCoin = null;
            gameManager.OnCoinCollectedEvent += c => collectedCoin = c;

            // First move succeeds and triggers 0.12s cooldown
            Assert.IsTrue(gameManager.TryMovePlayer(GridPos.right));
            Assert.AreEqual(startPos + GridPos.right, gameManager.Player.Position);
            Assert.AreEqual(GameBalanceConfig.PlayerMoveCooldown, gameManager.Player.MoveCooldownRemaining, 0.0001f);

            // Immediate second move is blocked by cooldown
            Assert.IsFalse(gameManager.TryMovePlayer(GridPos.right));

            // Half cooldown is still blocked
            gameManager.Tick(0.06f);
            Assert.IsFalse(gameManager.TryMovePlayer(GridPos.right));

            // Full 0.12s elapsed allows second move onto the coin
            gameManager.Tick(0.06f);
            Assert.IsTrue(gameManager.TryMovePlayer(GridPos.right));
            Assert.AreEqual(coinPos, gameManager.Player.Position);
            Assert.AreEqual(15, gameManager.Player.RoundEarnings);
            Assert.IsNotNull(collectedCoin);
            Assert.AreEqual(15, collectedCoin.Value);
            Assert.IsNull(gameManager.Board.GetCell(coinPos).GetEntity<Coin>());
        }

        [Test]
        public void CrossExplosion_CoversCenterAndArmsClippedAtBorders_AndExpiresAfterExplosionDuration()
        {
            var gameManager = new GameManager();
            gameManager.StartRound(1, spawnTestCoins: false);

            // Center cross pattern at (10, 10) with radius 2 => 9 cells
            List<GridPos> centerCells = gameManager.TriggerCrossExplosion();
            Assert.AreEqual(9, centerCells.Count);
            Assert.Contains(new GridPos(10, 10), centerCells);
            Assert.Contains(new GridPos(10, 12), centerCells);
            Assert.Contains(new GridPos(10, 8), centerCells);
            Assert.Contains(new GridPos(12, 10), centerCells);
            Assert.Contains(new GridPos(8, 10), centerCells);
            Assert.AreEqual(9, gameManager.ActiveExplosions.Count);

            // Expires after ExplosionDuration (0.10s)
            gameManager.Tick(0.04f);
            Assert.AreEqual(9, gameManager.ActiveExplosions.Count);
            gameManager.Tick(0.06f);
            Assert.AreEqual(0, gameManager.ActiveExplosions.Count);
            Assert.IsNull(gameManager.Board.GetCell(10, 12).GetEntity<Explosion>());

            // Border clipping at corner (0, 0) with radius 2 => 5 cells
            Assert.IsTrue(gameManager.Board.TryMoveEntity(gameManager.Player, new GridPos(0, 0), gameManager));
            List<GridPos> cornerCells = gameManager.TriggerCrossExplosion();
            Assert.AreEqual(5, cornerCells.Count);
            Assert.Contains(new GridPos(0, 0), cornerCells);
            Assert.Contains(new GridPos(1, 0), cornerCells);
            Assert.Contains(new GridPos(2, 0), cornerCells);
            Assert.Contains(new GridPos(0, 1), cornerCells);
            Assert.Contains(new GridPos(0, 2), cornerCells);
        }

        [Test]
        public void Player_MovementIsBlockedWhileExplosionIsActive_AndResumesAfterExpiration()
        {
            var gameManager = new GameManager();
            gameManager.StartRound(1, spawnTestCoins: false);

            GridPos startPos = gameManager.Player.Position;
            gameManager.TriggerCrossExplosion();
            Assert.Greater(gameManager.ActiveExplosions.Count, 0);

            // Blocked immediately while rays are active
            Assert.IsFalse(gameManager.TryMovePlayer(GridPos.right));
            Assert.AreEqual(startPos, gameManager.Player.Position);

            // Still blocked halfway through ExplosionDuration (0.10s)
            gameManager.Tick(0.05f);
            Assert.Greater(gameManager.ActiveExplosions.Count, 0);
            Assert.IsFalse(gameManager.TryMovePlayer(GridPos.right));

            // Resumes once the explosion expires
            gameManager.Tick(0.05f);
            Assert.AreEqual(0, gameManager.ActiveExplosions.Count);
            Assert.IsTrue(gameManager.TryMovePlayer(GridPos.right));
            Assert.AreEqual(startPos + GridPos.right, gameManager.Player.Position);
        }

        [Test]
        public void RoundTimer_20sCountdownReachingZero_FiresOnRoundEndedAndResetsRound1()
        {
            var gameManager = new GameManager();
            gameManager.StartRound(1, spawnTestCoins: false);

            int endedRound = -1;
            gameManager.OnRoundEnded += r => endedRound = r;

            gameManager.Tick(19.5f);
            Assert.AreEqual(-1, endedRound);
            Assert.AreEqual(0.5f, gameManager.RoundTimeRemaining, 0.001f);
            Assert.IsTrue(gameManager.IsRoundActive);

            gameManager.Tick(0.5f);
            Assert.AreEqual(1, endedRound);
            Assert.AreEqual(1, gameManager.CurrentRound);
            Assert.AreEqual(GameBalanceConfig.BaseRoundDuration, gameManager.RoundTimeRemaining, 0.001f);
            Assert.IsTrue(gameManager.IsRoundActive);
            Assert.AreEqual(0, gameManager.Player.RoundEarnings);
            Assert.AreEqual(new GridPos(10, 10), gameManager.Player.Position);
        }

        [Test]
        public void Presenters_DriveViewAndUnsubscribeOnDispose()
        {
            var gameManager = new GameManager();
            var mockView = new MockGameView();
            var gamePresenter = new GamePresenter(gameManager, mockView);
            var executePresenter = new ExecutePresenter(gameManager, gamePresenter);
            var inputPresenter = new InputPresenter(gameManager, gamePresenter);

            gameManager.StartRound(1, spawnTestCoins: false);
            int renderCountAfterStart = mockView.RenderBoardCalls;
            Assert.GreaterOrEqual(renderCountAfterStart, 1);
            Assert.AreEqual(1, mockView.LastRound);
            Assert.AreEqual(20f, mockView.LastTimeRemaining, 0.001f);

            // InputPresenter moves player and refreshes view
            GridPos coinPos = gameManager.Player.Position + GridPos.right;
            gameManager.Board.SpawnEntity(new Coin(50, CoinType.Gold), coinPos, gameManager);

            inputPresenter.OnMoveInput(GridPos.right);
            Assert.AreEqual(coinPos, gameManager.Player.Position);
            Assert.AreEqual(1, mockView.CoinCollectedEffectCalls);
            Assert.AreEqual(coinPos, mockView.LastCollectedPosition);
            Assert.AreEqual(50, mockView.LastCollectedValue);
            Assert.AreEqual(50, mockView.LastRoundEarnings);
            int renderAfterMove = mockView.RenderBoardCalls;
            Assert.Greater(renderAfterMove, renderCountAfterStart);

            // Blocked input while on cooldown does not trigger RefreshView
            inputPresenter.OnMoveInput(GridPos.right);
            Assert.AreEqual(renderAfterMove, mockView.RenderBoardCalls);

            // ExecutePresenter ticks simulation and refreshes view
            executePresenter.Tick(0.5f);
            Assert.AreEqual(19.5f, mockView.LastTimeRemaining, 0.001f);
            Assert.Greater(mockView.RenderBoardCalls, renderAfterMove);

            // Explosion event reaches view
            gameManager.TriggerCrossExplosion();
            Assert.AreEqual(1, mockView.ExplosionEffectCalls);
            Assert.IsNotNull(mockView.LastExplosionCells);
            Assert.AreEqual(9, mockView.LastExplosionCells.Count);

            // Dispose unsubscribes all listeners
            gamePresenter.Dispose();
            int rendersBeforeDisposeCheck = mockView.RenderBoardCalls;
            int explosionsBeforeDisposeCheck = mockView.ExplosionEffectCalls;
            gameManager.TriggerCrossExplosion();
            Assert.AreEqual(rendersBeforeDisposeCheck, mockView.RenderBoardCalls);
            Assert.AreEqual(explosionsBeforeDisposeCheck, mockView.ExplosionEffectCalls);
        }
    }
}
