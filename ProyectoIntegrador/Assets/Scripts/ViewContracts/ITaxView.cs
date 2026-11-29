using System;

namespace IncrementalExplosions.ViewContracts
{
    /// <summary>
    /// View contract for the periodic factory tax audit modal (every 5 rounds).
    /// </summary>
    public interface ITaxView
    {
        void Show();
        void Hide();
        void ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round);
        void UpdateTexts(Func<string, string> translate);

        event Action OnConfirmTaxClicked;
    }
}
