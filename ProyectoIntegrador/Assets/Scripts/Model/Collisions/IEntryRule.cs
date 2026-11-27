namespace IncrementalExplosions.Model
{
    public interface IEntryRule
    {
        bool CanEnter(Entity incoming, Cell targetCell);
    }
}
