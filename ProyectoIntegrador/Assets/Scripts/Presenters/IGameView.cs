using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Presenters
{
    /// <summary>
    /// View contract for rendering the 20x20 factory board, HUD, and gameplay feedback.
    /// </summary>
    public interface IGameView
    {
        void Show();
        void Hide();
        void RenderBoard(Board board, Player player);
        void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt);
        void ShowExplosionEffect(IReadOnlyList<Vector2Int> cells, bool isCritical);
        void ShowImmolatorDetonationEffect(IReadOnlyList<Vector2Int> cells);
        void ShowCoinCollectedEffect(Vector2Int position, int value);
        void ShowDamagePopup(Vector2Int position, int damage);
        void UpdateTexts(Func<string, string> translate);

        event Action OnPauseClicked;
    }
}
