using System;

namespace IncrementalExplosions.Model
{
    public class Player : Entity, IReadOnlyPlayerState
    {
        public GridPos Direction { get; private set; } = GridPos.up;
        public int Balance { get; private set; }
        public int RoundEarnings { get; private set; }
        public float MoveCooldownRemaining { get; private set; }
        public float ExplosionCooldownRemaining { get; private set; }
        public int ExplosionRadius { get; private set; } = GameBalanceConfig.BaseExplosionRadius;
        public int ExplosionDamage { get; private set; } = GameBalanceConfig.BaseExplosionDamage;
        public float ExplosionCooldown { get; private set; } = GameBalanceConfig.BaseExplosionCooldown;
        public int LuckLevel { get; private set; }

        public override int Precedence => 2;
        public override bool BlocksMovement => true;

        public Player(int initialBalance = 0)
        {
            Balance = initialBalance;
            entryRule = new SolidBodyEntryRule();
        }

        public void SetDirection(GridPos direction)
        {
            if (direction != GridPos.zero)
            {
                Direction = direction;
            }
        }

        public void SetBalance(int balance)
        {
            Balance = balance;
        }

        public void Credit(int amount)
        {
            Balance += Math.Max(0, amount);
        }

        public bool TryDebit(int amount)
        {
            if (amount < 0)
            {
                return false;
            }

            if (amount == 0)
            {
                return true;
            }

            if (Balance < amount)
            {
                return false;
            }

            Balance -= amount;
            return true;
        }

        public void AddEarnings(int amount)
        {
            RoundEarnings += Math.Max(0, amount);
        }

        public void SettleEarnings(int delta)
        {
            Balance += delta;
            RoundEarnings = 0;
        }

        public void SettleRoundEarningsToBalance()
        {
            Balance += RoundEarnings;
            RoundEarnings = 0;
        }

        public void ApplyCombatStats(PlayerCombatStats stats)
        {
            ExplosionRadius = Math.Max(1, stats.ExplosionRadius);
            ExplosionDamage = Math.Max(1, stats.ExplosionDamage);
            ExplosionCooldown = Math.Max(GameBalanceConfig.MinExplosionCooldown, stats.ExplosionCooldown);
            ExplosionCooldownRemaining = Math.Min(ExplosionCooldownRemaining, ExplosionCooldown);
            LuckLevel = Math.Max(0, stats.LuckLevel);
        }

        public void SetLuckLevel(int luckLevel)
        {
            LuckLevel = Math.Max(0, luckLevel);
        }

        public void TickCooldowns(float deltaTime)
        {
            float dt = Math.Max(0f, deltaTime);
            MoveCooldownRemaining = Math.Max(0f, MoveCooldownRemaining - dt);
            ExplosionCooldownRemaining = Math.Max(0f, ExplosionCooldownRemaining - dt);
        }

        public void StartMoveCooldown(float duration)
        {
            MoveCooldownRemaining = Math.Max(0f, duration);
        }

        public void ResetExplosionCooldown()
        {
            ExplosionCooldownRemaining = ExplosionCooldown;
        }

        public void ResetForRound(GridPos spawnPos)
        {
            Position = spawnPos;
            RoundEarnings = 0;
            MoveCooldownRemaining = 0f;
            ExplosionCooldownRemaining = ExplosionCooldown;
        }

        public override TResult Accept<TResult>(IEntityVisitor<TResult> visitor) => visitor.VisitPlayer(this);
    }
}
