using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the between-rounds upgrade store modal.
    /// </summary>
    public interface IStoreView
    {
        void Show();
        void Hide();
        void RenderStore(
            int balance,
            IReadOnlyList<StoreItemDto> items,
            int nextTaxAmount,
            int roundsUntilTax,
            int currentRound);
        void UpdateTexts(Func<string, string> translate);

        event Action<UpgradeType> OnBuyUpgradeClicked;
        event Action OnNextRoundClicked;
    }
}
