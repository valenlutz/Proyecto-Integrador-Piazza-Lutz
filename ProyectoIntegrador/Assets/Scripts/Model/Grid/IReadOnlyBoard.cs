namespace IncrementalExplosions.Model
{
    public interface IReadOnlyBoard
    {
        int Width { get; }
        int Height { get; }
        bool IsInside(GridPos pos);
        IReadOnlyCell GetReadOnlyCell(int x, int y);
        IReadOnlyCell GetReadOnlyCell(GridPos pos);
    }
}
