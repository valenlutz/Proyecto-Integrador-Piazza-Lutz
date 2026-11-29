namespace IncrementalExplosions.Model
{
    public class Coin : Entity
    {
        public CoinType Type { get; private set; }
        public int Value { get; private set; }
        public bool IsBrittle { get; set; }

        public override bool IsDestructibleByExplosion => IsBrittle;
        public override int Precedence => 3;

        public Coin(int value = 5, CoinType type = CoinType.Bronze)
        {
            Value = value;
            Type = type;
            collisionResolver = new CoinCollision(this);
        }

        public void AddValue(int extraValue) => Value += extraValue;

        public override bool TryMergeInto(Cell cell)
        {
            Coin existingCoin = cell?.GetEntity<Coin>();
            if (existingCoin == null)
            {
                return false;
            }

            existingCoin.AddValue(Value);
            return true;
        }

        public override void MarkBrittle()
        {
            IsBrittle = true;
        }

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitCoin(this);
    }
}
