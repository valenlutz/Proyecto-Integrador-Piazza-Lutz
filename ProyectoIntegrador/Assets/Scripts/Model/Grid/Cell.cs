using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class Cell
    {
        private readonly List<Entity> entities = new List<Entity>();

        public Vector2Int Coordinates { get; }
        public IReadOnlyList<Entity> Entities => entities;
        public bool IsEmpty => entities.Count == 0;

        public Cell(int x, int y)
        {
            Coordinates = new Vector2Int(x, y);
        }

        public bool CanEnter(Entity incoming)
        {
            return incoming != null && incoming.CanEnterCell(this);
        }

        public void AddEntity(Entity incoming, GameManager gameManager)
        {
            if (incoming == null) return;

            incoming.Position = Coordinates;
            entities.Add(incoming);
            entities.Sort((a, b) => a.Precedence.CompareTo(b.Precedence));

            ResolveCollisions(gameManager);
        }

        public void RemoveEntity(Entity entity)
        {
            entities.Remove(entity);
        }

        public void ResolveCollisions(GameManager gameManager)
        {
            var snapshot = new List<Entity>(entities);

            foreach (Entity entity in snapshot)
            {
                if (entities.Contains(entity))
                {
                    entity.CheckCollision(this, gameManager);
                }
            }
        }

        public T GetEntity<T>() where T : Entity
        {
            foreach (Entity entity in entities)
            {
                if (entity is T match)
                {
                    return match;
                }
            }

            return null;
        }

        public bool HasBlockingEntity()
        {
            foreach (Entity entity in entities)
            {
                if (entity.BlocksMovement)
                {
                    return true;
                }
            }

            return false;
        }

        public void Clear()
        {
            entities.Clear();
        }
    }
}
