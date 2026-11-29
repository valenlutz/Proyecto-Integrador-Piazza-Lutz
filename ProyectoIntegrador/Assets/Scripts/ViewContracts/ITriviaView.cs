using System;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the between-rounds trivia challenge modal.
    /// </summary>
    public interface ITriviaView
    {
        void Show();
        void Hide();
        void ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty);
        void ShowLoading();
        void ShowQuestion(TriviaQuestion question, int roundEarnings);
        void ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback);
        void UpdateTexts(Func<string, string> translate);

        event Action OnParticipateClicked;
        event Action OnAbstainClicked;
        event Action<int> OnAnswerSelected;
        event Action OnContinueClicked;
    }
}
