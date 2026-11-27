using System;
using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public class ExplosionSystem : IExplosionSystem
    {
        private readonly List<Explosion> activeExplosions = new List<Explosion>();
        private readonly System.Random rng;

        public IReadOnlyList<Explosion> ActiveExplosions => activeExplosions;
        public bool HasActiveExplosions => activeExplosions.Count > 0;

        public ExplosionSystem(System.Random rng = null)
        {
            this.rng = rng ?? new System.Random();
        }

        public void Clear()
        {
            activeExplosions.Clear();
        }

        public void Tick(float dt, Board board)
        {
            for (int i = activeExplosions.Count - 1; i >= 0; i--)
            {
                Explosion explosion = activeExplosions[i];
                explosion.Tick(dt);
                if (explosion.IsExpired)
                {
                    board?.RemoveEntity(explosion);
                    activeExplosions.RemoveAt(i);
                }
            }
        }

        public List<GridPos> TriggerCrossExplosion(
            Board board,
            Player player,
            ICombatEventSink eventSink,
            out bool isCritical)
        {
            if (board == null || player == null)
            {
                isCritical = false;
                return new List<GridPos>();
            }

            isCritical = rng.NextDouble() < PlayerStatsCalculator.CalculateCritChance(player.LuckLevel);
            int damage = isCritical ? player.ExplosionDamage * 2 : player.ExplosionDamage;
            List<GridPos> affectedCells = board.GetCrossCells(player.Position, player.ExplosionRadius);

            foreach (GridPos pos in affectedCells)
            {
                SpawnExplosionAt(board, pos, damage, isCritical, eventSink);
            }

            return affectedCells;
        }

        private void SpawnExplosionAt(
            Board board,
            GridPos pos,
            int damage,
            bool isCritical,
            ICombatEventSink eventSink)
        {
            var explosion = new Explosion(damage, GameBalanceConfig.ExplosionDuration, isCritical);
            activeExplosions.Add(explosion);
            board.SpawnEntity(explosion, pos, eventSink);
        }
    }
}
