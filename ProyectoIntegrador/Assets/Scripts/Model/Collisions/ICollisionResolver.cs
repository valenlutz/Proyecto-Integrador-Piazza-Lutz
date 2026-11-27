namespace IncrementalExplosions.Model
{
    public interface ICollisionResolver
    {
        void Resolve(Cell currentCell, ICombatEventSink eventSink);
    }
}
