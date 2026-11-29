using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for rendering the 20x20 factory board, HUD, and gameplay feedback.
    /// </summary>
    public interface IGameView
    {
        void Show();
        void Hide();
        void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player);
        void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt);
        void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical);
        void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells);
        void ShowCoinCollectedEffect(GridPos position, int value);
        void ShowDamagePopup(GridPos position, int damage, bool isCritical);
        void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds);
        void UpdateTexts(Func<string, string> translate);

        event Action OnPauseClicked;
    }
}
