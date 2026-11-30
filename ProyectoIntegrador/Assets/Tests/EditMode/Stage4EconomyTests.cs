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
    public class Stage4EconomyTests
    {
        private class MockGameView : IGameView
        {
            public bool IsVisible { get; private set; } = true;
            public int RenderBoardCalls { get; private set; }
            public int UpdateHudCalls { get; private set; }
            public int LastRound { get; private set; }
            public int LastBalance { get; private set; }
            public int LastTotalDamageDealt { get; private set; }
            public bool LastExplosionIsCritical { get; private set; }
            public int DamagePopupCalls { get; private set; }
            public GridPos LastDamagePopupPosition { get; private set; }
            public int LastDamagePopupValue { get; private set; }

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
                LastBalance = balance;
                LastTotalDamageDealt = totalDamageDealt;
            }

            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical)
            {
                LastExplosionIsCritical = isCritical;
            }

            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells) { }

            public void ShowCoinCollectedEffect(GridPos position, int value) { }

            public void ShowDamagePopup(GridPos position, int damage, bool isCritical)
            {
                DamagePopupCalls++;
                LastDamagePopupPosition = position;
                LastDamagePopupValue = damage;
            }

            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public event Action OnPauseClicked { add { } remove { } }
        }

        private class MockStoreView : IStoreView
        {
            public bool IsVisible { get; private set; }
            public int RenderCalls { get; private set; }
            public int LastBalance { get; private set; }
            public IReadOnlyList<StoreItemDto> LastItems { get; private set; }
            public int LastNextTaxAmount { get; private set; }
            public int LastRoundsUntilTax { get; private set; }
            public int LastCurrentRound { get; private set; }

            public event Action<UpgradeType> OnBuyUpgradeClicked;
            public event Action OnNextRoundClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void RenderStore(
                int balance,
                IReadOnlyList<StoreItemDto> items,
                int nextTaxAmount,
                int roundsUntilTax,
                int currentRound)
            {
                RenderCalls++;
                LastBalance = balance;
                LastItems = items;
                LastNextTaxAmount = nextTaxAmount;
                LastRoundsUntilTax = roundsUntilTax;
                LastCurrentRound = currentRound;
            }

            public void ClickBuy(UpgradeType type) => OnBuyUpgradeClicked?.Invoke(type);
            public void ClickNextRound() => OnNextRoundClicked?.Invoke();
            public void UpdateTexts(Func<string, string> translate) { }
        }

        private class MockTaxView : ITaxView
        {
            public bool IsVisible { get; private set; }
            public int ShowTaxCalls { get; private set; }
            public int LastRequiredAmount { get; private set; }
            public int LastPlayerBalance { get; private set; }
            public bool LastCanAfford { get; private set; }
            public int LastRound { get; private set; }

            public event Action OnConfirmTaxClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)
            {
                ShowTaxCalls++;
                LastRequiredAmount = requiredAmount;
                LastPlayerBalance = playerBalance;
                LastCanAfford = canAfford;
                LastRound = round;
            }

            public void ClickConfirmTax() => OnConfirmTaxClicked?.Invoke();
            public void UpdateTexts(Func<string, string> translate) { }
        }

        private class MockGameOverView : IGameOverView
        {
            public bool IsVisible { get; private set; }
            public int RenderOutcomeCalls { get; private set; }
            public bool LastIsVictory { get; private set; }
            public int LastFinalRound { get; private set; }
            public int LastFinalBalance { get; private set; }

            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void RenderOutcome(bool isVictory, int finalRound, int finalBalance)
            {
                RenderOutcomeCalls++;
                LastIsVictory = isVictory;
                LastFinalRound = finalRound;
                LastFinalBalance = finalBalance;
            }

            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
            public void UpdateTexts(Func<string, string> translate) { }
        }

        [Test]
        public void StoreManager_BaseCostsExponentialScalingPurchaseAndSerialization_WorkCorrectly()
        {
            var store = new StoreManager();
            var player = new Player(0);

            Assert.AreEqual(25, store.GetBaseCost(UpgradeType.Radius));
            Assert.AreEqual(30, store.GetBaseCost(UpgradeType.Time));
            Assert.AreEqual(40, store.GetBaseCost(UpgradeType.Speed));
            Assert.AreEqual(35, store.GetBaseCost(UpgradeType.Damage));
            Assert.AreEqual(30, store.GetBaseCost(UpgradeType.Luck));

            Assert.AreEqual(25, store.GetCost(UpgradeType.Radius));
            Assert.IsFalse(store.CanAfford(UpgradeType.Radius, player));
            Assert.IsFalse(store.BuyUpgrade(UpgradeType.Radius, player));
            Assert.AreEqual(0, store.GetLevel(UpgradeType.Radius));

            // Exponential 1.5^level pricing: 25, 38, 56, 84
            player.SetBalance(300);
            Assert.IsTrue(store.CanAfford(UpgradeType.Radius, player));
            Assert.IsTrue(store.BuyUpgrade(UpgradeType.Radius, player));
            Assert.AreEqual(275, player.Balance);
            Assert.AreEqual(1, store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(Mathf.RoundToInt(25 * Mathf.Pow(1.5f, 1)), store.GetCost(UpgradeType.Radius)); // 38

            Assert.IsTrue(store.BuyUpgrade(UpgradeType.Radius, player));
            Assert.AreEqual(237, player.Balance);
            Assert.AreEqual(2, store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(Mathf.RoundToInt(25 * Mathf.Pow(1.5f, 2)), store.GetCost(UpgradeType.Radius)); // 56

            Assert.IsTrue(store.BuyUpgrade(UpgradeType.Speed, player));
            Assert.AreEqual(197, player.Balance);
            Assert.AreEqual(1, store.GetLevel(UpgradeType.Speed));
            Assert.AreEqual(60, store.GetCost(UpgradeType.Speed));

            Dictionary<UpgradeType, int> exported = store.ExportLevels();
            store.Reset();
            Assert.AreEqual(0, store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(0, store.GetLevel(UpgradeType.Speed));

            store.LoadLevels(exported);
            Assert.AreEqual(2, store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(1, store.GetLevel(UpgradeType.Speed));
        }

        [Test]
        public void TaxManager_SchedulesR5ToR50ExactAmountsAndEnforcesBankruptcy()
        {
            var tax = new TaxManager();
            Assert.AreEqual(150, tax.CurrentTax);

            int[] expectedTaxes = { 150, 240, 384, 614, 983, 1573, 2517, 4027, 6442, 10308 };
            for (int block = 1; block <= 10; block++)
            {
                int taxRound = block * 5;
                Assert.IsTrue(tax.IsTaxRound(taxRound));
                Assert.IsFalse(tax.IsTaxRound(taxRound - 1));
                Assert.AreEqual(expectedTaxes[block - 1], tax.CalculateTaxForRound(taxRound));
                Assert.AreEqual(0, tax.GetRoundsUntilNextTax(taxRound));
            }

            Assert.AreEqual(4, tax.GetRoundsUntilNextTax(1));
            Assert.AreEqual(1, tax.GetRoundsUntilNextTax(4));
            Assert.AreEqual(4, tax.GetRoundsUntilNextTax(6));

            var player = new Player(200);
            Assert.IsTrue(tax.CanAffordTax(player));
            Assert.IsTrue(tax.TryPayTax(player));
            Assert.AreEqual(50, player.Balance);
            Assert.AreEqual(240, tax.CurrentTax);

            // Insufficient balance fails without altering Balance or CurrentTax
            Assert.IsFalse(tax.CanAffordTax(player));
            Assert.IsFalse(tax.TryPayTax(player));
            Assert.AreEqual(50, player.Balance);
            Assert.AreEqual(240, tax.CurrentTax);

            tax.SyncForRound(12);
            Assert.AreEqual(384, tax.CurrentTax);

            tax.Reset();
            Assert.AreEqual(150, tax.CurrentTax);
        }

        [Test]
        public void LuckAndCriticalHits_ScaleChanceCappedAt60_DealDoubleDamageAndTrackTotalDamage()
        {
            var gmCheck = new GameManager();
            Assert.AreEqual(0.05f, gmCheck.GetCritChance(), 0.0001f);
            gmCheck.Player.SetLuckLevel(5);
            Assert.AreEqual(0.25f, gmCheck.GetCritChance(), 0.0001f);
            gmCheck.Player.SetLuckLevel(14);
            Assert.AreEqual(0.60f, gmCheck.GetCritChance(), 0.0001f);
            gmCheck.Player.SetLuckLevel(25);
            Assert.AreEqual(0.60f, gmCheck.GetCritChance(), 0.0001f);

            // Find deterministic seeds where first NextDouble() < 0.05 (crit) and >= 0.05 (non-crit)
            int critSeed = -1;
            int normalSeed = -1;
            for (int s = 0; s < 1000 && (critSeed < 0 || normalSeed < 0); s++)
            {
                double val = new System.Random(s).NextDouble();
                if (critSeed < 0 && val < 0.05) critSeed = s;
                if (normalSeed < 0 && val >= 0.05) normalSeed = s;
            }

            Assert.GreaterOrEqual(critSeed, 0);
            Assert.GreaterOrEqual(normalSeed, 0);

            // Critical hit deals 2x damage (40), sets Explosion.IsCritical, and records TotalDamageDealtThisRound
            var critGm = new GameManager(rng: new System.Random(critSeed));
            critGm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            var tankTarget = new BasicEnemy(health: 40);
            GridPos hitPos = critGm.Player.Position + GridPos.right;
            critGm.SpawnEnemy(tankTarget, hitPos);

            bool critEventFlag = false;
            critGm.OnExplosionTriggeredWithCrit += (_, isCrit) => critEventFlag = isCrit;

            critGm.TriggerCrossExplosion();
            Assert.IsTrue(critEventFlag);
            Assert.IsTrue(critGm.ActiveExplosions[0].IsCritical);
            Assert.IsFalse(tankTarget.IsAlive);
            Assert.AreEqual(40, critGm.TotalDamageDealtThisRound);

            // Non-critical hit deals normal damage (20), capped at enemy remaining health for TotalDamageDealtThisRound
            var normalGm = new GameManager(rng: new System.Random(normalSeed));
            normalGm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            var sturdyEnemy = new BasicEnemy(health: 50);
            var weakEnemy = new BasicEnemy(health: 15);
            normalGm.SpawnEnemy(sturdyEnemy, normalGm.Player.Position + GridPos.right);
            normalGm.SpawnEnemy(weakEnemy, normalGm.Player.Position + GridPos.left);

            bool normalEventFlag = true;
            normalGm.OnExplosionTriggeredWithCrit += (_, isCrit) => normalEventFlag = isCrit;

            normalGm.TriggerCrossExplosion();
            Assert.IsFalse(normalEventFlag);
            Assert.IsFalse(normalGm.ActiveExplosions[0].IsCritical);
            Assert.AreEqual(30, sturdyEnemy.Health);
            Assert.IsFalse(weakEnemy.IsAlive);
            Assert.AreEqual(35, normalGm.TotalDamageDealtThisRound); // 20 + 15 actual dealt

            normalGm.StartRound(2, spawnTestCoins: false, spawnEnemies: false);
            Assert.AreEqual(0, normalGm.TotalDamageDealtThisRound);
        }

        [Test]
        public void ApplyUpgradesFromStore_ScalesAllFivePlayerAndRoundStats()
        {
            var gm = new GameManager();
            gm.Store.LoadLevels(new Dictionary<UpgradeType, int>
            {
                { UpgradeType.Radius, 3 },
                { UpgradeType.Time, 2 },
                { UpgradeType.Speed, 10 },
                { UpgradeType.Damage, 4 },
                { UpgradeType.Luck, 5 }
            });

            gm.ApplyUpgradesFromStore();

            Assert.AreEqual(5, gm.Player.ExplosionRadius);
            Assert.AreEqual(26f, gm.RoundDuration, 0.001f);
            Assert.AreEqual(Mathf.Max(0.30f, 1.6f * Mathf.Pow(0.88f, 10)), gm.Player.ExplosionCooldown, 0.0001f);
            Assert.AreEqual(68, gm.Player.ExplosionDamage);
            Assert.AreEqual(5, gm.Player.LuckLevel);

            // High Speed level floors at 0.30s
            gm.Store.LoadLevels(new Dictionary<UpgradeType, int> { { UpgradeType.Speed, 30 } });
            gm.ApplyUpgradesFromStore();
            Assert.AreEqual(0.30f, gm.Player.ExplosionCooldown, 0.0001f);
        }

        [Test]
        public void RoundHubPresenter_NormalRoundStoreAndUpgradePurchase_AdvancesToNextRound()
        {
            var gm = new GameManager(rng: new System.Random(10), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var gameView = new MockGameView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gameOverView = new MockGameOverView();

            var gamePresenter = new GamePresenter(gm, gameView);
            var executePresenter = new ExecutePresenter(gm, gamePresenter);
            var gameOverPresenter = new GameOverPresenter(
                gameOverView,
                () => gm.StartNewGame(spawnEnemies: true));
            var hubPresenter = new RoundHubPresenter(
                gm,
                gamePresenter,
                storeView,
                taxView,
                gameOverPresenter);

            Assert.AreSame(WaitAndSettleRoundEndPolicy.Instance, gm.RoundEndPolicy);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: true);
            Assert.IsTrue(gameView.IsVisible);
            Assert.IsFalse(storeView.IsVisible);

            gm.Player.AddEarnings(50);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            // Round ended -> game hidden, store shown, ExecutePresenter pauses while inactive
            Assert.IsFalse(gm.IsRoundActive);
            Assert.AreEqual(50, gm.Player.Balance);
            Assert.IsFalse(gameView.IsVisible);
            Assert.IsTrue(storeView.IsVisible);
            Assert.IsFalse(taxView.IsVisible);
            Assert.AreEqual(1, storeView.LastCurrentRound);
            Assert.AreEqual(50, storeView.LastBalance);
            Assert.AreEqual(150, storeView.LastNextTaxAmount);
            Assert.AreEqual(4, storeView.LastRoundsUntilTax);
            Assert.AreEqual(5, storeView.LastItems.Count);

            int hudCallsBeforeInactiveTick = gameView.UpdateHudCalls;
            executePresenter.Tick(1.0f);
            Assert.AreEqual(hudCallsBeforeInactiveTick, gameView.UpdateHudCalls);

            // Buy Radius (cost 25) -> updates balance, level, player stat, and re-renders store
            storeView.ClickBuy(UpgradeType.Radius);
            Assert.AreEqual(25, gm.Player.Balance);
            Assert.AreEqual(1, gm.Store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(3, gm.Player.ExplosionRadius);
            Assert.AreEqual(25, storeView.LastBalance);

            // Non-tax round -> Next Round starts Round 2 directly
            storeView.ClickNextRound();
            Assert.IsFalse(storeView.IsVisible);
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsTrue(gameView.IsVisible);
            Assert.IsTrue(gm.IsRoundActive);
            Assert.AreEqual(2, gm.CurrentRound);

            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
        }

        [Test]
        public void RoundHubPresenter_TaxRoundPaidAndBankruptcy_TransitionAccurately()
        {
            // Case A: Round 5 tax paid -> Round 6 starts
            var gm = new GameManager(rng: new System.Random(20), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var gameView = new MockGameView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gameOverView = new MockGameOverView();

            var gamePresenter = new GamePresenter(gm, gameView);
            var gameOverPresenter = new GameOverPresenter(gameOverView, () => gm.StartNewGame(spawnEnemies: true));
            var hubPresenter = new RoundHubPresenter(gm, gamePresenter, storeView, taxView, gameOverPresenter);

            gm.JumpToRound(5);
            gm.Player.SetBalance(200);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            Assert.IsTrue(storeView.IsVisible);
            Assert.AreEqual(0, storeView.LastRoundsUntilTax);
            storeView.ClickNextRound();

            Assert.IsFalse(storeView.IsVisible);
            Assert.IsTrue(taxView.IsVisible);
            Assert.AreEqual(150, taxView.LastRequiredAmount);
            Assert.AreEqual(200, taxView.LastPlayerBalance);
            Assert.IsTrue(taxView.LastCanAfford);
            Assert.AreEqual(5, taxView.LastRound);

            taxView.ClickConfirmTax();
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsFalse(gameOverView.IsVisible);
            Assert.AreEqual(50, gm.Player.Balance);
            Assert.AreEqual(240, gm.Tax.CurrentTax);
            Assert.AreEqual(6, gm.CurrentRound);

            // Case B: Insufficient funds at Round 5 -> Bankruptcy Game Over
            gm.JumpToRound(5);
            gm.Player.SetBalance(60);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            storeView.ClickNextRound();
            Assert.IsTrue(taxView.IsVisible);
            Assert.IsFalse(taxView.LastCanAfford);

            taxView.ClickConfirmTax();
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsFalse(gameOverView.LastIsVictory);
            Assert.AreEqual(5, gameOverView.LastFinalRound);
            Assert.AreEqual(60, gameOverView.LastFinalBalance);

            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
        }

        [Test]
        public void RoundHubPresenter_Round50VictoryAndRestart_ResetRunCleanly()
        {
            var gm = new GameManager(rng: new System.Random(30), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var gameView = new MockGameView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gameOverView = new MockGameOverView();

            var gamePresenter = new GamePresenter(gm, gameView);
            var gameOverPresenter = new GameOverPresenter(gameOverView, () => gm.StartNewGame(spawnEnemies: true));
            var hubPresenter = new RoundHubPresenter(gm, gamePresenter, storeView, taxView, gameOverPresenter);

            gm.JumpToRound(50);
            Assert.AreEqual(10308, gm.Tax.CurrentTax);
            gm.Player.SetBalance(10500);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            // Buy an upgrade first to verify restart resets Store levels too
            storeView.ClickBuy(UpgradeType.Damage); // cost 35 -> balance 10465
            Assert.AreEqual(1, gm.Store.GetLevel(UpgradeType.Damage));

            storeView.ClickNextRound();
            Assert.IsTrue(taxView.IsVisible);
            Assert.AreEqual(10308, taxView.LastRequiredAmount);
            Assert.IsTrue(taxView.LastCanAfford);

            taxView.ClickConfirmTax();
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsTrue(gameOverView.LastIsVictory);
            Assert.AreEqual(50, gameOverView.LastFinalRound);
            Assert.AreEqual(10465 - 10308, gameOverView.LastFinalBalance);

            // Restart resets round 1, balance 0, store levels 0, tax 150, and shows GameView
            gameOverView.ClickRestart();
            Assert.IsFalse(gameOverView.IsVisible);
            Assert.IsFalse(storeView.IsVisible);
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsTrue(gameView.IsVisible);
            Assert.AreEqual(1, gm.CurrentRound);
            Assert.AreEqual(0, gm.Player.Balance);
            Assert.AreEqual(0, gm.Store.GetLevel(UpgradeType.Damage));
            Assert.AreEqual(150, gm.Tax.CurrentTax);

            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
        }

        [Test]
        public void GameOverPresenter_MainMenuFallbackAndCustomBaseRoundDuration_WorkCorrectly()
        {
            var gameOverView = new MockGameOverView();
            int restartCalls = 0;
            int menuCalls = 0;

            var fallbackPresenter = new GameOverPresenter(gameOverView, () => restartCalls++);
            fallbackPresenter.ShowOutcome(false, 10, 42);
            Assert.IsTrue(gameOverView.IsVisible);
            gameOverView.ClickMainMenu();
            Assert.IsFalse(gameOverView.IsVisible);
            Assert.AreEqual(1, restartCalls);
            fallbackPresenter.Dispose();

            var customPresenter = new GameOverPresenter(gameOverView, () => restartCalls++, () => menuCalls++);
            customPresenter.ShowOutcome(true, 50, 999);
            gameOverView.ClickMainMenu();
            Assert.AreEqual(1, menuCalls);
            Assert.AreEqual(1, restartCalls);
            customPresenter.Dispose();

            // Custom baseRoundDuration callback is respected when buying Time in RoundHubPresenter
            var gm = new GameManager(rng: new System.Random(40), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var gameView = new MockGameView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gp = new GamePresenter(gm, gameView);
            var gop = new GameOverPresenter(gameOverView, () => { });
            var hub = new RoundHubPresenter(gm, gp, storeView, taxView, gop, getBaseRoundDuration: () => 25f);

            gm.ApplyUpgradesFromStore(25f, resetRemainingIfChanged: true);
            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: true);
            gm.Player.AddEarnings(30);
            gm.Tick(25f);

            storeView.ClickBuy(UpgradeType.Time);
            Assert.AreEqual(28f, gm.RoundDuration, 0.001f);

            hub.Dispose();
            gop.Dispose();
            gp.Dispose();
        }

        [Test]
        public void GamePresenter_ForwardsEnemyDamagePopup_AndSkipsInvulnerableGhost()
        {
            var gm = new GameManager(rng: new System.Random(100));
            var view = new MockGameView();
            var presenter = new GamePresenter(gm, view);

            gm.StartRound(21, spawnTestCoins: false, spawnEnemies: false);

            var tankPos = new GridPos(5, 5);
            var tank = new TankEnemy(health: 90, rng: new System.Random(100));
            gm.SpawnEnemy(tank, tankPos);

            gm.Board.SpawnEntity(new Explosion(40, isCritical: true), tankPos, gm);
            Assert.AreEqual(1, view.DamagePopupCalls);
            Assert.AreEqual(tankPos, view.LastDamagePopupPosition);
            Assert.AreEqual(40, view.LastDamagePopupValue);

            // Invisible Ghost takes no damage -> no damage popup
            var ghostPos = new GridPos(7, 7);
            var ghost = new GhostEnemy(health: 40, rng: new System.Random(101));
            gm.SpawnEnemy(ghost, ghostPos);
            ghost.Tick(3.1f, gm); // enters invisible phase
            Assert.IsTrue(ghost.IsInvulnerable);

            gm.Board.SpawnEntity(new Explosion(20), ghost.Position, gm);
            Assert.AreEqual(1, view.DamagePopupCalls);

            presenter.Dispose();
            gm.Board.SpawnEntity(new Explosion(20), tankPos, gm);
            Assert.AreEqual(1, view.DamagePopupCalls);
        }

        [Test]
        public void StoreManager_HighLevels_SaturateCostAndBlockNegativeDebit()
        {
            var store = new StoreManager();
            var player = new Player(1000);

            Assert.IsFalse(player.TryDebit(-1));
            Assert.IsFalse(player.TryDebit(int.MinValue));
            Assert.AreEqual(1000, player.Balance);

            int[] extremeLevels = { 44, 45, 46, 100, 1000 };
            foreach (int level in extremeLevels)
            {
                store.LoadLevels(new Dictionary<UpgradeType, int>
                {
                    { UpgradeType.Radius, level },
                    { UpgradeType.Time, level },
                    { UpgradeType.Speed, level },
                    { UpgradeType.Damage, level },
                    { UpgradeType.Luck, level }
                });

                foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
                {
                    int cost = store.GetCost(type);
                    Assert.Greater(cost, 0, $"{type} at level {level} overflowed to non-positive cost");
                    if (level >= 100)
                    {
                        Assert.AreEqual(int.MaxValue, cost);
                    }

                    Assert.IsFalse(store.CanAfford(type, player));
                    Assert.IsFalse(store.BuyUpgrade(type, player));
                    Assert.AreEqual(level, store.GetLevel(type));
                    Assert.AreEqual(1000, player.Balance);
                }
            }

            var tax = new TaxManager();
            Assert.AreEqual(int.MaxValue, tax.CalculateTaxForRound(250));
        }
    }
}
