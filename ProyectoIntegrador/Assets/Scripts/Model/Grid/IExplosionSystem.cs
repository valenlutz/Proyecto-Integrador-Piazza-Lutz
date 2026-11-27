using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public interface IExplosionSystem
    {
        IReadOnlyList<Explosion> ActiveExplosions { get; }
        bool HasActiveExplosions { get; }
        void Clear();
        void Tick(float dt, Board board);
        List<GridPos> TriggerCrossExplosion(Board board, Player player, ICombatEventSink eventSink, out bool isCritical);
    }
}
