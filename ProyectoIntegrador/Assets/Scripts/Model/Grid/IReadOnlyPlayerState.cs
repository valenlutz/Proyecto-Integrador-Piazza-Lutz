namespace IncrementalExplosions.Model
{
    public interface IReadOnlyPlayerState
    {
        GridPos Position { get; }
        GridPos Direction { get; }
        int Balance { get; }
        int RoundEarnings { get; }
        int ExplosionRadius { get; }
        int ExplosionDamage { get; }
        float ExplosionCooldown { get; }
        int LuckLevel { get; }
    }
}
