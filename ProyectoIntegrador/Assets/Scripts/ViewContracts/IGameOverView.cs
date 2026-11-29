using System;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the end-of-run outcome modal (Victory at round 50 or Bankruptcy).
    /// </summary>
    public interface IGameOverView
    {
        void Show();
        void Hide();
        void RenderOutcome(bool isVictory, int finalRound, int finalBalance);
        void UpdateTexts(Func<string, string> translate);

        event Action OnRestartClicked;
        event Action OnMainMenuClicked;
    }
}
