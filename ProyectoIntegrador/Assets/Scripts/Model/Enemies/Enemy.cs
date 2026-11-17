namespace IncrementalExplosions.Model
{
    public abstract class Enemy : Entity
    {
        public int Health { get; protected set; }
        public int MaxHealth { get; protected set; }
        public float Speed { get; protected set; }
        public bool IsAlive => Health > 0;

        public override int Precedence => 2;
        public override bool BlocksMovement => true;

        protected Enemy(int health, float speed)
        {
            Health = health;
            MaxHealth = health;
            Speed = speed;
            collisionManager = new EnemyCollision();
        }

        public virtual void TakeDamage(int damage, Cell cell, GameManager gameManager, bool dropCoins = true)
        {
            if (!IsAlive)
            {
                return;
            }

            Health -= damage;
            if (Health <= 0)
            {
                Die(cell, gameManager, dropCoins);
            }
        }

        protected virtual void Die(Cell cell, GameManager gameManager, bool dropCoins)
        {
            cell?.RemoveEntity(this);
            gameManager?.OnEnemyKilled(this, dropCoins);
        }

        public abstract void Behaviour(GameManager gameManager);
    }
}
