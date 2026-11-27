using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public interface IExplosionSystem
    {
        IReadOnlyList<Explosion> ActiveExplosions { get; }
        bool HasActiveExplosions { get; }
        void Clear();
        void Tick(float dt, Board board);
        List<Vector2Int> TriggerCrossExplosion(Board board, Player player, ICombatEventSink eventSink, out bool isCritical);
    }
}
