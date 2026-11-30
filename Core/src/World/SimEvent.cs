using Pit.Core.Grid;

namespace Pit.Core.World
{
    public abstract record SimEvent;

    public sealed record UnitKilled(int VictimUnitId, int KillerUnitId, string? EnemyId, int? VictimCharacterId, GridPos Pos) : SimEvent;
}
