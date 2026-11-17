namespace IncrementalExplosions.Model
{
    public abstract class CollisionManager
    {
        public virtual bool CanEnter(Entity incoming, Cell targetCell) => true;

        public abstract void ManageCollision(Entity self, Cell currentCell, GameManager gameManager);
    }
}
