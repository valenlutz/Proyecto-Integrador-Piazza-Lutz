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
        void RenderBoard(Board board, Player player);
        void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings);
        void ShowExplosionEffect(IReadOnlyList<Vector2Int> cells);
        void ShowImmolatorDetonationEffect(IReadOnlyList<Vector2Int> cells);
        void ShowCoinCollectedEffect(Vector2Int position, int value);
    }
}
