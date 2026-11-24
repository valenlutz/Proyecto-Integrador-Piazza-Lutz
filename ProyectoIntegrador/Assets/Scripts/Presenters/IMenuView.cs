using System;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// View contract for the main menu screen (New Game, Continue, and Language switcher).
    /// </summary>
    public interface IMenuView
    {
        void Show();
        void Hide();
        void SetContinueEnabled(bool enabled);
        void SetLanguageLoading(bool isLoading);
        void UpdateTexts(Func<string, string> translate, string currentLanguage);

        event Action OnNewGameClicked;
        event Action OnContinueClicked;
        event Action<string> OnLanguageChanged;
    }
}
