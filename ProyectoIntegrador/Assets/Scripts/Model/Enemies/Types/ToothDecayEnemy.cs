using System;

namespace IncrementalExplosions.Model
{
    public class ToothDecayEnemy : Enemy
    {
        public const int DefaultHealth = 50;

        public override EnemyType Type => EnemyType.ToothDecay;
        public override int BaseHealth => DefaultHealth;
        public override int UnlockRound => 41;

        public ToothDecayEnemy(int health = DefaultHealth, System.Random rng = null) : base(health, 1.3f, rng) { }

        public override Enemy Create(int health, System.Random rng = null) => new ToothDecayEnemy(health, rng);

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
            foreach (GridPos dir in CardinalDirections)
            {
                MarkCellCoinsBrittle(board, Position + dir);
            }
        }

        private static void MarkCellCoinsBrittle(Board board, GridPos pos)
        {
            if (!board.IsInside(pos))
            {
                return;
            }

            foreach (Entity entity in board.GetCell(pos).Entities)
            {
                entity.MarkBrittle();
            }
        }
    }
}
