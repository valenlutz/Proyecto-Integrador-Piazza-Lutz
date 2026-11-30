using System;
using System.Collections.Generic;
using System.IO;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests
{
    [TestFixture]
    public class Stage5LocalServicesAndFlowTests
    {
        private class MockMenuView : IMenuView
        {
            public bool IsVisible { get; private set; }
            public bool ContinueEnabled { get; private set; }
            public bool LanguageLoading { get; private set; }
            public string LastLanguage { get; private set; }
            public string LastNewGameLabel { get; private set; }
            public int UpdateTextsCalls { get; private set; }

            public event Action OnNewGameClicked;
            public event Action OnContinueClicked;
            public event Action OnLanguageDropdownRequested { add { } remove { } }
            public event Action<string> OnLanguageChanged;
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetContinueEnabled(bool enabled) => ContinueEnabled = enabled;
            public void SetLanguageLoading(bool isLoading) => LanguageLoading = isLoading;
            public void SetLanguageStatusMessage(string message, bool isWarning = false) { }
            public void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages) { }
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }

            public void UpdateTexts(Func<string, string> translate, string currentLanguage)
            {
                UpdateTextsCalls++;
                LastLanguage = currentLanguage;
                LastNewGameLabel = translate("menu.new_game");
            }

            public void ClickNewGame() => OnNewGameClicked?.Invoke();
            public void ClickContinue() => OnContinueClicked?.Invoke();
            public void SelectLanguage(string lang) => OnLanguageChanged?.Invoke(lang);
        }

        private class MockGameView : IGameView
        {
            public bool IsVisible { get; private set; }
            public int UpdateTextsCalls { get; private set; }
            public string LastHudBalanceTemplate { get; private set; }
            public List<(EnemyType Type, string Name, string Description, float Duration)> NewEnemyPopups { get; } =
                new List<(EnemyType Type, string Name, string Description, float Duration)>();

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player) { }
            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt) { }
            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical) { }
            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells) { }
            public void ShowCoinCollectedEffect(GridPos position, int value) { }
            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds)
            {
                NewEnemyPopups.Add((enemyType, enemyName, description, durationSeconds));
            }
            public event Action OnPauseClicked { add { } remove { } }

            public void UpdateTexts(Func<string, string> translate)
            {
                UpdateTextsCalls++;
                LastHudBalanceTemplate = translate("hud.balance");
            }
        }

        private class MockTriviaView : ITriviaView
        {
            public bool IsVisible { get; private set; }
            public int PromptCalls { get; private set; }
            public int LoadingCalls { get; private set; }
            public int QuestionCalls { get; private set; }
            public int ResultCalls { get; private set; }
            public int UpdateTextsCalls { get; private set; }

            public int LastPromptRound { get; private set; }
            public int LastPromptEarnings { get; private set; }
            public TriviaQuestion LastQuestion { get; private set; }
            public bool LastResultParticipated { get; private set; }
            public bool LastResultCorrect { get; private set; }
            public int LastResultDelta { get; private set; }
            public int LastResultNewBalance { get; private set; }
            public bool LastResultUsedFallback { get; private set; }

            public event Action OnParticipateClicked;
            public event Action OnAbstainClicked;
            public event Action<int> OnAnswerSelected;
            public event Action OnContinueClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty)
            {
                PromptCalls++;
                LastPromptRound = round;
                LastPromptEarnings = roundEarnings;
            }

            public void ShowLoading() => LoadingCalls++;

            public void ShowQuestion(TriviaQuestion question, int roundEarnings)
            {
                QuestionCalls++;
                LastQuestion = question;
            }

            public void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback)
            {
                ResultCalls++;
                LastResultParticipated = participated;
                LastResultCorrect = isCorrect;
                LastResultDelta = settledDelta;
                LastResultNewBalance = newBalance;
                LastResultUsedFallback = usedFallback;
            }

            public void UpdateTexts(Func<string, string> translate) => UpdateTextsCalls++;

            public void ClickParticipate() => OnParticipateClicked?.Invoke();
            public void ClickAbstain() => OnAbstainClicked?.Invoke();
            public void SelectAnswer(int index) => OnAnswerSelected?.Invoke(index);
            public void ClickContinue() => OnContinueClicked?.Invoke();
        }

        private class MockStoreView : IStoreView
        {
            public bool IsVisible { get; private set; }
            public int LastBalance { get; private set; }
            public IReadOnlyList<StoreItemDto> LastItems { get; private set; }

            public event Action<UpgradeType> OnBuyUpgradeClicked;
            public event Action OnNextRoundClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void RenderStore(int balance, IReadOnlyList<StoreItemDto> items, int nextTaxAmount, int roundsUntilTax, int currentRound)
            {
                LastBalance = balance;
                LastItems = items;
            }

            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickBuy(UpgradeType type) => OnBuyUpgradeClicked?.Invoke(type);
            public void ClickNextRound() => OnNextRoundClicked?.Invoke();
        }

        private class MockTaxView : ITaxView
        {
            public bool IsVisible { get; private set; }
            public int LastRequiredAmount { get; private set; }
            public int LastPlayerBalance { get; private set; }
            public bool LastCanAfford { get; private set; }

            public event Action OnConfirmTaxClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)
            {
                LastRequiredAmount = requiredAmount;
                LastPlayerBalance = playerBalance;
                LastCanAfford = canAfford;
            }

            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickConfirmTax() => OnConfirmTaxClicked?.Invoke();
        }

        private class MockGameOverView : IGameOverView
        {
            public bool IsVisible { get; private set; }
            public bool LastIsVictory { get; private set; }
            public int LastFinalRound { get; private set; }
            public int LastFinalBalance { get; private set; }

            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void RenderOutcome(bool isVictory, int finalRound, int finalBalance)
            {
                LastIsVictory = isVictory;
                LastFinalRound = finalRound;
                LastFinalBalance = finalBalance;
            }

            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
        }

        [Test]
        public void TriviaRewardCalculator_AppliesNormalAndZeroEarningsRules()
        {
            var calc = new TriviaRewardCalculator();

            // G > 0
            Assert.AreEqual(100, calc.ApplyChoice(100, participated: false, isCorrect: false));
            Assert.AreEqual(200, calc.ApplyChoice(100, participated: true, isCorrect: true));
            Assert.AreEqual(50, calc.ApplyChoice(100, participated: true, isCorrect: false));
            Assert.AreEqual(7, calc.ApplyChoice(15, participated: true, isCorrect: false));

            // G == 0 (or <= 0)
            Assert.AreEqual(0, calc.ApplyChoice(0, participated: false, isCorrect: false));
            Assert.AreEqual(25, calc.ApplyChoice(0, participated: true, isCorrect: true));
            Assert.AreEqual(-30, calc.ApplyChoice(0, participated: true, isCorrect: false));
        }

        [Test]
        public void LocalJsonTriviaService_LoadsRealJson_CoversBandsInEsAndEn_AndAvoidsImmediateRepeat()
        {
            string rawJson = LoadResourceDataJson("trivia_bank.json");
            var service = new LocalJsonTriviaService(rawJson, new System.Random(1234));

            Assert.GreaterOrEqual(service.QuestionCount, 50);

            int[] sampleDifficulties = { 1, 10, 20, 30, 40, 50 };
            string[] languages = { "es", "en" };

            foreach (string lang in languages)
            {
                foreach (int difficulty in sampleDifficulties)
                {
                    TriviaQuestion q = service.GetQuestionAsync(difficulty, lang).GetAwaiter().GetResult();
                    Assert.IsNotNull(q);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(q.Question));
                    Assert.IsNotNull(q.Options);
                    Assert.AreEqual(4, q.Options.Length);
                    Assert.GreaterOrEqual(q.CorrectIndex, 0);
                    Assert.Less(q.CorrectIndex, 4);
                    Assert.GreaterOrEqual(q.Difficulty, 1);
                    Assert.LessOrEqual(q.Difficulty, 50);
                    Assert.LessOrEqual(Math.Abs(q.Difficulty - difficulty), LocalJsonTriviaService.InitialDifficultyWindow);
                    Assert.IsTrue(q.IsFromFallback);

                    var uniqueOptions = new HashSet<string>(q.Options);
                    Assert.AreEqual(4, uniqueOptions.Count);
                }
            }

            // Consecutive draws at the same difficulty avoid repeating the same question
            TriviaQuestion first = service.GetQuestionAsync(25, "es").GetAwaiter().GetResult();
            TriviaQuestion second = service.GetQuestionAsync(25, "es").GetAwaiter().GetResult();
            Assert.AreNotEqual(first.Question, second.Question);
        }

        [Test]
        public void LocalTranslationService_LoadsRealCatalog_SwitchesLanguageAndFallsBackCleanly()
        {
            string rawJson = LoadResourceDataJson("i18n_fallback.json");
            var service = new LocalTranslationService(rawJson);

            Assert.AreEqual("es", service.CurrentLanguage);
            Assert.GreaterOrEqual(service.EntryCount, 60);

            string[] requiredKeys =
            {
                "menu.title", "menu.new_game", "menu.continue", "menu.continue_unavailable",
                "hud.round", "hud.time", "hud.balance", "hud.round_earnings", "hud.crit", "hud.debug_hint",
                "trivia.title", "trivia.earnings_at_stake", "trivia.stakes_normal", "trivia.stakes_zero",
                "trivia.participate", "trivia.abstain", "trivia.result_correct", "trivia.result_wrong",
                "trivia.result_delta_gain", "trivia.result_delta_loss", "trivia.continue_to_store",
                "store.title", "store.balance", "store.tax_due_now", "store.buy", "store.next_round",
                "upgrade.radius.name", "upgrade.time.name", "upgrade.speed.name", "upgrade.damage.name", "upgrade.luck.name",
                "tax.title", "tax.pay_button", "tax.bankrupt_button",
                "gameover.victory_title", "gameover.bankrupt_title", "gameover.play_again", "gameover.main_menu"
            };

            foreach (string key in requiredKeys)
            {
                Assert.IsTrue(service.HasKey(key), $"Missing key: {key}");
                string esText = service.GetText(key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(esText));
                Assert.AreNotEqual(key, esText);
                Assert.IsFalse(esText.Contains("{0} G") || esText.Contains("{1} G") || esText.Contains("{2} G"));
            }

            Assert.IsTrue(service.GetText("hud.balance").Contains("₩"));
            Assert.IsTrue(service.GetText("store.buy").Contains("₩"));
            Assert.IsTrue(service.GetText("trivia.stakes_zero").Contains("₩"));

            int changedEvents = 0;
            service.OnLanguageChanged += () => changedEvents++;
            service.SetLanguageAsync("en").GetAwaiter().GetResult();

            Assert.AreEqual("en", service.CurrentLanguage);
            Assert.AreEqual(1, changedEvents);
            Assert.AreEqual("NEW GAME", service.GetText("menu.new_game"));

            foreach (string key in requiredKeys)
            {
                string enText = service.GetText(key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(enText));
                Assert.AreNotEqual(key, enText);
                Assert.IsFalse(enText.Contains("{0} G") || enText.Contains("{1} G") || enText.Contains("{2} G"));
            }

            Assert.AreEqual("unknown.missing.key", service.GetText("unknown.missing.key"));
        }

        [Test]
        public void MenuPresenter_DrivesNewGameContinueAndLanguageSwitch()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var translation = new LocalTranslationService(i18nJson);
            var menuView = new MockMenuView();

            bool hasSave = false;
            int newGameCalls = 0;
            int continueCalls = 0;

            var presenter = new MenuPresenter(
                menuView,
                translation,
                onNewGameRequested: () => newGameCalls++,
                onContinueRequested: () => continueCalls++,
                hasSaveProvider: () => hasSave);

            presenter.Show();
            Assert.IsTrue(menuView.IsVisible);
            Assert.IsFalse(menuView.ContinueEnabled);
            Assert.AreEqual("es", menuView.LastLanguage);
            Assert.AreEqual("NUEVA PARTIDA", menuView.LastNewGameLabel);

            // Continue click is ignored while disabled
            menuView.ClickContinue();
            Assert.AreEqual(0, continueCalls);
            Assert.IsTrue(menuView.IsVisible);

            // Switching language updates view texts
            menuView.SelectLanguage("en");
            Assert.AreEqual("en", translation.CurrentLanguage);
            Assert.AreEqual("en", menuView.LastLanguage);
            Assert.AreEqual("NEW GAME", menuView.LastNewGameLabel);

            // New game hides menu and triggers callback
            menuView.ClickNewGame();
            Assert.IsFalse(menuView.IsVisible);
            Assert.AreEqual(1, newGameCalls);

            // Continue enabled when save exists
            hasSave = true;
            presenter.Show();
            Assert.IsTrue(menuView.ContinueEnabled);
            menuView.ClickContinue();
            Assert.IsFalse(menuView.IsVisible);
            Assert.AreEqual(1, continueCalls);

            presenter.Dispose();
        }

        [Test]
        public void OfflineRoundHubFlow_Trivia2G_ZeroEarningsDebt_AndBankruptcyToMainMenu_WorkEndToEnd()
        {
            string triviaJson = LoadResourceDataJson("trivia_bank.json");
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var triviaService = new LocalJsonTriviaService(triviaJson, new System.Random(42));
            var translationService = new LocalTranslationService(i18nJson);

            var gm = new GameManager(rng: new System.Random(42), roundEndPolicy: WaitAndDeferSettlementRoundEndPolicy.Instance);
            var menuView = new MockMenuView();
            var gameView = new MockGameView();
            var triviaView = new MockTriviaView();
            var storeView = new MockStoreView();
            var taxView = new MockTaxView();
            var gameOverView = new MockGameOverView();

            MenuPresenter menuPresenter = null;
            menuPresenter = new MenuPresenter(
                menuView,
                translationService,
                onNewGameRequested: () => gm.StartRound(1, spawnTestCoins: false, spawnEnemies: true));

            var gamePresenter = new GamePresenter(gm, gameView, translationService);
            var gameOverPresenter = new GameOverPresenter(
                gameOverView,
                onRestartRequested: () => gm.StartNewGame(spawnEnemies: true),
                onMainMenuRequested: () => menuPresenter.Show(),
                translationService: translationService);

            var hubPresenter = new RoundHubPresenter(
                gm,
                gamePresenter,
                storeView,
                taxView,
                gameOverPresenter,
                getBaseRoundDuration: null,
                triviaView: triviaView,
                triviaService: triviaService,
                translationService: translationService);

            Assert.AreSame(WaitAndDeferSettlementRoundEndPolicy.Instance, gm.RoundEndPolicy);

            // Start from Menu -> New Game
            menuPresenter.Show();
            menuView.ClickNewGame();
            Assert.IsTrue(gameView.IsVisible);
            Assert.AreEqual(1, gm.CurrentRound);

            // Part A: Round 1 ends with G = 40 -> Trivia Prompt (question NOT loaded yet) -> Participate -> Correct -> 2G = 80
            gm.Player.AddEarnings(40);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            Assert.IsFalse(gameView.IsVisible);
            Assert.IsTrue(triviaView.IsVisible);
            Assert.AreEqual(1, triviaView.PromptCalls);
            Assert.AreEqual(0, triviaView.QuestionCalls);
            Assert.AreEqual(0, gm.Player.Balance); // deferred until Trivia choice

            triviaView.ClickParticipate();
            Assert.AreEqual(1, triviaView.QuestionCalls);
            Assert.IsNotNull(triviaView.LastQuestion);

            triviaView.SelectAnswer(triviaView.LastQuestion.CorrectIndex);
            Assert.AreEqual(1, triviaView.ResultCalls);
            Assert.IsTrue(triviaView.LastResultCorrect);
            Assert.AreEqual(80, triviaView.LastResultDelta);
            Assert.AreEqual(80, gm.Player.Balance);
            Assert.AreEqual(0, gm.Player.RoundEarnings);
            Assert.IsTrue(triviaView.LastResultUsedFallback);

            triviaView.ClickContinue();
            Assert.IsFalse(triviaView.IsVisible);
            Assert.IsTrue(storeView.IsVisible);
            Assert.AreEqual(80, storeView.LastBalance);
            Assert.AreEqual("Radio de Explosión", storeView.LastItems[0].DisplayName);

            // Abstain branch check on Round 2
            storeView.ClickNextRound();
            Assert.IsTrue(gameView.IsVisible);
            Assert.AreEqual(2, gm.CurrentRound);
            gm.Player.AddEarnings(30);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            Assert.IsTrue(triviaView.IsVisible);
            triviaView.ClickAbstain();
            Assert.IsFalse(triviaView.IsVisible);
            Assert.IsTrue(storeView.IsVisible);
            Assert.AreEqual(110, gm.Player.Balance);
            Assert.AreEqual(0, gm.Player.RoundEarnings);

            // Part B: Round 5 with G = 0 and Balance = 10 -> Wrong answer => -30 => Balance = -20 (debt) -> Store blocks -> Tax Bankruptcy -> Main Menu
            gm.JumpToRound(5);
            gm.Player.SetBalance(10);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);

            Assert.IsTrue(triviaView.IsVisible);
            Assert.AreEqual(0, triviaView.LastPromptEarnings);
            triviaView.ClickParticipate();
            int wrongIndex = (triviaView.LastQuestion.CorrectIndex + 1) % 4;
            triviaView.SelectAnswer(wrongIndex);

            Assert.IsFalse(triviaView.LastResultCorrect);
            Assert.AreEqual(-30, triviaView.LastResultDelta);
            Assert.AreEqual(-20, gm.Player.Balance);
            Assert.AreEqual(-20, triviaView.LastResultNewBalance);

            triviaView.ClickContinue();
            Assert.IsTrue(storeView.IsVisible);
            Assert.AreEqual(-20, storeView.LastBalance);
            foreach (StoreItemDto item in storeView.LastItems)
            {
                Assert.IsFalse(item.CanAfford);
            }

            storeView.ClickBuy(UpgradeType.Radius);
            Assert.AreEqual(0, gm.Store.GetLevel(UpgradeType.Radius));
            Assert.AreEqual(-20, gm.Player.Balance);

            storeView.ClickNextRound();
            Assert.IsTrue(taxView.IsVisible);
            Assert.AreEqual(150, taxView.LastRequiredAmount);
            Assert.AreEqual(-20, taxView.LastPlayerBalance);
            Assert.IsFalse(taxView.LastCanAfford);

            taxView.ClickConfirmTax();
            Assert.IsFalse(taxView.IsVisible);
            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsFalse(gameOverView.LastIsVictory);
            Assert.AreEqual(5, gameOverView.LastFinalRound);
            Assert.AreEqual(-20, gameOverView.LastFinalBalance);

            gameOverView.ClickMainMenu();
            Assert.IsFalse(gameOverView.IsVisible);
            Assert.IsTrue(menuView.IsVisible);

            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
            menuPresenter.Dispose();
        }

        private sealed class MockTutorialView : ITutorialView
        {
            public bool IsVisible { get; private set; }
            public bool LastShowDontShowAgain { get; private set; }
            public bool LastDontShowAgainChecked { get; private set; }
            public bool LastIsNewGameIntro { get; private set; }
            public IReadOnlyList<TutorialEnemyEntryDto> LastEnemies { get; private set; }
            public string LastTitle { get; private set; }

            public event Action<bool> OnDontShowAgainChanged;
            public event Action OnCloseClicked;

            public void Show(bool showDontShowAgainOption, bool dontShowAgainChecked, bool isNewGameIntro)
            {
                IsVisible = true;
                LastShowDontShowAgain = showDontShowAgainOption;
                LastDontShowAgainChecked = dontShowAgainChecked;
                LastIsNewGameIntro = isNewGameIntro;
            }

            public void Hide() => IsVisible = false;
            public void RenderEnemies(IReadOnlyList<TutorialEnemyEntryDto> enemies) => LastEnemies = enemies;
            public void UpdateTexts(Func<string, string> translate) => LastTitle = translate?.Invoke("tutorial.title");
            public void ToggleDontShowAgain(bool skip) => OnDontShowAgainChanged?.Invoke(skip);
            public void ClickClose() => OnCloseClicked?.Invoke();
        }

        private sealed class InMemoryTutorialPreferencesStorage : ITutorialPreferencesStorage
        {
            public bool SkipTutorial { get; set; }
            public bool LoadSkipTutorialOnNewGame() => SkipTutorial;
            public void SaveSkipTutorialOnNewGame(bool skip) => SkipTutorial = skip;
        }

        private sealed class StubPauseView : IPauseView
        {
            public bool IsVisible { get; private set; }

            public event Action OnResumeClicked { add { } remove { } }
            public event Action OnRestartClicked { add { } remove { } }
            public event Action OnMainMenuClicked { add { } remove { } }
            public event Action OnTutorialClicked;
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }
            public void UpdateTexts(Func<string, string> translate) { }
            public void ClickTutorial() => OnTutorialClicked?.Invoke();
        }

        [Test]
        public void RoundEnemiesData_GetNewlyUnlockedTypes_ReturnsOnlyTypesUnlockedOnExactRound()
        {
            var data = new RoundEnemiesData(new System.Random(1));

            CollectionAssert.AreEqual(new[] { EnemyType.Basic }, data.GetNewlyUnlockedTypes(1));
            CollectionAssert.IsEmpty(data.GetNewlyUnlockedTypes(2));
            CollectionAssert.IsEmpty(data.GetNewlyUnlockedTypes(5));
            CollectionAssert.AreEqual(new[] { EnemyType.Evasive }, data.GetNewlyUnlockedTypes(6));
            CollectionAssert.AreEqual(new[] { EnemyType.Teleporter }, data.GetNewlyUnlockedTypes(46));
            CollectionAssert.IsEmpty(data.GetNewlyUnlockedTypes(50));
        }

        [Test]
        public void TutorialPresenter_RendersAll10Enemies_PersistsSkipPreference_AndIntegratesWithPause()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var translation = new LocalTranslationService(i18nJson, "es");
            var roundData = new RoundEnemiesData(new System.Random(2));
            var storage = new InMemoryTutorialPreferencesStorage();
            var tutorialView = new MockTutorialView();
            var tutorialPresenter = new TutorialPresenter(tutorialView, roundData, storage, translation);

            Assert.IsFalse(tutorialPresenter.ShouldSkipOnNewGame);

            bool startCallbackInvoked = false;
            tutorialPresenter.ShowForNewGame(() => startCallbackInvoked = true);

            Assert.IsTrue(tutorialPresenter.IsOpen);
            Assert.IsTrue(tutorialView.IsVisible);
            Assert.IsTrue(tutorialView.LastShowDontShowAgain);
            Assert.IsFalse(tutorialView.LastDontShowAgainChecked);
            Assert.IsTrue(tutorialView.LastIsNewGameIntro);
            Assert.AreEqual("GUÍA Y ENCICLOPEDIA DE LA FÁBRICA", tutorialView.LastTitle);
            Assert.IsNotNull(tutorialView.LastEnemies);
            Assert.AreEqual(10, tutorialView.LastEnemies.Count);
            Assert.AreEqual(EnemyType.Basic, tutorialView.LastEnemies[0].Type);
            Assert.AreEqual("Básico", tutorialView.LastEnemies[0].Name);
            Assert.IsFalse(string.IsNullOrWhiteSpace(tutorialView.LastEnemies[0].Description));
            Assert.IsFalse(string.IsNullOrWhiteSpace(tutorialView.LastEnemies[0].RewardText));

            tutorialView.ToggleDontShowAgain(true);
            Assert.IsTrue(tutorialPresenter.ShouldSkipOnNewGame);

            // Language switch updates tutorial texts and enemy table dynamically
            translation.SetLanguageAsync("en").GetAwaiter().GetResult();
            Assert.AreEqual("FACTORY GUIDE & ENCYCLOPEDIA", tutorialView.LastTitle);
            Assert.AreEqual("Basic", tutorialView.LastEnemies[0].Name);

            tutorialView.ClickClose();
            Assert.IsFalse(tutorialPresenter.IsOpen);
            Assert.IsFalse(tutorialView.IsVisible);
            Assert.IsTrue(startCallbackInvoked);

            // Opening from Pause hides pause modal, keeps game paused, and returns to Pause on close
            var gm = new GameManager(rng: new System.Random(3));
            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            var pauseView = new StubPauseView();
            PausePresenter pausePresenter = null;
            pausePresenter = new PausePresenter(
                gm,
                pauseView,
                onRestartRequested: () => { },
                onMainMenuRequested: () => { },
                translationService: translation,
                onTutorialRequested: () => tutorialPresenter.ShowFromPause(() => pausePresenter.Pause()));

            pausePresenter.Pause();
            Assert.IsTrue(gm.IsPaused);
            Assert.IsTrue(pauseView.IsVisible);

            pauseView.ClickTutorial();
            Assert.IsFalse(pauseView.IsVisible);
            Assert.IsTrue(gm.IsPaused);
            Assert.IsTrue(tutorialView.IsVisible);
            Assert.IsFalse(tutorialView.LastShowDontShowAgain);
            Assert.IsFalse(tutorialView.LastIsNewGameIntro);

            tutorialView.ClickClose();
            Assert.IsFalse(tutorialView.IsVisible);
            Assert.IsTrue(pauseView.IsVisible);
            Assert.IsTrue(gm.IsPaused);

            pausePresenter.Dispose();
            tutorialPresenter.Dispose();
        }

        [Test]
        public void GamePresenter_ShowsTwoSecondNewEnemyPopup_OnlyOnEnemyUnlockRounds()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var translation = new LocalTranslationService(i18nJson, "es");
            var gm = new GameManager(rng: new System.Random(11));
            var gameView = new MockGameView();
            var presenter = new GamePresenter(gm, gameView, translation);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            Assert.AreEqual(1, gameView.NewEnemyPopups.Count);
            Assert.AreEqual(EnemyType.Basic, gameView.NewEnemyPopups[0].Type);
            Assert.AreEqual("Básico", gameView.NewEnemyPopups[0].Name);
            Assert.AreEqual(GamePresenter.NewEnemyPopupDurationSeconds, gameView.NewEnemyPopups[0].Duration, 0.001f);

            gm.StartRound(2, spawnTestCoins: false, spawnEnemies: false);
            gm.StartRound(5, spawnTestCoins: false, spawnEnemies: false);
            Assert.AreEqual(1, gameView.NewEnemyPopups.Count);

            gm.StartRound(6, spawnTestCoins: false, spawnEnemies: false);
            Assert.AreEqual(2, gameView.NewEnemyPopups.Count);
            Assert.AreEqual(EnemyType.Evasive, gameView.NewEnemyPopups[1].Type);
            Assert.AreEqual("Evasivo", gameView.NewEnemyPopups[1].Name);
            Assert.AreEqual(2.0f, gameView.NewEnemyPopups[1].Duration, 0.001f);

            gm.StartRound(46, spawnTestCoins: false, spawnEnemies: false);
            Assert.AreEqual(3, gameView.NewEnemyPopups.Count);
            Assert.AreEqual(EnemyType.Teleporter, gameView.NewEnemyPopups[2].Type);
            Assert.AreEqual("Teletransportador", gameView.NewEnemyPopups[2].Name);

            presenter.Dispose();
        }

        private static string LoadResourceDataJson(string fileName)
        {
            string[] roots =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            foreach (string startRoot in roots)
            {
                var dir = new DirectoryInfo(startRoot);
                while (dir != null)
                {
                    string candidate1 = Path.Combine(dir.FullName, "ProyectoIntegrador", "Assets", "Resources", "Data", fileName);
                    if (File.Exists(candidate1))
                    {
                        return File.ReadAllText(candidate1);
                    }

                    string candidate2 = Path.Combine(dir.FullName, "Assets", "Resources", "Data", fileName);
                    if (File.Exists(candidate2))
                    {
                        return File.ReadAllText(candidate2);
                    }

                    dir = dir.Parent;
                }
            }

            throw new FileNotFoundException($"Could not locate Resources/Data/{fileName} from current directory or base directory.");
        }
    }
}
