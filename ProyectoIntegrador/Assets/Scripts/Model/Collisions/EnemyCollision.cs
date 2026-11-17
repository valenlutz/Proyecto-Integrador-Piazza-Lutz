namespace IncrementalExplosions.Model
{
    public class EnemyCollision : CollisionManager
    {
        public override bool CanEnter(Entity incoming, Cell targetCell)
        {
            if (incoming.BlocksMovement && targetCell.HasBlockingEntity())
            {
                return false;
            }

            return true;
        }

        public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
        {
            // Movement blocking is enforced in CanEnter before entering the cell.
        }
    }
}
