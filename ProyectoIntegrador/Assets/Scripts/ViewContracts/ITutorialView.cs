using System;
using System.Collections.Generic;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the factory controls tutorial & enemy encyclopedia modal.
    /// </summary>
    public interface ITutorialView
    {
        void Show(bool showDontShowAgainOption, bool dontShowAgainChecked, bool isNewGameIntro);
        void Hide();
        void RenderEnemies(IReadOnlyList<TutorialEnemyEntryDto> enemies);
        void UpdateTexts(Func<string, string> translate);

        event Action<bool> OnDontShowAgainChanged;
        event Action OnCloseClicked;
    }
}
