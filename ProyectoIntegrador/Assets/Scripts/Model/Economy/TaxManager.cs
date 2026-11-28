using System;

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
            int k = Math.Max(1, (int)Math.Ceiling(round / (double)RoundsPerTax));
            double rawTax = BaseTaxAmount * Math.Pow(TaxGrowthMultiplier, k - 1);
            if (double.IsNaN(rawTax) || double.IsInfinity(rawTax) || rawTax >= int.MaxValue)
            {
                return int.MaxValue;
            }

            return Math.Max(1, (int)Math.Round(rawTax));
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

            int clamped = Math.Max(0, currentRound);
            return RoundsPerTax - (clamped % RoundsPerTax);
        }

        public bool CanAffordTax(Player player)
        {
            return player != null && player.Balance >= CurrentTax;
        }

        public void SyncForRound(int round)
        {
            currentBlockIndex = Math.Max(1, (int)Math.Ceiling(round / (double)RoundsPerTax));
            CurrentTax = CalculateTaxForRound(currentBlockIndex * RoundsPerTax);
        }

        public void RestoreTax(int round, int nextTaxAmount)
        {
            SyncForRound(round);
            if (nextTaxAmount > 0)
            {
                CurrentTax = nextTaxAmount;
            }
        }

        public bool TryPayTax(Player player)
        {
            if (player == null || !player.TryDebit(CurrentTax))
            {
                return false;
            }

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
