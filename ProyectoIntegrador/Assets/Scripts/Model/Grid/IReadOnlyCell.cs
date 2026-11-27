using System.Collections.Generic;

namespace IncrementalExplosions.Model
{
    public interface IReadOnlyCell
    {
        GridPos Coordinates { get; }
        IReadOnlyList<Entity> Entities { get; }
        bool IsEmpty { get; }
    }
}
