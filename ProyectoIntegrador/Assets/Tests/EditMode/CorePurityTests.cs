using System;
using System.Collections.Generic;
using System.Reflection;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using NUnit.Framework;

namespace IncrementalExplosions.Tests.EditMode
{
    [TestFixture]
    public class CorePurityTests
    {
        private sealed class CountingGameView : IGameView
        {
            public int RenderBoardCalls { get; private set; }

            public event Action OnPauseClicked { add { } remove { } }

            public void Show() { }
            public void Hide() { }
            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player) => RenderBoardCalls++;
            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt) { }
            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical) { }
            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells) { }
            public void ShowCoinCollectedEffect(GridPos position, int value) { }
            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }
        }

        [Test]
        public void CoreAssembly_HasZeroUnityEngineOrEditorReferences()
        {
            Assembly coreAssembly = typeof(GameManager).Assembly;
            AssemblyName[] references = coreAssembly.GetReferencedAssemblies();

            foreach (AssemblyName reference in references)
            {
                Assert.IsFalse(
                    reference.Name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase),
                    $"Core assembly must not reference {reference.Name}");
                Assert.IsFalse(
                    reference.Name.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase),
                    $"Core assembly must not reference {reference.Name}");
            }
        }

        [Test]
        public void PureAssemblies_EnforceLayeredDependenciesAndZeroUnityReferences()
        {
            Assembly coreAssembly = typeof(GameManager).Assembly;
            Assembly viewContractsAssembly = typeof(IGameView).Assembly;
            Assembly presentersAssembly = typeof(GamePresenter).Assembly;

            Assert.AreNotEqual(coreAssembly, viewContractsAssembly);
            Assert.AreNotEqual(coreAssembly, presentersAssembly);
            Assert.AreNotEqual(viewContractsAssembly, presentersAssembly);

            AssertDoesNotReference(
                coreAssembly,
                "UnityEngine",
                "UnityEditor",
                "IncrementalExplosions.ViewContracts",
                "IncrementalExplosions.Presenters",
                "IncrementalExplosions.Infrastructure",
                "IncrementalExplosions.Views");

            AssertDoesNotReference(
                viewContractsAssembly,
                "UnityEngine",
                "UnityEditor",
                "IncrementalExplosions.Presenters",
                "IncrementalExplosions.Infrastructure",
                "IncrementalExplosions.Views");

            AssertDoesNotReference(
                presentersAssembly,
                "UnityEngine",
                "UnityEditor",
                "IncrementalExplosions.Infrastructure",
                "IncrementalExplosions.Views");
        }

        private static void AssertDoesNotReference(Assembly assembly, params string[] forbiddenPrefixes)
        {
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                for (int i = 0; i < forbiddenPrefixes.Length; i++)
                {
                    Assert.IsFalse(
                        reference.Name.StartsWith(forbiddenPrefixes[i], StringComparison.OrdinalIgnoreCase),
                        $"{assembly.GetName().Name} must not reference {reference.Name}");
                }
            }
        }

        [Test]
        public void GameSettings_PureCSharpConfig_MatchesDefaultsAndConfigure()
        {
            IGameConfig settings = new GameSettings();
            Assert.AreEqual(string.Empty, settings.GeminiProxyUrl);
            Assert.AreEqual(GameSettings.DefaultTriviaTimeoutSeconds, settings.TriviaTimeoutSeconds, 0.001f);
            Assert.AreEqual(GameSettings.DefaultTranslationTimeoutSeconds, settings.TranslationTimeoutSeconds, 0.001f);
            Assert.AreEqual(GameSettings.DefaultMyMemoryBaseUrl, settings.TranslationApiBaseUrl);
            Assert.IsFalse(settings.SimulateOffline);

            var mutable = (GameSettings)settings;
            mutable.Configure(
                proxyUrl: "https://wonka-proxy.example.workers.dev",
                triviaTimeout: 7f,
                theme: "Wonka",
                translationBaseUrl: "https://custom.mymemory.test/get",
                translationTimeout: 4f,
                offline: true);

            Assert.AreEqual("https://wonka-proxy.example.workers.dev", settings.GeminiProxyUrl);
            Assert.AreEqual(7f, settings.TriviaTimeoutSeconds, 0.001f);
            Assert.AreEqual("Wonka", settings.TriviaTheme);
            Assert.AreEqual("https://custom.mymemory.test/get", settings.TranslationApiBaseUrl);
            Assert.AreEqual(4f, settings.TranslationTimeoutSeconds, 0.001f);
            Assert.IsTrue(settings.SimulateOffline);
        }

        [Test]
        public void ExecutePresenter_And_InputPresenter_RenderBoardOncePerTickOrMove()
        {
            var gm = new GameManager();
            var view = new CountingGameView();
            var gamePresenter = new GamePresenter(gm, view);
            var executePresenter = new ExecutePresenter(gm);
            var inputPresenter = new InputPresenter(gm);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            int afterStart = view.RenderBoardCalls;

            inputPresenter.OnMoveInput(GridPos.right);
            Assert.AreEqual(afterStart + 1, view.RenderBoardCalls);

            executePresenter.Tick(0.1f);
            Assert.AreEqual(afterStart + 2, view.RenderBoardCalls);

            gamePresenter.Dispose();
        }

        [Test]
        public void Player_DomainMethods_EnforceInvariants()
        {
            var player = new Player(100);
            Assert.IsFalse(player.TryDebit(150));
            Assert.AreEqual(100, player.Balance);

            Assert.IsTrue(player.TryDebit(40));
            Assert.AreEqual(60, player.Balance);

            player.SetDirection(GridPos.left);
            player.SetDirection(GridPos.zero);
            Assert.AreEqual(GridPos.left, player.Direction);

            player.ApplyCombatStats(new PlayerCombatStats(
                roundDuration: 20f,
                explosionRadius: -2,
                explosionDamage: 0,
                explosionCooldown: 0.01f,
                luckLevel: -5));

            Assert.AreEqual(1, player.ExplosionRadius);
            Assert.AreEqual(1, player.ExplosionDamage);
            Assert.AreEqual(GameBalanceConfig.MinExplosionCooldown, player.ExplosionCooldown, 0.0001f);
            Assert.AreEqual(0, player.LuckLevel);
        }
    }
}
