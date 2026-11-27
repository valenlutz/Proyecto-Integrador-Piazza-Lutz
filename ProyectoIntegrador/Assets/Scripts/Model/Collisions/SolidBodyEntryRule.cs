namespace IncrementalExplosions.Model
{
    public class SolidBodyEntryRule : IEntryRule
    {
        public bool CanEnter(Entity incoming, Cell targetCell)
        {
            if (incoming == null || targetCell == null)
            {
                return false;
            }

            return !(incoming.BlocksMovement && targetCell.HasBlockingEntity());
        }
    }
}
