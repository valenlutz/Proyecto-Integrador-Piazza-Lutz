using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class TaxManager
    {
        public const int RoundsPerTax = 5;
        public const int BaseTaxAmount = 100;
        public const float TaxGrowthMultiplier = 1.6f;

        private int currentBlockIndex = 1;

        public int CurrentTax { get; private set; } = BaseTaxAmount;

        public int CalculateTaxForRound(int round)
        {
            int k = Mathf.Max(1, Mathf.CeilToInt(round / (float)RoundsPerTax));
            return Mathf.RoundToInt(BaseTaxAmount * Mathf.Pow(TaxGrowthMultiplier, k - 1));
        }

        public bool IsTaxRound(int round)
        {
            return round > 0 && round % RoundsPerTax == 0;
        }

        public int GetRoundsUntilNextTax(int currentRound)
        {
            if (IsTaxRound(currentRound))
            {
                return 0;
            }

            int clamped = Mathf.Max(0, currentRound);
            return RoundsPerTax - (clamped % RoundsPerTax);
        }

        public bool CanAffordTax(Player player)
        {
            return player != null && player.Balance >= CurrentTax;
        }

        public void SyncForRound(int round)
        {
            currentBlockIndex = Mathf.Max(1, Mathf.CeilToInt(round / (float)RoundsPerTax));
            CurrentTax = CalculateTaxForRound(currentBlockIndex * RoundsPerTax);
        }

        public bool TryPayTax(Player player)
        {
            if (!CanAffordTax(player))
            {
                return false;
            }

            player.Balance -= CurrentTax;
            currentBlockIndex++;
            CurrentTax = CalculateTaxForRound(currentBlockIndex * RoundsPerTax);
            return true;
        }

        public void Reset()
        {
            currentBlockIndex = 1;
            CurrentTax = BaseTaxAmount;
        }
    }
}
