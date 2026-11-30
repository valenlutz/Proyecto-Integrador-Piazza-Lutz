using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using NUnit.Framework;

namespace IncrementalExplosions.Tests.EditMode
{
    public class RoundPresentersTests
    {
        private sealed class StubTriviaView : ITriviaView
        {
            public int ResultCalls { get; private set; }
            public int ShowCalls { get; private set; }
            public int HideCalls { get; private set; }

            public event Action OnParticipateClicked;
            public event Action OnAbstainClicked;
            public event Action<int> OnAnswerSelected;
            public event Action OnContinueClicked;

            public void Show() => ShowCalls++;
            public void Hide() => HideCalls++;
            public void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty) { }
            public void ShowLoading() { }
            public void ShowQuestion(TriviaQuestion question, int roundEarnings) { }
            public void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback) => ResultCalls++;
            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickParticipate() => OnParticipateClicked?.Invoke();
            public void ClickAbstain() => OnAbstainClicked?.Invoke();
            public void SelectAnswer(int index) => OnAnswerSelected?.Invoke(index);
            public void ClickContinue() => OnContinueClicked?.Invoke();
        }

        private sealed class StubTriviaService : ITriviaService
        {
            private readonly TriviaQuestion _question;

            public bool HandlesTranslation => false;

            public StubTriviaService(TriviaQuestion question)
            {
                _question = question;
            }

            public Task<TriviaQuestion> GetQuestionAsync(int difficulty, string languageCode, CancellationToken ct = default)
            {
                return Task.FromResult(_question);
            }
        }

        private sealed class StubTaxView : ITaxView
        {
            public event Action OnConfirmTaxClicked;

            public void Show() { }
            public void Hide() { }
            public void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round) { }
            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickConfirm() => OnConfirmTaxClicked?.Invoke();
        }

        [Test]
        public void TriviaPresenter_DoubleAnswerSelection_SettlesEarningsOnlyOnce()
        {
            var view = new StubTriviaView();
            var question = new TriviaQuestion
            {
                Question = "2+2?",
                Options = new[] { "3", "4", "5", "6" },
                CorrectIndex = 1,
                Difficulty = 1,
                IsFromFallback = true
            };
            var service = new StubTriviaService(question);
            int balance = 100;
            int settleCalls = 0;

            var presenter = new TriviaPresenter(
                view,
                service,
                delta =>
                {
                    settleCalls++;
                    balance += delta;
                    return balance;
                });

            presenter.ShowPrompt(1, 40);
            view.ClickParticipate();
            view.SelectAnswer(1);
            view.SelectAnswer(1);

            Assert.AreEqual(1, settleCalls);
            Assert.AreEqual(1, view.ResultCalls);
            Assert.AreEqual(180, balance);
            Assert.AreEqual(TriviaPhase.Result, presenter.Phase);

            presenter.Dispose();
        }

        [Test]
        public void TriviaPresenter_AbstainAfterAnswer_DoesNotSettleTwice()
        {
            var view = new StubTriviaView();
            var question = new TriviaQuestion
            {
                Question = "2+2?",
                Options = new[] { "3", "4", "5", "6" },
                CorrectIndex = 1,
                Difficulty = 1,
                IsFromFallback = true
            };
            var service = new StubTriviaService(question);
            int balance = 0;
            int settleCalls = 0;
            int completedCalls = 0;

            var presenter = new TriviaPresenter(
                view,
                service,
                delta =>
                {
                    settleCalls++;
                    balance += delta;
                    return balance;
                });
            presenter.OnCompleted += () => completedCalls++;

            presenter.ShowPrompt(1, 20);
            view.ClickParticipate();
            view.SelectAnswer(1);
            view.ClickAbstain();

            Assert.AreEqual(1, settleCalls);
            Assert.AreEqual(40, balance);
            Assert.AreEqual(0, completedCalls);

            view.ClickContinue();
            Assert.AreEqual(1, completedCalls);
            Assert.AreEqual(TriviaPhase.Idle, presenter.Phase);

            presenter.Dispose();
        }

        [Test]
        public void TaxPresenter_DoubleConfirmClick_ChargesTaxOnlyOnce()
        {
            var view = new StubTaxView();
            var tax = new TaxManager();
            var player = new Player(300);
            int resolvedCalls = 0;
            bool lastPaid = false;

            var presenter = new TaxPresenter(view, tax, player);
            presenter.OnTaxResolved += paid =>
            {
                resolvedCalls++;
                lastPaid = paid;
            };

            presenter.ShowForRound(5);
            view.ClickConfirm();
            view.ClickConfirm();

            Assert.AreEqual(1, resolvedCalls);
            Assert.IsTrue(lastPaid);
            Assert.AreEqual(200, player.Balance);

            presenter.Dispose();
        }

        private sealed class StubStoreView : IStoreView
        {
            public event Action<UpgradeType> OnBuyUpgradeClicked { add { } remove { } }
            public event Action OnNextRoundClicked { add { } remove { } }

            public void Show() { }
            public void Hide() { }
            public void RenderStore(int balance, IReadOnlyList<StoreItemDto> items, int nextTaxAmount, int roundsUntilTax, int currentRound) { }
            public void UpdateTexts(Func<string, string> translate) { }
        }

        [Test]
        public void RoundHubPresenter_MismatchedRoundEndPolicy_ThrowsInvalidOperationException()
        {
            var gm = new GameManager(roundEndPolicy: AutoAdvanceRoundEndPolicy.Instance);
            var storePresenter = new StorePresenter(new StubStoreView(), gm.Store, gm.Tax, gm.Player, _ => { });
            var taxPresenter = new TaxPresenter(new StubTaxView(), gm.Tax, gm.Player);

            Assert.Throws<InvalidOperationException>(() => new RoundHubPresenter(
                gm,
                storePresenter,
                taxPresenter,
                triviaPresenter: null,
                showGame: () => { },
                hideGame: () => { },
                refreshGame: () => { },
                showGameOver: (_, __, ___) => { },
                hideGameOver: () => { },
                ownsChildPresenters: true));

            taxPresenter.Dispose();
            storePresenter.Dispose();
        }
    }
}
