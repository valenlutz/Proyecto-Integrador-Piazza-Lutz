using UnityEngine;

namespace IncrementalExplosions.Model
{
    public abstract class Entity
    {
        public Vector2Int Position { get; set; }
        protected IEntryRule entryRule;
        protected ICollisionResolver collisionResolver;

        // Evaluation and rendering order: 1 = Explosion, 2 = Enemy/Player, 3 = Coin
        public abstract int Precedence { get; }

        public virtual bool BlocksMovement => false;
        public virtual bool CanConsumeCoins => false;
        public virtual bool IsDestructibleByExplosion => false;

        public virtual bool CanEnterCell(Cell targetCell)
        {
            return entryRule == null || entryRule.CanEnter(this, targetCell);
        }

        public void CheckCollision(Cell currentCell, ICombatEventSink eventSink)
        {
            collisionResolver?.Resolve(currentCell, eventSink);
        }
    }
}
