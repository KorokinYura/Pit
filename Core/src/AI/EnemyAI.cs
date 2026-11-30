using Pit.Core.Combat;
using Pit.Core.Content;
using Pit.Core.Units;
using Pit.Core.World;

namespace Pit.Core.AI
{
    public static class EnemyAI
    {
        public static void Think(Unit u, Location loc, int tick)
        {
            var def = u.Enemy;
            if (def == null) return;

            Unit? target = null;
            foreach (var o in loc.Units)
            {
                if (o.IsDead || o.Team != Team.Players) continue;
                int d = u.Pos.DistanceTo(o.Pos);
                if (d > def.AggroRange) continue;
                if (target == null || d < u.Pos.DistanceTo(target.Pos)) target = o; // ascending Id: ties keep the lower Id
            }

            if (target == null)
            {
                loc.TryStep(u, u.Home, 0, tick);
                return;
            }

            foreach (var skillId in def.SkillIds)
            {
                var r = SkillSystem.TryUse(u, loc.Db.Skill(skillId), target, loc.Units, loc.Db, loc.Rng, tick, false);
                if (r == SkillUseResult.Used) return;
            }

            var basic = loc.Db.Skill(def.BasicAttackSkillId);
            if (u.Pos.DistanceTo(target.Pos) <= basic.Range)
                SkillSystem.TryUse(u, basic, target, loc.Units, loc.Db, loc.Rng, tick, true);
            else
                loc.TryStep(u, target.Pos, basic.Range, tick);
        }
    }
}
