using System;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// View contract for the in-round pause modal (Resume, Restart, Main Menu).
    /// </summary>
    public interface IPauseView
    {
        void Show();
        void Hide();
        void UpdateTexts(Func<string, string> translate);

        event Action OnResumeClicked;
        event Action OnRestartClicked;
        event Action OnMainMenuClicked;
    }
}
