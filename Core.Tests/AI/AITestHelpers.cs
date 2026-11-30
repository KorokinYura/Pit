using Pit.Core.Characters;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Sim;
using Pit.Core.Units;
using Pit.Core.World;

namespace Pit.Core.Tests.AI;

public static class AITestHelpers
{
    public static readonly ContentDb Db = TestContent.Create();

    public static (Location loc, Unit w) FieldWithWarrior(ControlMode mode, GridPos? warriorAt = null, bool wallAroundRat = false, bool killRats = true)
    {
        var baseDef = Db.Location("field");
        var blocked = new List<GridPos>();
        if (wallAroundRat)
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) blocked.Add(new GridPos(10 + dx, 10 + dy));
        var def = new LocationDef
        {
            Id = "field_test", Width = baseDef.Width, Height = baseDef.Height, Entry = baseDef.Entry,
            Blocked = blocked,
            Spawns = killRats ? baseDef.Spawns : new SpawnPointDef[0],
        };
        int n = 0;
        var loc = new Location(def, Db, new SimRandom(1), () => ++n);
        var c = new Character { Id = 1, Name = "w", ClassId = "warrior", Mode = mode };
        c.SkillBar.Set(0, "slash"); c.SkillBar.SetLooped(0, true);
        c.SkillBar.Set(1, "battle_cry");
        var w = loc.AddCharacter(c, 1, 0);
        if (warriorAt is GridPos p) w.Pos = p;
        return (loc, w);
    }

    public static void RunTicks(Location loc, int from, int to, bool manual)
    {
        var events = new List<SimEvent>();
        for (int t = from; t <= to; t++) loc.Tick(t, _ => manual, events);
    }

    public static bool KilledAny(Location loc) => loc.GroundItems.Any();
}
