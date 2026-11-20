using System;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class ToothDecayEnemy : Enemy
    {
        public override EnemyType Type => EnemyType.ToothDecay;

        public ToothDecayEnemy(int health = 50, System.Random rng = null) : base(health, 1.3f, rng) { }

        public override void OnSpawned(GameManager gameManager)
        {
            MarkNearbyCoinsBrittle(gameManager?.Board);
        }

        protected override void OnMoved(GameManager gameManager)
        {
            MarkNearbyCoinsBrittle(gameManager?.Board);
        }

        public override void Behaviour(GameManager gameManager)
        {
            if (gameManager == null)
            {
                return;
            }

            Coin targetCoin = FindNearestEntity<Coin>(gameManager.Board, c => !c.IsBrittle);
            if (targetCoin != null)
            {
                StepTowards(targetCoin.Position, gameManager);
            }
            else
            {
                TryMoveRandomly(gameManager);
            }

            MarkNearbyCoinsBrittle(gameManager.Board);
        }

        public override int GetCoinDropCount(System.Random rng)
        {
            return (rng ?? RandomSource).Next(2, 4);
        }

        private void MarkNearbyCoinsBrittle(Board board)
        {
            if (board == null)
            {
                return;
            }

            MarkCellCoinsBrittle(board, Position);
            foreach (Vector2Int dir in CardinalDirections)
            {
                MarkCellCoinsBrittle(board, Position + dir);
            }
        }

        private static void MarkCellCoinsBrittle(Board board, Vector2Int pos)
        {
            if (!board.IsInside(pos))
            {
                return;
            }

            foreach (Entity entity in board.GetCell(pos).Entities)
            {
                if (entity is Coin coin)
                {
                    coin.IsBrittle = true;
                }
            }
        }
    }
}
