using System;

namespace IncrementalExplosions.Model
{
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public int x { get; }
        public int y { get; }

        public static readonly GridPos zero = new GridPos(0, 0);
        public static readonly GridPos up = new GridPos(0, 1);
        public static readonly GridPos down = new GridPos(0, -1);
        public static readonly GridPos left = new GridPos(-1, 0);
        public static readonly GridPos right = new GridPos(1, 0);

        public GridPos(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static GridPos operator +(GridPos a, GridPos b) => new GridPos(a.x + b.x, a.y + b.y);
        public static GridPos operator -(GridPos a, GridPos b) => new GridPos(a.x - b.x, a.y - b.y);
        public static GridPos operator *(GridPos a, int scalar) => new GridPos(a.x * scalar, a.y * scalar);
        public static GridPos operator *(int scalar, GridPos a) => new GridPos(a.x * scalar, a.y * scalar);
        public static GridPos operator -(GridPos a) => new GridPos(-a.x, -a.y);
        public static bool operator ==(GridPos a, GridPos b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(GridPos a, GridPos b) => !(a == b);

        public bool Equals(GridPos other) => x == other.x && y == other.y;
        public override bool Equals(object obj) => obj is GridPos other && Equals(other);
        public override int GetHashCode() => unchecked((x * 397) ^ y);
        public override string ToString() => $"({x}, {y})";
    }
}
