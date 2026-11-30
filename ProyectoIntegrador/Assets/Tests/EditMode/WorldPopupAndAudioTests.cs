using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using IncrementalExplosions.Infrastructure;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using IncrementalExplosions.Views;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests.EditMode
{
    [TestFixture]
    public class WorldPopupAndAudioTests
    {
        private sealed class SpyAudioService : IAudioService
        {
            public float MusicVolume { get; private set; } = 0.65f;
            public float SfxVolume { get; private set; } = 0.85f;
            public MusicContext LastMusicContext { get; private set; } = MusicContext.None;
            public List<MusicContext> MusicContextHistory { get; } = new List<MusicContext>();
            public bool LastDucked { get; private set; }
            public List<bool> DuckHistory { get; } = new List<bool>();
            public int UnlockAudioCalls { get; private set; }
            public List<bool> ExplosionCalls { get; } = new List<bool>();
            public List<int> CriticalHitImpactCounts { get; } = new List<int>();
            public List<EnemyType> EnemyKilledTypes { get; } = new List<EnemyType>();
            public int ImmolatorDetonationCalls { get; private set; }
            public List<int> CoinCollectedValues { get; } = new List<int>();
            public int CoinDestroyedCalls { get; private set; }
            public int StorePurchaseCalls { get; private set; }
            public int TaxPaidCalls { get; private set; }
            public List<bool> TriviaResults { get; } = new List<bool>();
            public List<bool> GameOverResults { get; } = new List<bool>();
            public int UiClickCalls { get; private set; }

            public void SetMusicVolume(float volume)
            {
                MusicVolume = Mathf.Clamp01(volume);
            }

            public void SetSfxVolume(float volume)
            {
                SfxVolume = Mathf.Clamp01(volume);
            }

            public void SetMusicContext(MusicContext context)
            {
                LastMusicContext = context;
                MusicContextHistory.Add(context);
            }

            public void SetMusicDucked(bool ducked)
            {
                LastDucked = ducked;
                DuckHistory.Add(ducked);
            }

            public void UnlockAudio() => UnlockAudioCalls++;
            public void PlayExplosion(bool isCritical) => ExplosionCalls.Add(isCritical);
            public void PlayCriticalHitImpact(int simultaneousHitCount) => CriticalHitImpactCounts.Add(simultaneousHitCount);
            public void PlayEnemyKilled(EnemyType enemyType) => EnemyKilledTypes.Add(enemyType);
            public void PlayImmolatorDetonation() => ImmolatorDetonationCalls++;
            public void PlayCoinCollected(int value) => CoinCollectedValues.Add(value);
            public void PlayCoinDestroyed() => CoinDestroyedCalls++;
            public void PlayStorePurchase() => StorePurchaseCalls++;
            public void PlayTaxPaid() => TaxPaidCalls++;
            public void PlayTriviaResult(bool isCorrect) => TriviaResults.Add(isCorrect);
            public void PlayGameOver(bool isVictory) => GameOverResults.Add(isVictory);
            public void PlayUiClick() => UiClickCalls++;
        }

        private sealed class SpyGameView : IGameView
        {
            public bool IsVisible { get; private set; }
            public List<(IReadOnlyList<GridPos> Cells, bool IsCritical)> ExplosionEffects { get; } =
                new List<(IReadOnlyList<GridPos> Cells, bool IsCritical)>();
            public List<(GridPos Position, int Damage, bool IsCritical)> DamagePopups { get; } =
                new List<(GridPos Position, int Damage, bool IsCritical)>();
            public List<(GridPos Position, int Value)> CoinEffects { get; } =
                new List<(GridPos Position, int Value)>();
            public int ImmolatorDetonationCalls { get; private set; }

            public event Action OnPauseClicked { add { } remove { } }

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player) { }
            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt) { }

            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical)
            {
                ExplosionEffects.Add((cells, isCritical));
            }

            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells)
            {
                ImmolatorDetonationCalls++;
            }

            public void ShowCoinCollectedEffect(GridPos position, int value)
            {
                CoinEffects.Add((position, value));
            }

            public void ShowDamagePopup(GridPos position, int damage, bool isCritical)
            {
                DamagePopups.Add((position, damage, isCritical));
            }

            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
        }

        private sealed class SpyMenuView : IMenuView
        {
            public bool IsVisible { get; private set; }
            public float LastMusicVolume { get; private set; } = -1f;
            public float LastSfxVolume { get; private set; } = -1f;
            public int SetAudioVolumesCalls { get; private set; }

            public event Action OnNewGameClicked;
            public event Action OnContinueClicked;
            public event Action OnLanguageDropdownRequested { add { } remove { } }
            public event Action<string> OnLanguageChanged;
            public event Action<float> OnMusicVolumeChanged;
            public event Action<float> OnSfxVolumeChanged;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetContinueEnabled(bool enabled) { }
            public void SetLanguageLoading(bool isLoading) { }
            public void SetLanguageStatusMessage(string message, bool isWarning = false) { }
            public void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages) { }

            public void SetAudioVolumes(float musicVolume, float sfxVolume)
            {
                SetAudioVolumesCalls++;
                LastMusicVolume = musicVolume;
                LastSfxVolume = sfxVolume;
            }

            public void UpdateTexts(Func<string, string> translate, string currentLanguage) { }

            public void ClickNewGame() => OnNewGameClicked?.Invoke();
            public void ClickContinue() => OnContinueClicked?.Invoke();
            public void SelectLanguage(string lang) => OnLanguageChanged?.Invoke(lang);
            public void ChangeMusicVolume(float volume) => OnMusicVolumeChanged?.Invoke(volume);
            public void ChangeSfxVolume(float volume) => OnSfxVolumeChanged?.Invoke(volume);
        }

        private sealed class SpyPauseView : IPauseView
        {
            public bool IsVisible { get; private set; }
            public float LastMusicVolume { get; private set; } = -1f;
            public float LastSfxVolume { get; private set; } = -1f;
            public int SetAudioVolumesCalls { get; private set; }

            public event Action OnResumeClicked;
            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;
            public event Action OnTutorialClicked { add { } remove { } }
            public event Action<float> OnMusicVolumeChanged;
            public event Action<float> OnSfxVolumeChanged;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void SetAudioVolumes(float musicVolume, float sfxVolume)
            {
                SetAudioVolumesCalls++;
                LastMusicVolume = musicVolume;
                LastSfxVolume = sfxVolume;
            }

            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickResume() => OnResumeClicked?.Invoke();
            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
            public void ChangeMusicVolume(float volume) => OnMusicVolumeChanged?.Invoke(volume);
            public void ChangeSfxVolume(float volume) => OnSfxVolumeChanged?.Invoke(volume);
        }

        private sealed class SpyStoreView : IStoreView
        {
            public bool IsVisible { get; private set; }
            public int LastBalance { get; private set; }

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
                LastBalance = balance;
            }

            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickBuy(UpgradeType type) => OnBuyUpgradeClicked?.Invoke(type);
            public void ClickNextRound() => OnNextRoundClicked?.Invoke();
        }

        private sealed class SpyTaxView : ITaxView
        {
            public bool IsVisible { get; private set; }
            public bool LastCanAfford { get; private set; }

            public event Action OnConfirmTaxClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;

            public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)
            {
                LastCanAfford = canAfford;
            }

            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickConfirmTax() => OnConfirmTaxClicked?.Invoke();
        }

        private sealed class SpyTriviaView : ITriviaView
        {
            public bool IsVisible { get; private set; }
            public TriviaQuestion LastQuestion { get; private set; }

            public event Action OnParticipateClicked;
            public event Action OnAbstainClicked;
            public event Action<int> OnAnswerSelected;
            public event Action OnContinueClicked;

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty) { }
            public void ShowLoading() { }
            public void ShowQuestion(TriviaQuestion question, int roundEarnings) => LastQuestion = question;
            public void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback) { }
            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickParticipate() => OnParticipateClicked?.Invoke();
            public void ClickAbstain() => OnAbstainClicked?.Invoke();
            public void SelectAnswer(int index) => OnAnswerSelected?.Invoke(index);
            public void ClickContinue() => OnContinueClicked?.Invoke();
        }

        private sealed class SpyGameOverView : IGameOverView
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

        private sealed class StubTriviaService : ITriviaService
        {
            private readonly int _correctIndex;

            public bool HandlesTranslation => false;

            public StubTriviaService(int correctIndex = 1)
            {
                _correctIndex = correctIndex;
            }

            public Task<TriviaQuestion> GetQuestionAsync(
                int difficulty,
                string languageCode,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new TriviaQuestion
                {
                    Question = "Which factory produces Wonka bars?",
                    Options = new[] { "A", "B", "C", "D" },
                    CorrectIndex = _correctIndex,
                    Difficulty = difficulty,
                    IsFromFallback = true
                });
            }
        }

        [Test]
        public void CriticalExplosion_HittingZeroEnemies_EmitsZeroPopupsAndZeroCritAudio()
        {
            int critSeed = FindDeterministicCritSeed(wantCritical: true);
            var gm = new GameManager(rng: new System.Random(critSeed));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            gm.TriggerCrossExplosion();

            Assert.AreEqual(1, view.ExplosionEffects.Count);
            Assert.IsTrue(view.ExplosionEffects[0].IsCritical);
            Assert.AreEqual(1, audio.ExplosionCalls.Count);
            Assert.IsTrue(audio.ExplosionCalls[0]);
            Assert.AreEqual(0, view.DamagePopups.Count);
            Assert.AreEqual(0, audio.CriticalHitImpactCounts.Count);

            presenter.Dispose();
        }

        [Test]
        public void CriticalExplosion_HittingTwoEnemies_EmitsTwoCritPopupsAndOneScaledCritImpact()
        {
            int critSeed = FindDeterministicCritSeed(wantCritical: true);
            var gm = new GameManager(rng: new System.Random(critSeed));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            GridPos pos1 = gm.Player.Position + GridPos.right;
            GridPos pos2 = gm.Player.Position + GridPos.left;
            gm.SpawnEnemy(new BasicEnemy(health: 60, rng: new System.Random(1)), pos1);
            gm.SpawnEnemy(new BasicEnemy(health: 60, rng: new System.Random(2)), pos2);

            gm.TriggerCrossExplosion();

            Assert.AreEqual(1, audio.ExplosionCalls.Count);
            Assert.IsTrue(audio.ExplosionCalls[0]);
            Assert.AreEqual(2, view.DamagePopups.Count);

            var popupPositions = new List<GridPos>();
            foreach (var popup in view.DamagePopups)
            {
                Assert.IsTrue(popup.IsCritical);
                Assert.AreEqual(40, popup.Damage);
                popupPositions.Add(popup.Position);
            }

            CollectionAssert.AreEquivalent(new[] { pos1, pos2 }, popupPositions);
            Assert.AreEqual(1, audio.CriticalHitImpactCounts.Count);
            Assert.AreEqual(2, audio.CriticalHitImpactCounts[0]);

            presenter.Dispose();
        }

        [Test]
        public void CriticalExplosion_HittingFiveEnemies_EmitsFiveCritPopupsAndCritImpactCountFive()
        {
            int critSeed = FindDeterministicCritSeed(wantCritical: true);
            var gm = new GameManager(rng: new System.Random(critSeed));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            GridPos center = gm.Player.Position;
            GridPos[] targetPositions =
            {
                center + GridPos.right,
                center + GridPos.right * 2,
                center + GridPos.left,
                center + GridPos.up,
                center + GridPos.down
            };

            for (int i = 0; i < targetPositions.Length; i++)
            {
                Assert.IsTrue(gm.SpawnEnemy(new BasicEnemy(health: 80, rng: new System.Random(10 + i)), targetPositions[i]));
            }

            gm.TriggerCrossExplosion();

            Assert.AreEqual(1, audio.ExplosionCalls.Count);
            Assert.IsTrue(audio.ExplosionCalls[0]);
            Assert.AreEqual(5, view.DamagePopups.Count);

            var popupPositions = new HashSet<GridPos>();
            foreach (var popup in view.DamagePopups)
            {
                Assert.IsTrue(popup.IsCritical);
                Assert.AreEqual(40, popup.Damage);
                popupPositions.Add(popup.Position);
            }

            Assert.AreEqual(5, popupPositions.Count);
            CollectionAssert.AreEquivalent(targetPositions, popupPositions);
            Assert.AreEqual(1, audio.CriticalHitImpactCounts.Count);
            Assert.AreEqual(5, audio.CriticalHitImpactCounts[0]);

            presenter.Dispose();
        }

        [Test]
        public void CriticalExplosion_HittingInvisibleGhost_EmitsZeroPopupsAndZeroCritAudio()
        {
            int critSeed = FindDeterministicCritSeed(wantCritical: true);
            var gm = new GameManager(rng: new System.Random(critSeed));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(21, spawnTestCoins: false, spawnEnemies: false);

            GridPos adjacentPos = gm.Player.Position + GridPos.right;
            var ghost = new GhostEnemy(health: 40, rng: new System.Random(101));
            Assert.IsTrue(gm.SpawnEnemy(ghost, adjacentPos));

            ghost.Tick(3.1f, gm);
            Assert.IsTrue(ghost.IsInvisible);
            Assert.IsTrue(ghost.IsInvulnerable);

            // Keep ghost directly inside the cross arm if it stepped during its tick.
            if (ghost.Position != adjacentPos)
            {
                Assert.IsTrue(gm.Board.TryMoveEntity(ghost, adjacentPos, gm));
            }

            List<GridPos> affectedCells = gm.TriggerCrossExplosion();
            CollectionAssert.Contains(affectedCells, ghost.Position);

            Assert.AreEqual(1, audio.ExplosionCalls.Count);
            Assert.IsTrue(audio.ExplosionCalls[0]);
            Assert.AreEqual(0, view.DamagePopups.Count);
            Assert.AreEqual(0, audio.CriticalHitImpactCounts.Count);
            Assert.IsTrue(ghost.IsAlive);
            Assert.AreEqual(40, ghost.Health);

            presenter.Dispose();
        }

        [Test]
        public void NonCriticalExplosion_HittingThreeEnemies_EmitsNormalPopupsAndZeroCritAudio()
        {
            int normalSeed = FindDeterministicCritSeed(wantCritical: false);
            var gm = new GameManager(rng: new System.Random(normalSeed));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            GridPos center = gm.Player.Position;
            GridPos[] targetPositions =
            {
                center + GridPos.right,
                center + GridPos.left,
                center + GridPos.up
            };

            for (int i = 0; i < targetPositions.Length; i++)
            {
                Assert.IsTrue(gm.SpawnEnemy(new BasicEnemy(health: 50, rng: new System.Random(20 + i)), targetPositions[i]));
            }

            gm.TriggerCrossExplosion();

            Assert.AreEqual(1, audio.ExplosionCalls.Count);
            Assert.IsFalse(audio.ExplosionCalls[0]);
            Assert.AreEqual(3, view.DamagePopups.Count);
            Assert.AreEqual(0, audio.CriticalHitImpactCounts.Count);

            var popupPositions = new List<GridPos>();
            foreach (var popup in view.DamagePopups)
            {
                Assert.IsFalse(popup.IsCritical);
                Assert.AreEqual(20, popup.Damage);
                popupPositions.Add(popup.Position);
            }

            CollectionAssert.AreEquivalent(targetPositions, popupPositions);

            presenter.Dispose();
        }

        [Test]
        public void CoinCollection_AllTiersAndStackedCoin_EmitsExactPositionValueAndAudio()
        {
            var gm = new GameManager(rng: new System.Random(42));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);

            GridPos start = gm.Player.Position;
            GridPos bronzePos = start + new GridPos(1, 0);
            GridPos silverPos = start + new GridPos(2, 0);
            GridPos goldPos = start + new GridPos(3, 0);
            GridPos ticketPos = start + new GridPos(4, 0);
            GridPos stackedPos = start + new GridPos(5, 0);

            gm.Board.SpawnEntity(new Coin((int)CoinType.Bronze, CoinType.Bronze), bronzePos, gm);
            gm.Board.SpawnEntity(new Coin((int)CoinType.Silver, CoinType.Silver), silverPos, gm);
            gm.Board.SpawnEntity(new Coin((int)CoinType.Gold, CoinType.Gold), goldPos, gm);
            gm.Board.SpawnEntity(new Coin((int)CoinType.GoldenTicket, CoinType.GoldenTicket), ticketPos, gm);

            // Stack Gold (50) + Silver (15) = 65 on the same cell.
            gm.Board.SpawnEntity(new Coin((int)CoinType.Gold, CoinType.Gold), stackedPos, gm);
            gm.Board.SpawnEntity(new Coin((int)CoinType.Silver, CoinType.Silver), stackedPos, gm);

            for (int step = 0; step < 5; step++)
            {
                gm.Player.TickCooldowns(GameBalanceConfig.PlayerMoveCooldown);
                Assert.IsTrue(gm.TryMovePlayer(GridPos.right));
            }

            var expectedEffects = new (GridPos Position, int Value)[]
            {
                (bronzePos, 5),
                (silverPos, 15),
                (goldPos, 50),
                (ticketPos, 100),
                (stackedPos, 65)
            };

            Assert.AreEqual(expectedEffects.Length, view.CoinEffects.Count);
            Assert.AreEqual(expectedEffects.Length, audio.CoinCollectedValues.Count);

            for (int i = 0; i < expectedEffects.Length; i++)
            {
                Assert.AreEqual(expectedEffects[i].Position, view.CoinEffects[i].Position);
                Assert.AreEqual(expectedEffects[i].Value, view.CoinEffects[i].Value);
                Assert.AreEqual(expectedEffects[i].Value, audio.CoinCollectedValues[i]);
            }

            Assert.AreEqual(CoinValueTier.Bronze, CoinTierResolver.Resolve(5));
            Assert.AreEqual(CoinValueTier.Silver, CoinTierResolver.Resolve(15));
            Assert.AreEqual(CoinValueTier.Gold, CoinTierResolver.Resolve(50));
            Assert.AreEqual(CoinValueTier.Gold, CoinTierResolver.Resolve(65));
            Assert.AreEqual(CoinValueTier.GoldenTicket, CoinTierResolver.Resolve(100));
            Assert.AreEqual(CoinValueTier.GoldenTicket, CoinTierResolver.Resolve(150));

            presenter.Dispose();
        }

        [Test]
        public void EnemyKilled_AllTenEnemyTypes_ImmolatorDetonation_AndCoinDestroyed_TriggerDistinctAudio()
        {
            var gm = new GameManager(rng: new System.Random(77));
            var view = new SpyGameView();
            var audio = new SpyAudioService();
            var presenter = new GamePresenter(gm, view, audioService: audio);

            gm.StartRound(50, spawnTestCoins: false, spawnEnemies: false);

            EnemyType[] allTypes = (EnemyType[])Enum.GetValues(typeof(EnemyType));
            Assert.AreEqual(10, allTypes.Length);

            for (int i = 0; i < allTypes.Length; i++)
            {
                var pos = new GridPos(1 + i, 2);
                Enemy enemy = gm.SpawnEnemy(allTypes[i], pos, applyVariation: false);
                Assert.IsNotNull(enemy, $"Failed to spawn enemy type {allTypes[i]}");

                gm.Board.SpawnEntity(new Explosion(500, isCritical: false), pos, gm);
                Assert.IsFalse(enemy.IsAlive, $"Enemy type {allTypes[i]} should be dead after lethal explosion");
            }

            foreach (EnemyType type in allTypes)
            {
                CollectionAssert.Contains(audio.EnemyKilledTypes, type);
            }

            // Immolator detonation triggers PlayImmolatorDetonation.
            gm.StartRound(36, spawnTestCoins: false, spawnEnemies: false);
            var immolator = new ImmolatorEnemy(rng: new System.Random(21));
            Assert.IsTrue(gm.SpawnEnemy(immolator, new GridPos(10, 11)));
            immolator.Tick(5.0f, gm);
            Assert.AreEqual(1, audio.ImmolatorDetonationCalls);

            // Greedy eating a coin triggers PlayCoinDestroyed.
            int destroyedBefore = audio.CoinDestroyedCalls;
            gm.StartRound(11, spawnTestCoins: false, spawnEnemies: false);
            gm.Board.SpawnEntity(new Coin(50, CoinType.Gold), new GridPos(4, 5), gm);
            var greedy = new GreedyEnemy(rng: new System.Random(9));
            Assert.IsTrue(gm.SpawnEnemy(greedy, new GridPos(3, 5)));
            greedy.Tick(0.6f, gm);
            Assert.AreEqual(destroyedBefore + 1, audio.CoinDestroyedCalls);

            // Explosion destroying a brittle coin triggers PlayCoinDestroyed again.
            var brittleCoin = new Coin(15, CoinType.Silver) { IsBrittle = true };
            gm.Board.SpawnEntity(brittleCoin, new GridPos(6, 5), gm);
            gm.Board.SpawnEntity(new Explosion(20), new GridPos(6, 5), gm);
            Assert.AreEqual(destroyedBefore + 2, audio.CoinDestroyedCalls);

            presenter.Dispose();
        }

        [Test]
        public void StoreAndTaxPresenters_TriggerPurchaseAndTaxPaidAudioOnlyOnSuccess()
        {
            var store = new StoreManager();
            var tax = new TaxManager();
            var player = new Player(10);
            var storeView = new SpyStoreView();
            var taxView = new SpyTaxView();
            var audio = new SpyAudioService();

            var storePresenter = new StorePresenter(
                storeView,
                store,
                tax,
                player,
                _ => { },
                audioService: audio);

            var taxPresenter = new TaxPresenter(
                taxView,
                tax,
                player,
                audioService: audio);

            storePresenter.ShowForRound(1);

            // Insufficient funds -> 0 PlayStorePurchase calls.
            storeView.ClickBuy(UpgradeType.Radius);
            Assert.AreEqual(0, audio.StorePurchaseCalls);

            // Sufficient funds -> 1 PlayStorePurchase call.
            player.SetBalance(100);
            storeView.ClickBuy(UpgradeType.Radius);
            Assert.AreEqual(1, audio.StorePurchaseCalls);

            // Bankruptcy tax confirmation -> 0 PlayTaxPaid calls.
            player.SetBalance(50);
            taxPresenter.ShowForRound(5);
            Assert.IsFalse(taxView.LastCanAfford);
            taxView.ClickConfirmTax();
            Assert.AreEqual(0, audio.TaxPaidCalls);

            // Affordable tax confirmation -> 1 PlayTaxPaid call.
            player.SetBalance(150);
            taxPresenter.ShowForRound(5);
            Assert.IsTrue(taxView.LastCanAfford);
            taxView.ClickConfirmTax();
            Assert.AreEqual(1, audio.TaxPaidCalls);

            taxPresenter.Dispose();
            storePresenter.Dispose();
        }

        [Test]
        public void TriviaPresenter_TriggersCorrectAndWrongAudio()
        {
            var triviaView = new SpyTriviaView();
            var triviaService = new StubTriviaService(correctIndex: 1);
            var audio = new SpyAudioService();
            int balance = 0;

            var presenter = new TriviaPresenter(
                triviaView,
                triviaService,
                delta =>
                {
                    balance += delta;
                    return balance;
                },
                audioService: audio);

            presenter.ShowPrompt(1, 40);
            triviaView.ClickParticipate();
            triviaView.SelectAnswer(1);

            Assert.AreEqual(1, audio.TriviaResults.Count);
            Assert.IsTrue(audio.TriviaResults[0]);

            triviaView.ClickContinue();

            presenter.ShowPrompt(2, 40);
            triviaView.ClickParticipate();
            triviaView.SelectAnswer(0);

            Assert.AreEqual(2, audio.TriviaResults.Count);
            Assert.IsFalse(audio.TriviaResults[1]);

            presenter.Dispose();
        }

        [Test]
        public void GameOverPresenter_BankruptcyAndVictory_SwitchMusicContextAndPlayOutcomeJingle()
        {
            var gm = new GameManager(rng: new System.Random(30), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var gameView = new SpyGameView();
            var storeView = new SpyStoreView();
            var taxView = new SpyTaxView();
            var gameOverView = new SpyGameOverView();
            var audio = new SpyAudioService();

            var gamePresenter = new GamePresenter(gm, gameView, audioService: audio);
            var gameOverPresenter = new GameOverPresenter(
                gameOverView,
                onRestartRequested: () => gm.StartNewGame(spawnEnemies: true),
                audioService: audio);
            var hubPresenter = new RoundHubPresenter(
                gm,
                gamePresenter,
                storeView,
                taxView,
                gameOverPresenter,
                audioService: audio);

            // Bankruptcy on Round 5 -> MusicContext.GameOver + PlayGameOver(false).
            gm.JumpToRound(5);
            gm.Player.SetBalance(40);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            storeView.ClickNextRound();
            taxView.ClickConfirmTax();

            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsFalse(gameOverView.LastIsVictory);
            Assert.AreEqual(MusicContext.GameOver, audio.LastMusicContext);
            Assert.AreEqual(1, audio.GameOverResults.Count);
            Assert.IsFalse(audio.GameOverResults[0]);

            // Victory on Round 50 -> MusicContext.GameOver + PlayGameOver(true).
            gm.JumpToRound(50);
            gm.Player.SetBalance(11000);
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            storeView.ClickNextRound();
            taxView.ClickConfirmTax();

            Assert.IsTrue(gameOverView.IsVisible);
            Assert.IsTrue(gameOverView.LastIsVictory);
            Assert.AreEqual(MusicContext.GameOver, audio.LastMusicContext);
            Assert.AreEqual(2, audio.GameOverResults.Count);
            Assert.IsTrue(audio.GameOverResults[1]);

            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
        }

        [Test]
        public void RoundHubAndPausePresenters_ManageGameplayMusicContextDuckingAndSliderSync()
        {
            var gm = new GameManager(rng: new System.Random(50), roundEndPolicy: WaitAndSettleRoundEndPolicy.Instance);
            var translation = new LocalTranslationService(initialLanguage: "es");
            var menuView = new SpyMenuView();
            var pauseView = new SpyPauseView();
            var gameView = new SpyGameView();
            var storeView = new SpyStoreView();
            var taxView = new SpyTaxView();
            var gameOverView = new SpyGameOverView();
            var audio = new SpyAudioService();

            MenuPresenter menuPresenter = null;
            menuPresenter = new MenuPresenter(
                menuView,
                translation,
                onNewGameRequested: () => gm.StartNewGame(spawnEnemies: false),
                audioService: audio);

            var gamePresenter = new GamePresenter(gm, gameView, translation, audioService: audio);
            var gameOverPresenter = new GameOverPresenter(
                gameOverView,
                onRestartRequested: () => gm.StartNewGame(spawnEnemies: false),
                onMainMenuRequested: () => menuPresenter.Show(),
                translationService: translation,
                audioService: audio);

            var hubPresenter = new RoundHubPresenter(
                gm,
                gamePresenter,
                storeView,
                taxView,
                gameOverPresenter,
                translationService: translation,
                audioService: audio);

            var pausePresenter = new PausePresenter(
                gm,
                pauseView,
                onRestartRequested: () => gm.StartNewGame(spawnEnemies: false),
                onMainMenuRequested: () => menuPresenter.Show(),
                translationService: translation,
                audioService: audio);

            // Menu syncs initial volumes and sets Menu context un-ducked.
            menuPresenter.Show();
            Assert.AreEqual(MusicContext.Menu, audio.LastMusicContext);
            Assert.IsFalse(audio.LastDucked);
            Assert.AreEqual(0.65f, menuView.LastMusicVolume, 0.0001f);
            Assert.AreEqual(0.85f, menuView.LastSfxVolume, 0.0001f);

            // Changing sliders in MenuPresenter updates IAudioService.
            menuView.ChangeMusicVolume(0.42f);
            menuView.ChangeSfxVolume(0.73f);
            Assert.AreEqual(0.42f, audio.MusicVolume, 0.0001f);
            Assert.AreEqual(0.73f, audio.SfxVolume, 0.0001f);

            // Starting round -> MusicContext.Gameplay + un-ducked.
            menuView.ClickNewGame();
            Assert.AreEqual(MusicContext.Gameplay, audio.LastMusicContext);
            Assert.IsFalse(audio.LastDucked);

            // Opening Pause syncs sliders from IAudioService and ducks music.
            pausePresenter.Pause();
            Assert.IsTrue(audio.LastDucked);
            Assert.AreEqual(0.42f, pauseView.LastMusicVolume, 0.0001f);
            Assert.AreEqual(0.73f, pauseView.LastSfxVolume, 0.0001f);

            // Changing sliders in PausePresenter updates IAudioService.
            pauseView.ChangeMusicVolume(0.25f);
            pauseView.ChangeSfxVolume(0.91f);
            Assert.AreEqual(0.25f, audio.MusicVolume, 0.0001f);
            Assert.AreEqual(0.91f, audio.SfxVolume, 0.0001f);

            // Resuming un-ducks music.
            pausePresenter.Resume();
            Assert.IsFalse(audio.LastDucked);

            // Ending round ducks music for between-round modals.
            gm.Tick(GameBalanceConfig.BaseRoundDuration);
            Assert.IsTrue(audio.LastDucked);

            // Re-opening Menu reflects the slider changes made in Pause.
            menuPresenter.Show();
            Assert.AreEqual(0.25f, menuView.LastMusicVolume, 0.0001f);
            Assert.AreEqual(0.91f, menuView.LastSfxVolume, 0.0001f);

            pausePresenter.Dispose();
            hubPresenter.Dispose();
            gameOverPresenter.Dispose();
            gamePresenter.Dispose();
            menuPresenter.Dispose();
        }

        [Test]
        public void Localization_HudCritAndAudioSliderKeys_PresentInSpanishAndEnglish()
        {
            string rawJson = LoadResourceDataJson("i18n_fallback.json");
            var translation = new LocalTranslationService(rawJson);

            Assert.AreEqual("es", translation.CurrentLanguage);
            Assert.IsTrue(translation.HasKey("hud.crit"));
            Assert.IsTrue(translation.HasKey("audio.music_volume"));
            Assert.IsTrue(translation.HasKey("audio.sfx_volume"));

            Assert.AreEqual("¡CRÍTICO!", translation.GetText("hud.crit"));
            Assert.AreEqual("MÚSICA", translation.GetText("audio.music_volume"));
            Assert.AreEqual("EFECTOS", translation.GetText("audio.sfx_volume"));

            translation.SetLanguageAsync("en").GetAwaiter().GetResult();

            Assert.AreEqual("en", translation.CurrentLanguage);
            Assert.AreEqual("CRIT!", translation.GetText("hud.crit"));
            Assert.AreEqual("MUSIC", translation.GetText("audio.music_volume"));
            Assert.AreEqual("SFX", translation.GetText("audio.sfx_volume"));
        }

        [Test]
        public void WorldPopupMath_CritAnglesSignConventionBurstAlternationAndEdgeBias()
        {
            const int boardWidth = 20;
            var centerPos = new GridPos(10, 10);

            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new System.Random(seed);
                PopupLaunchSpec spec = WorldPopupMath.ComputeCriticalLaunch(
                    centerPos,
                    boardWidth,
                    burstIndex: seed % 5,
                    previousSign: (seed % 2 == 0) ? 1 : -1,
                    signRandom: (float)rng.NextDouble(),
                    angleRandom: (float)rng.NextDouble(),
                    jitterRandom: (float)rng.NextDouble());

                Assert.IsTrue(spec.DirectionSign == 1 || spec.DirectionSign == -1);
                Assert.GreaterOrEqual(spec.TiltMagnitudeDeg, 28f);
                Assert.LessOrEqual(spec.TiltMagnitudeDeg, 43f);
                Assert.AreEqual(-spec.DirectionSign * spec.TiltMagnitudeDeg, spec.UnityZRotationDeg, 0.0001f);
            }

            // Simultaneous hits in center alternate signs cleanly across burst indices 0..4.
            int previousSign = 0;
            int[] observedSigns = new int[5];
            for (int burstIndex = 0; burstIndex < observedSigns.Length; burstIndex++)
            {
                PopupLaunchSpec spec = WorldPopupMath.ComputeCriticalLaunch(
                    centerPos,
                    boardWidth,
                    burstIndex,
                    previousSign,
                    signRandom: 0.8f,
                    angleRandom: 0.5f,
                    jitterRandom: 0.5f);

                observedSigns[burstIndex] = spec.DirectionSign;
                if (burstIndex > 0)
                {
                    Assert.AreEqual(-observedSigns[burstIndex - 1], observedSigns[burstIndex]);
                }

                previousSign = spec.DirectionSign;
            }

            // Left edge (x <= 1) always biases right (+1), regardless of previousSign or random.
            Assert.AreEqual(1, WorldPopupMath.ResolveLaunchSign(0, boardWidth, burstIndex: 1, previousSign: 1, unitRandom: 0f));
            Assert.AreEqual(1, WorldPopupMath.ResolveLaunchSign(1, boardWidth, burstIndex: 2, previousSign: 1, unitRandom: 0f));

            // Right edge (x >= boardWidth - 2) always biases left (-1), regardless of previousSign or random.
            Assert.AreEqual(-1, WorldPopupMath.ResolveLaunchSign(boardWidth - 2, boardWidth, burstIndex: 1, previousSign: -1, unitRandom: 0.99f));
            Assert.AreEqual(-1, WorldPopupMath.ResolveLaunchSign(boardWidth - 1, boardWidth, burstIndex: 2, previousSign: -1, unitRandom: 0.99f));
        }

        [Test]
        public void WorldPopupMath_CoinTiersShakeCapsAndRectClamping()
        {
            const int boardWidth = 20;
            var pos = new GridPos(10, 10);

            var tierBounds = new (CoinValueTier Tier, float MinDeg, float MaxDeg)[]
            {
                (CoinValueTier.Bronze, 18f, 28f),
                (CoinValueTier.Silver, 24f, 34f),
                (CoinValueTier.Gold, 28f, 40f),
                (CoinValueTier.GoldenTicket, 30f, 42f)
            };

            float prevArc = 0f;
            float prevLift = 0f;
            float prevDuration = 0f;

            foreach (var entry in tierBounds)
            {
                PopupLaunchSpec minSpec = WorldPopupMath.ComputeCoinLaunch(pos, boardWidth, entry.Tier, 0, 0, 0.9f, 0f);
                PopupLaunchSpec maxSpec = WorldPopupMath.ComputeCoinLaunch(pos, boardWidth, entry.Tier, 0, 0, 0.1f, 1f);

                Assert.AreEqual(entry.MinDeg, minSpec.TiltMagnitudeDeg, 0.001f);
                Assert.AreEqual(entry.MaxDeg, maxSpec.TiltMagnitudeDeg, 0.001f);
                Assert.AreEqual(-minSpec.DirectionSign * minSpec.TiltMagnitudeDeg, minSpec.UnityZRotationDeg, 0.0001f);
                Assert.AreEqual(-maxSpec.DirectionSign * maxSpec.TiltMagnitudeDeg, maxSpec.UnityZRotationDeg, 0.0001f);

                Assert.Greater(minSpec.HorizontalArc, prevArc);
                Assert.Greater(minSpec.PeakLift, prevLift);
                Assert.Greater(minSpec.Duration, prevDuration);

                prevArc = minSpec.HorizontalArc;
                prevLift = minSpec.PeakLift;
                prevDuration = minSpec.Duration;
            }

            // Screen-shake caps across 0..10 hits.
            Assert.AreEqual(0f, WorldPopupMath.ComputeCritShakeIntensity(0), 0.0001f);
            Assert.AreEqual(0f, WorldPopupMath.ComputeCritShakeDuration(0), 0.0001f);

            float prevIntensity = 0f;
            float prevShakeDuration = 0f;
            for (int hits = 1; hits <= 10; hits++)
            {
                float intensity = WorldPopupMath.ComputeCritShakeIntensity(hits);
                float duration = WorldPopupMath.ComputeCritShakeDuration(hits);

                Assert.Greater(intensity, 0f);
                Assert.LessOrEqual(intensity, 0.32f + 0.0001f);
                Assert.GreaterOrEqual(intensity, prevIntensity);

                Assert.Greater(duration, 0f);
                Assert.LessOrEqual(duration, 0.20f + 0.0001f);
                Assert.GreaterOrEqual(duration, prevShakeDuration);

                prevIntensity = intensity;
                prevShakeDuration = duration;
            }

            Assert.AreEqual(0.32f, WorldPopupMath.ComputeCritShakeIntensity(10), 0.0001f);
            Assert.AreEqual(0.20f, WorldPopupMath.ComputeCritShakeDuration(10), 0.0001f);

            // Rect clamping on a standard canvas rect and on a tiny rect smaller than 2 * padding.
            var standardRect = new Rect(-400f, -300f, 800f, 600f);
            Vector2 clampedHigh = WorldPopupMath.ClampToRect(new Vector2(999f, 999f), standardRect, 110f, 56f);
            Assert.AreEqual(290f, clampedHigh.x, 0.001f);
            Assert.AreEqual(244f, clampedHigh.y, 0.001f);

            Vector2 clampedLow = WorldPopupMath.ClampToRect(new Vector2(-999f, -999f), standardRect, 110f, 56f);
            Assert.AreEqual(-290f, clampedLow.x, 0.001f);
            Assert.AreEqual(-244f, clampedLow.y, 0.001f);

            var tinyRect = new Rect(10f, 20f, 80f, 40f);
            Vector2 clampedTiny = WorldPopupMath.ClampToRect(new Vector2(500f, -500f), tinyRect, 110f, 56f);
            Assert.AreEqual(tinyRect.center.x, clampedTiny.x, 0.001f);
            Assert.AreEqual(tinyRect.center.y, clampedTiny.y, 0.001f);
            Assert.GreaterOrEqual(clampedTiny.x, tinyRect.xMin);
            Assert.LessOrEqual(clampedTiny.x, tinyRect.xMax);
            Assert.GreaterOrEqual(clampedTiny.y, tinyRect.yMin);
            Assert.LessOrEqual(clampedTiny.y, tinyRect.yMax);

            // Sanity check ballistic arc & elastic crit scale endpoints.
            PopupLaunchSpec critSpec = WorldPopupMath.ComputeCriticalLaunch(pos, boardWidth, 0, 0, 0.9f, 0.5f, 0.5f);
            Vector2 arcMid = WorldPopupMath.EvaluateArcOffset(critSpec, 0.5f);
            Assert.Greater(arcMid.x, critSpec.InitialOffsetX);
            Assert.Greater(arcMid.y, critSpec.InitialOffsetY);

            Vector3 punchScale = WorldPopupMath.EvaluateCritScale(0.09f * critSpec.Duration, critSpec.Duration);
            Assert.Greater(punchScale.x, 1.5f);
            Assert.Greater(punchScale.y, 1.4f);
        }

        [Test]
        public void AudioSelectionMath_ShuffleBagComboTrackerAndCritBurstCalculator()
        {
            // ShuffleBagSelector: 1000 draws from 4 tracks -> zero consecutive repeats & full-cycle coverage.
            var bag = new ShuffleBagSelector(4, new System.Random(1234));
            int previous = -1;
            var cycleSeen = new HashSet<int>();

            for (int i = 0; i < 1000; i++)
            {
                int index = bag.NextIndex();
                Assert.GreaterOrEqual(index, 0);
                Assert.Less(index, 4);
                Assert.AreNotEqual(previous, index, $"Consecutive repeat at draw {i}");

                cycleSeen.Add(index);
                if ((i + 1) % 4 == 0)
                {
                    Assert.AreEqual(4, cycleSeen.Count, $"Cycle ending at draw {i} missed an index");
                    cycleSeen.Clear();
                }

                previous = index;
            }

            Assert.AreEqual(-1, new ShuffleBagSelector(0, new System.Random(1)).NextIndex());
            Assert.AreEqual(0, new ShuffleBagSelector(1, new System.Random(1)).NextIndex());

            // CoinComboTracker: escalates up to 1.28f within 0.90s and resets after > 0.90s.
            var tracker = new CoinComboTracker();
            float time = 1.0f;
            float firstPitch = tracker.AdvanceComboPitch(time);
            Assert.AreEqual(1.0f, firstPitch, 0.0001f);

            float lastPitch = firstPitch;
            for (int i = 1; i <= 10; i++)
            {
                time += 0.20f;
                float pitch = tracker.AdvanceComboPitch(time);
                Assert.GreaterOrEqual(pitch, lastPitch);
                Assert.LessOrEqual(pitch, 1.28f + 0.0001f);
                lastPitch = pitch;
            }

            Assert.AreEqual(1.28f, lastPitch, 0.0001f);

            // Advancing past the 0.90s window resets combo back to 1.0f.
            time += 0.95f;
            Assert.AreEqual(1.0f, tracker.AdvanceComboPitch(time), 0.0001f);
            Assert.AreEqual(0, tracker.ComboCount);

            // CritAudioBurstCalculator: caps chimes at 3 and scales pitch/volume smoothly.
            Assert.AreEqual(1, CritAudioBurstCalculator.ComputeStaggeredChimeCount(1));
            Assert.AreEqual(2, CritAudioBurstCalculator.ComputeStaggeredChimeCount(2));
            Assert.AreEqual(3, CritAudioBurstCalculator.ComputeStaggeredChimeCount(3));
            Assert.AreEqual(3, CritAudioBurstCalculator.ComputeStaggeredChimeCount(5));
            Assert.AreEqual(3, CritAudioBurstCalculator.ComputeStaggeredChimeCount(10));

            float prevPitch = 0f;
            float prevVolume = 0f;
            for (int hits = 1; hits <= 10; hits++)
            {
                float pitch = CritAudioBurstCalculator.ComputeCritPitch(hits);
                float volume = CritAudioBurstCalculator.ComputeCritVolumeScale(hits);

                Assert.GreaterOrEqual(pitch, prevPitch);
                Assert.LessOrEqual(pitch, 1.24f + 0.0001f);

                Assert.GreaterOrEqual(volume, prevVolume);
                Assert.LessOrEqual(volume, 1.20f + 0.0001f);

                prevPitch = pitch;
                prevVolume = volume;
            }

            Assert.AreEqual(1.0f, CritAudioBurstCalculator.ComputeCritPitch(1), 0.0001f);
            Assert.AreEqual(1.24f, CritAudioBurstCalculator.ComputeCritPitch(10), 0.0001f);
            Assert.AreEqual(0.95f, CritAudioBurstCalculator.ComputeCritVolumeScale(1), 0.0001f);
            Assert.AreEqual(1.20f, CritAudioBurstCalculator.ComputeCritVolumeScale(10), 0.0001f);
        }

        [Test]
        public void PlayerPrefsAudioPreferencesStorage_PersistsClampedVolumesIndependentlyFromRunSave()
        {
            bool hasPrevMusic = false;
            bool hasPrevSfx = false;
            float prevMusic = 0f;
            float prevSfx = 0f;
            bool playerPrefsAvailable = TrySnapshotAndClearAudioPrefs(
                out hasPrevMusic,
                out prevMusic,
                out hasPrevSfx,
                out prevSfx);

            try
            {
                var audioStorage = new PlayerPrefsAudioPreferencesStorage();
                var runStorage = new LocalStorage();

                // Unset defaults: 0.65f music, 0.85f SFX.
                Assert.AreEqual(0.65f, audioStorage.LoadMusicVolume(), 0.0001f);
                Assert.AreEqual(0.85f, audioStorage.LoadSfxVolume(), 0.0001f);

                // Saving and reloading custom volumes persists cleanly.
                audioStorage.SaveMusicVolume(0.35f);
                audioStorage.SaveSfxVolume(0.70f);
                Assert.AreEqual(0.35f, audioStorage.LoadMusicVolume(), 0.0001f);
                Assert.AreEqual(0.70f, audioStorage.LoadSfxVolume(), 0.0001f);

                // Strict [0f, 1f] and NaN clamping.
                audioStorage.SaveMusicVolume(-0.5f);
                audioStorage.SaveSfxVolume(2.5f);
                Assert.AreEqual(0f, audioStorage.LoadMusicVolume(), 0.0001f);
                Assert.AreEqual(1f, audioStorage.LoadSfxVolume(), 0.0001f);

                audioStorage.SaveMusicVolume(float.NaN);
                audioStorage.SaveSfxVolume(float.NaN);
                Assert.AreEqual(0f, audioStorage.LoadMusicVolume(), 0.0001f);
                Assert.AreEqual(0f, audioStorage.LoadSfxVolume(), 0.0001f);

                // Run save clearing must NOT erase or alter stored audio volumes.
                audioStorage.SaveMusicVolume(0.42f);
                audioStorage.SaveSfxVolume(0.78f);

                runStorage.Save(new SaveData
                {
                    CurrentRound = 4,
                    Balance = 120,
                    NextTaxAmount = 100,
                    LanguageCode = "es"
                });
                Assert.IsTrue(runStorage.HasSave());

                runStorage.ClearSave();
                Assert.IsFalse(runStorage.HasSave());
                Assert.AreEqual(0.42f, audioStorage.LoadMusicVolume(), 0.0001f);
                Assert.AreEqual(0.78f, audioStorage.LoadSfxVolume(), 0.0001f);
            }
            finally
            {
                if (playerPrefsAvailable)
                {
                    RestoreAudioPrefs(hasPrevMusic, prevMusic, hasPrevSfx, prevSfx);
                }
            }
        }

        private static bool TrySnapshotAndClearAudioPrefs(
            out bool hadMusic,
            out float prevMusic,
            out bool hadSfx,
            out float prevSfx)
        {
            hadMusic = false;
            prevMusic = 0f;
            hadSfx = false;
            prevSfx = 0f;

            try
            {
                hadMusic = PlayerPrefs.HasKey(PlayerPrefsAudioPreferencesStorage.MusicVolumeKey);
                if (hadMusic)
                {
                    prevMusic = PlayerPrefs.GetFloat(PlayerPrefsAudioPreferencesStorage.MusicVolumeKey);
                    PlayerPrefs.DeleteKey(PlayerPrefsAudioPreferencesStorage.MusicVolumeKey);
                }

                hadSfx = PlayerPrefs.HasKey(PlayerPrefsAudioPreferencesStorage.SfxVolumeKey);
                if (hadSfx)
                {
                    prevSfx = PlayerPrefs.GetFloat(PlayerPrefsAudioPreferencesStorage.SfxVolumeKey);
                    PlayerPrefs.DeleteKey(PlayerPrefsAudioPreferencesStorage.SfxVolumeKey);
                }

                PlayerPrefs.Save();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RestoreAudioPrefs(bool hadMusic, float prevMusic, bool hadSfx, float prevSfx)
        {
            try
            {
                if (hadMusic)
                {
                    PlayerPrefs.SetFloat(PlayerPrefsAudioPreferencesStorage.MusicVolumeKey, prevMusic);
                }
                else
                {
                    PlayerPrefs.DeleteKey(PlayerPrefsAudioPreferencesStorage.MusicVolumeKey);
                }

                if (hadSfx)
                {
                    PlayerPrefs.SetFloat(PlayerPrefsAudioPreferencesStorage.SfxVolumeKey, prevSfx);
                }
                else
                {
                    PlayerPrefs.DeleteKey(PlayerPrefsAudioPreferencesStorage.SfxVolumeKey);
                }

                PlayerPrefs.Save();
            }
            catch (Exception)
            {
                // Ignore cleanup failure in headless environments.
            }
        }

        private static int FindDeterministicCritSeed(bool wantCritical)
        {
            for (int seed = 0; seed < 2000; seed++)
            {
                double roll = new System.Random(seed).NextDouble();
                bool isCrit = roll < GameBalanceConfig.BaseCritChance;
                if (isCrit == wantCritical)
                {
                    return seed;
                }
            }

            Assert.Fail($"Unable to locate deterministic seed for wantCritical={wantCritical}");
            return 0;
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
