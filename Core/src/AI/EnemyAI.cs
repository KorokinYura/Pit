using Pit.Core.Combat;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Stats;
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
            if (!CanAct(u, def, tick)) return; // every branch below would only wait this tick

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
                StepOrWait(u, loc, u.Home, 0, tick);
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
                StepOrWait(u, loc, target.Pos, basic.Range, tick);
        }

        /// <summary>The unit may move, or its basic attack or one of its skills is off cooldown.</summary>
        private static bool CanAct(Unit u, EnemyDef def, int tick)
        {
            if (tick >= u.NextMoveTick || SkillSystem.IsReady(u, def.BasicAttackSkillId, tick)) return true;
            foreach (var skillId in def.SkillIds)
                if (SkillSystem.IsReady(u, skillId, tick)) return true;
            return false;
        }

        /// <summary>A failed search spends the move slot, so an unreachable goal is retried at walking pace, not every tick.</summary>
        private static void StepOrWait(Unit u, Location loc, GridPos goal, int range, int tick)
        {
            if (!loc.TryStep(u, goal, range, tick))
                u.NextMoveTick = tick + CombatRules.MoveIntervalTicks(u.Stats.Get(StatType.MoveSpeed));
        }
    }
}
