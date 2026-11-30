using Pit.Core.Grid;

namespace Pit.Core.World
{
    public sealed class GroundItem
    {
        public int Id { get; init; }
        public string ItemId { get; init; } = "";
        public int Count { get; init; }
        public GridPos Pos { get; init; }
        public int DespawnAtTick { get; init; }
    }
}
