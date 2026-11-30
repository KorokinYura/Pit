using Pit.Core.Content;

namespace Pit.Core.World
{
    public sealed class SpawnPoint
    {
        public SpawnPoint(SpawnPointDef def) { Def = def; }

        public SpawnPointDef Def { get; }
        public int? AliveUnitId { get; set; }
        public int RespawnAtTick { get; set; }
    }
}
