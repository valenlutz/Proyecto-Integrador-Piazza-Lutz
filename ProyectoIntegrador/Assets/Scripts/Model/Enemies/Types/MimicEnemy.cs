using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class MimicEnemy : Enemy
    {
        public override EnemyType Type => EnemyType.Mimic;

        public MimicEnemy(int health = 45, System.Random rng = null) : base(health, 0f, rng) { }

        public override void Tick(float deltaTime, GameManager gameManager) { }

        public override void Behaviour(GameManager gameManager) { }

        public override void ApplySpawnVariation(System.Random rng = null) { }

        public override void OnPlayerMoved(Vector2Int playerDirection, GameManager gameManager)
        {
            if (!IsAlive || gameManager == null || playerDirection == Vector2Int.zero)
            {
                return;
            }

            TryMoveTo(Position - playerDirection, gameManager);
        }

        public override int GetCoinDropCount(System.Random rng) => 2;
    }
}
