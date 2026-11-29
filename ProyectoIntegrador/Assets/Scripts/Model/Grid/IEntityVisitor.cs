namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Double-dispatch visitor over the concrete <see cref="Entity"/> hierarchy,
    /// allowing views and external consumers to branch polymorphically without runtime type checks.
    /// </summary>
    public interface IEntityVisitor<out TResult>
    {
        TResult VisitPlayer(Player player);
        TResult VisitExplosion(Explosion explosion);
        TResult VisitCoin(Coin coin);
        TResult VisitEnemy(Enemy enemy);
        TResult VisitGhostEnemy(GhostEnemy ghost);
        TResult VisitImmolatorEnemy(ImmolatorEnemy immolator);
        TResult VisitTeleporterEnemy(TeleporterEnemy teleporter);
    }
}
