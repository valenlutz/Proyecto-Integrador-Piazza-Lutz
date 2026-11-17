using UnityEngine;

namespace IncrementalExplosions.Model
{
    public abstract class Entity
    {
        public Vector2Int Position { get; set; }
        protected CollisionManager collisionManager;

        // Evaluation and rendering order: 1 = Explosion, 2 = Enemy/Player, 3 = Coin
        public abstract int Precedence { get; }

        public virtual bool BlocksMovement => false;
        public virtual bool CanConsumeCoins => false;
        public virtual bool IsDestructibleByExplosion => false;

        public virtual bool CanEnterCell(Cell targetCell)
        {
            return collisionManager == null || collisionManager.CanEnter(this, targetCell);
        }

        public void CheckCollision(Cell currentCell, GameManager gameManager)
        {
            collisionManager?.ManageCollision(this, currentCell, gameManager);
        }
    }
}
