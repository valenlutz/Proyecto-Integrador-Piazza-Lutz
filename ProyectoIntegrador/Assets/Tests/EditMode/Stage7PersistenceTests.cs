using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests
{
    [TestFixture]
    public class Stage7PersistenceTests
    {
        private class MockMenuView : IMenuView
        {
            public bool IsVisible { get; private set; }
            public bool ContinueEnabled { get; private set; }
            public string CurrentLanguage { get; private set; }

            public event Action OnNewGameClicked;
            public event Action OnContinueClicked;
            public event Action OnLanguageDropdownRequested { add { } remove { } }
            public event Action<string> OnLanguageChanged;
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetContinueEnabled(bool enabled) => ContinueEnabled = enabled;
            public void SetLanguageLoading(bool isLoading) { }
            public void SetLanguageStatusMessage(string message, bool isWarning = false) { }
            public void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages) { }
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }
            public void UpdateTexts(Func<string, string> translate, string currentLanguage) => CurrentLanguage = currentLanguage;
            public void ClickNewGame() => OnNewGameClicked?.Invoke();
            public void ClickContinue() => OnContinueClicked?.Invoke();
            public void SelectLanguage(string lang) => OnLanguageChanged?.Invoke(lang);
        }

        private class MockGameView : IGameView
        {
            public bool IsVisible { get; private set; }
            public event Action OnPauseClicked;
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player) { }
            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt) { }
            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical) { }
            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells) { }
            public void ShowCoinCollectedEffect(GridPos position, int value) { }
            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickPause() => OnPauseClicked?.Invoke();
        }

        private class MockTriviaView : ITriviaView
        {
            public bool IsVisible { get; private set; }
            public event Action OnParticipateClicked;
            public event Action OnAbstainClicked;
            public event Action<int> OnAnswerSelected;
            public event Action OnContinueClicked;
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty) { }
            public void ShowLoading() { }
            public void ShowQuestion(TriviaQuestion question, int roundEarnings) { }
            public void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickAbstain() => OnAbstainClicked?.Invoke();
            public void ClickParticipate() => OnParticipateClicked?.Invoke();
            public void SelectAnswer(int idx) => OnAnswerSelected?.Invoke(idx);
            public void ClickContinue() => OnContinueClicked?.Invoke();
        }

        private class MockStoreView : IStoreView
        {
            public bool IsVisible { get; private set; }
            public event Action<UpgradeType> OnBuyUpgradeClicked;
            public event Action OnNextRoundClicked;
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void RenderStore(int balance, IReadOnlyList<StoreItemDto> items, int nextTaxAmount, int roundsUntilTax, int currentRound) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickBuy(UpgradeType type) => OnBuyUpgradeClicked?.Invoke(type);
            public void ClickNextRound() => OnNextRoundClicked?.Invoke();
        }

        private class MockTaxView : ITaxView
        {
            public bool IsVisible { get; private set; }
            public event Action OnConfirmTaxClicked;
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickConfirm() => OnConfirmTaxClicked?.Invoke();
        }

        private class MockGameOverView : IGameOverView
        {
            public bool IsVisible { get; private set; }
            public bool LastVictory { get; private set; }
            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void RenderOutcome(bool isVictory, int finalRound, int finalBalance) => LastVictory = isVictory;
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
        }

        private class MockPauseView : IPauseView
        {
            public bool IsVisible { get; private set; }
            public event Action OnResumeClicked;
            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;
            public event Action OnTutorialClicked { add { } remove { } }
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }
            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickResume() => OnResumeClicked?.Invoke();
            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
        }

        private class StubTriviaService : ITriviaService
        {
            public bool HandlesTranslation => false;

            public Task<TriviaQuestion> GetQuestionAsync(int difficulty, string languageCode, CancellationToken ct = default)
            {
                return Task.FromResult(new TriviaQuestion
                {
                    Question = "Test?",
                    Options = new[] { "A", "B", "C", "D" },
                    CorrectIndex = 0,
                    Difficulty = difficulty,
                    IsFromFallback = true
                });
            }
        }

        [Test]
        public void LocalStorage_RoundTripsValidSaveData_RejectsInvalidAndClearsCleanly()
        {
            var storage = new LocalStorage();
            storage.ClearSave();
            Assert.IsFalse(storage.HasSave());
            Assert.IsNull(storage.Load());

            var data = new SaveData
            {
                CurrentRound = 12,
                Balance = 345,
                NextTaxAmount = 256,
                RadiusLevel = 2,
                TimeLevel = 1,
                SpeedLevel = 3,
                DamageLevel = 4,
                LuckLevel = 2,
                LanguageCode = "fr"
            };

            storage.Save(data);
            Assert.IsTrue(storage.HasSave());

            SaveData loaded = storage.Load();
            Assert.IsNotNull(loaded);
            Assert.AreEqual(12, loaded.CurrentRound);
            Assert.AreEqual(345, loaded.Balance);
            Assert.AreEqual(256, loaded.NextTaxAmount);
            Assert.AreEqual(2, loaded.RadiusLevel);
            Assert.AreEqual(1, loaded.TimeLevel);
            Assert.AreEqual(3, loaded.SpeedLevel);
            Assert.AreEqual(4, loaded.DamageLevel);
            Assert.AreEqual(2, loaded.LuckLevel);
            Assert.AreEqual("fr", loaded.LanguageCode);
            Assert.AreEqual("fr", storage.LoadLanguagePreference("es"));

            // Invalid saves (round out of range or negative upgrade) are ignored cleanly
            storage.Save(new SaveData { CurrentRound = 0, Balance = 100 });
            Assert.AreEqual(12, storage.Load().CurrentRound);

            storage.Save(new SaveData { CurrentRound = 51, Balance = 100 });
            Assert.AreEqual(12, storage.Load().CurrentRound);

            storage.Save(new SaveData { CurrentRound = 5, DamageLevel = -1 });
            Assert.AreEqual(12, storage.Load().CurrentRound);

            storage.ClearSave();
            Assert.IsFalse(storage.HasSave());
            Assert.IsNull(storage.Load());
            Assert.AreEqual("fr", storage.LoadLanguagePreference("es"));
        }

        [Test]
        public void GameManager_LoadGame_RestoresStatsBalanceTaxAndCleanRoundStart()
        {
            var gm = new GameManager(rng: new System.Random(7));
            var save = new SaveData
            {
                CurrentRound = 16,
                Balance = -15, // Debt preserved
                NextTaxAmount = 410,
                RadiusLevel = 2,
                TimeLevel = 3,
                SpeedLevel = 1,
                DamageLevel = 2,
                LuckLevel = 4,
                LanguageCode = "en"
            };

            Assert.IsFalse(gm.LoadGame(null));
            Assert.IsFalse(gm.LoadGame(new SaveData { CurrentRound = 0 }));

            Assert.IsTrue(gm.LoadGame(save, spawnEnemies: true));
            Assert.AreEqual(16, gm.CurrentRound);
            Assert.AreEqual(-15, gm.Player.Balance);
            Assert.AreEqual(0, gm.Player.RoundEarnings);
            Assert.AreEqual(410, gm.Tax.CurrentTax);
            Assert.AreEqual(4, gm.Player.ExplosionRadius);
            Assert.AreEqual(44, gm.Player.ExplosionDamage);
            Assert.AreEqual(4, gm.Player.LuckLevel);
            Assert.AreEqual(29f, gm.RoundDuration, 0.001f);
            Assert.AreEqual(29f, gm.RoundTimeRemaining, 0.001f);
            Assert.IsTrue(gm.IsRoundActive);
            Assert.Greater(gm.Enemies.Count, 0);
        }

        [Test]
        public void PersistenceLifecycle_AutoSavesOnRoundStart_ContinuesFromPauseMenu_AndClearsOnVictoryAndBankruptcy()
        {
            var storage = new LocalStorage();
            storage.ClearSave();

            var gm = new GameManager(rng: new System.Random(12), roundEndPolicy: WaitAndDeferSettlementRoundEndPolicy.Instance);
            var translation = new LocalTranslationService(initialLanguage: "es");
            var menuView = new MockMenuView();
            var gameView = new MockGameView();
            var triviaView = new MockTriviaView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gameOverView = new MockGameOverView();
            var pauseView = new MockPauseView();

            var gamePresenter = new GamePresenter(gm, gameView, translation);
            var gameOverPresenter = new GameOverPresenter(gameOverView, () => { }, null, translation);
            var hubPresenter = new RoundHubPresenter(
                gm,
                gamePresenter,
                storeView,
                taxView,
                gameOverPresenter,
                null,
                triviaView,
                new StubTriviaService(),
                translation,
                storage);

            MenuPresenter menuPresenter = null;
            PausePresenter pausePresenter = null;

            menuPresenter = new MenuPresenter(
                menuView,
                translation,
                onNewGameRequested: () => gm.StartNewGame(spawnEnemies: true),
                onContinueRequested: () => gm.LoadGame(storage.Load(), spawnEnemies: true),
                hasSaveProvider: () => storage.HasSave());

            pausePresenter = new PausePresenter(
                gm,
                pauseView,
                onRestartRequested: () =>
                {
                    storage.ClearSave();
                    gm.StartNewGame(spawnEnemies: true);
                },
                onMainMenuRequested: () => menuPresenter.Show(),
                translation);

            // Initially no save -> Continue disabled
            menuPresenter.Show();
            Assert.IsFalse(menuView.ContinueEnabled);

            // Start New Game -> auto-saves Round 1
            menuView.ClickNewGame();
            Assert.IsTrue(storage.HasSave());
            Assert.AreEqual(1, storage.Load().CurrentRound);

            // Finish Round 1 with 50 earned -> Abstain Trivia -> Buy Radius (25) -> Advance to Round 2 (auto-saves Round 2)
            gm.Player.AddEarnings(50);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            triviaView.ClickAbstain();
            storeView.ClickBuy(UpgradeType.Radius);
            storeView.ClickNextRound();

            Assert.AreEqual(2, gm.CurrentRound);
            SaveData savedRound2 = storage.Load();
            Assert.IsNotNull(savedRound2);
            Assert.AreEqual(2, savedRound2.CurrentRound);
            Assert.AreEqual(25, savedRound2.Balance);
            Assert.AreEqual(1, savedRound2.RadiusLevel);

            // Pause -> Main Menu -> Continue must be enabled and restore Round 2 on a fresh GameManager
            pausePresenter.Pause();
            pauseView.ClickMainMenu();
            Assert.IsFalse(gm.IsRoundActive);
            Assert.IsTrue(menuView.IsVisible);
            Assert.IsTrue(menuView.ContinueEnabled);

            var gmReloaded = new GameManager(rng: new System.Random(13));
            Assert.IsTrue(gmReloaded.LoadGame(storage.Load(), spawnEnemies: true));
            Assert.AreEqual(2, gmReloaded.CurrentRound);
            Assert.AreEqual(25, gmReloaded.Player.Balance);
            Assert.AreEqual(1, gmReloaded.Store.GetLevel(UpgradeType.Radius));

            // Continue on original manager -> resumes Round 2
            menuView.ClickContinue();
            Assert.AreEqual(2, gm.CurrentRound);

            // Bankruptcy on Round 5 clears save
            gm.JumpToRound(5);
            gm.Player.SetBalance(10);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            triviaView.ClickAbstain();
            storeView.ClickNextRound();
            taxView.ClickConfirm();
            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsFalse(gameOverView.LastVictory);
            Assert.IsFalse(storage.HasSave());

            // Victory on Round 50 clears save
            gm.JumpToRound(50);
            gm.Player.SetBalance(11000);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            triviaView.ClickAbstain();
            storeView.ClickNextRound();
            taxView.ClickConfirm();
            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsTrue(gameOverView.LastVictory);
            Assert.IsFalse(storage.HasSave());

            pausePresenter.Dispose();
            menuPresenter.Dispose();
            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
        }
    }
}
