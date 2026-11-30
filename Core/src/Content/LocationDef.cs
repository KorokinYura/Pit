using System.Collections.Generic;
using Pit.Core.Grid;

namespace Pit.Core.Content
{
    public sealed class SpawnPointDef
    {
        public GridPos Pos { get; init; }
        public string EnemyId { get; init; } = "";
        public int RespawnTicks { get; init; }
    }

    public sealed class LocationDef
    {
        public string Id { get; init; } = "";
        public int Width { get; init; }
        public int Height { get; init; }
        public IReadOnlyList<GridPos> Blocked { get; init; } = new GridPos[0];
        public IReadOnlyList<SpawnPointDef> Spawns { get; init; } = new SpawnPointDef[0];
        public GridPos Entry { get; init; }
    }
}
