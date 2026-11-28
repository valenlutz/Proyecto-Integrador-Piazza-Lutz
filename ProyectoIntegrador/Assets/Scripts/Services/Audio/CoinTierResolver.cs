using IncrementalExplosions.Model;

namespace IncrementalExplosions.Services
{
    public enum CoinValueTier
    {
        Bronze,
        Silver,
        Gold,
        GoldenTicket
    }

    public static class CoinTierResolver
    {
        public static CoinValueTier Resolve(int value)
        {
            if (value >= (int)CoinType.GoldenTicket)
            {
                return CoinValueTier.GoldenTicket;
            }

            if (value >= (int)CoinType.Gold)
            {
                return CoinValueTier.Gold;
            }

            if (value >= (int)CoinType.Silver)
            {
                return CoinValueTier.Silver;
            }

            return CoinValueTier.Bronze;
        }
    }
}
