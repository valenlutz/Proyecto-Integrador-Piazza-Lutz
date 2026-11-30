namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Polymorphic coin tier encapsulating luck-upgrade eligibility and promotion transitions.
    /// Eliminates enum-based conditionals when upgrading dropped coin tiers.
    /// </summary>
    public abstract class CoinTier
    {
        public abstract CoinType Type { get; }
        public virtual bool CanUpgradeByLuck => false;
        public virtual CoinTier Upgrade() => this;
    }

    public sealed class BronzeCoinTier : CoinTier
    {
        public static readonly BronzeCoinTier Instance = new BronzeCoinTier();

        public override CoinType Type => CoinType.Bronze;
        public override bool CanUpgradeByLuck => true;
        public override CoinTier Upgrade() => SilverCoinTier.Instance;
    }

    public sealed class SilverCoinTier : CoinTier
    {
        public static readonly SilverCoinTier Instance = new SilverCoinTier();

        public override CoinType Type => CoinType.Silver;
        public override bool CanUpgradeByLuck => true;
        public override CoinTier Upgrade() => GoldCoinTier.Instance;
    }

    public sealed class GoldCoinTier : CoinTier
    {
        public static readonly GoldCoinTier Instance = new GoldCoinTier();

        public override CoinType Type => CoinType.Gold;
    }

    public sealed class GoldenTicketCoinTier : CoinTier
    {
        public static readonly GoldenTicketCoinTier Instance = new GoldenTicketCoinTier();

        public override CoinType Type => CoinType.GoldenTicket;
    }
}
