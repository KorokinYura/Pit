using System.Collections.Generic;
using Pit.Core.Combat;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.Units;
using Pit.Core.World;

namespace Pit.Core.AI
{
    public static class CharacterAI
    {
        public const int LootSafeRadius = 5;

        public static void ThinkAuto(Unit u, Location loc, int tick)
        {
            var c = u.Character;
            if (c == null) return;
            // Manual orders only live while the group is observed; an unobserved manual unit drops them.
            u.MoveTarget = null;
            u.TargetUnitId = null;
            var db = loc.Db;
            var basic = db.Skill(db.Class(c.ClassId).BasicAttackSkillId);
            if (!CanAct(u, basic, tick)) return; // every branch below would only wait this tick
            var enemies = SortedEnemies(u, loc);

            // (1) looped skills, in bar order, except the basic attack
            Unit? target = null;
            bool targetResolved = false;
            foreach (var skillId in c.SkillBar.LoopedSkillsInOrder())
            {
                if (skillId == basic.Id) continue;
                var skill = db.Skill(skillId);
                switch (skill.Target)
                {
                    case SkillTarget.Self:
                    case SkillTarget.Group:
                        if (skill.EffectId == null || HasEffect(u, skill.EffectId)) continue;
                        if (SkillSystem.TryUse(u, skill, null, loc.Units, db, loc.Rng, tick, false) == SkillUseResult.Used) return;
                        break;
                    case SkillTarget.Ally:
                        if (skill.EffectId == null) continue;
                        foreach (var a in loc.Units)
                        {
                            if (a == u || a.IsDead || a.Team != u.Team || a.GroupId != u.GroupId || u.GroupId == null) continue;
                            if (HasEffect(a, skill.EffectId)) continue;
                            if (SkillSystem.TryUse(u, skill, a, loc.Units, db, loc.Rng, tick, false) == SkillUseResult.Used) return;
                        }
                        break;
                    case SkillTarget.Enemy:
                        if (!targetResolved) { target = PickReachable(u, loc, enemies, basic.Range); targetResolved = true; }
                        if (target != null && SkillSystem.TryUse(u, skill, target, loc.Units, db, loc.Rng, tick, false) == SkillUseResult.Used) return;
                        break;
                }
            }

            // (2) fetch loot when no enemy is close
            if (!AnyWithin(enemies, u.Pos, LootSafeRadius) && TryFetchLoot(u, loc, tick)) return;

            // (3) nearest reachable enemy
            if (!targetResolved) target = PickReachable(u, loc, enemies, basic.Range);
            if (target == null) return; // (4) idle
            AttackOrApproach(u, loc, basic, target, tick);
        }

        public static void ThinkManual(Unit u, Location loc, int tick)
        {
            var c = u.Character;
            if (c == null) return;
            var basic = loc.Db.Skill(loc.Db.Class(c.ClassId).BasicAttackSkillId);

            if (u.MoveTarget is GridPos mt)
            {
                if (loc.HasArrived(u, mt, 0)) u.MoveTarget = null;
                else
                {
                    if (!loc.TryStep(u, mt, 0, tick)) u.MoveTarget = null; // unreachable
                    else if (loc.HasArrived(u, mt, 0)) u.MoveTarget = null;
                    return;
                }
            }

            if (u.TargetUnitId is int tid)
            {
                Unit? t = null;
                foreach (var o in loc.Units) if (o.Id == tid) { t = o; break; }
                if (t == null || t.IsDead || t.Team == u.Team) u.TargetUnitId = null;
                else { AttackOrApproach(u, loc, basic, t, tick); return; }
            }

            foreach (var e in SortedEnemies(u, loc))
            {
                if (u.Pos.DistanceTo(e.Pos) > basic.Range) break;
                SkillSystem.TryUse(u, basic, e, loc.Units, loc.Db, loc.Rng, tick, true);
                return;
            }
        }

        private static void AttackOrApproach(Unit u, Location loc, SkillDef basic, Unit target, int tick)
        {
            if (u.Pos.DistanceTo(target.Pos) <= basic.Range)
                SkillSystem.TryUse(u, basic, target, loc.Units, loc.Db, loc.Rng, tick, true);
            else
                loc.TryStep(u, target.Pos, basic.Range, tick);
        }

        /// <summary>The unit may move, or its basic attack or a looped skill is off cooldown.</summary>
        private static bool CanAct(Unit u, SkillDef basic, int tick)
        {
            if (tick >= u.NextMoveTick || SkillSystem.IsReady(u, basic.Id, tick)) return true;
            foreach (var skillId in u.Character!.SkillBar.LoopedSkillsInOrder())
                if (SkillSystem.IsReady(u, skillId, tick)) return true;
            return false;
        }

        private static bool HasEffect(Unit u, string effectId)
        {
            foreach (var e in u.Effects) if (e.EffectId == effectId) return true;
            return false;
        }

        private static bool AnyWithin(List<Unit> enemies, GridPos pos, int radius)
        {
            foreach (var e in enemies) if (pos.DistanceTo(e.Pos) <= radius) return true;
            return false;
        }

        /// <summary>Living enemies ordered by distance, then Id.</summary>
        private static List<Unit> SortedEnemies(Unit u, Location loc)
        {
            var list = new List<Unit>();
            foreach (var o in loc.Units)
                if (!o.IsDead && o.Team != u.Team) list.Add(o);
            list.Sort((a, b) =>
            {
                int c = u.Pos.DistanceTo(a.Pos).CompareTo(u.Pos.DistanceTo(b.Pos));
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            return list;
        }

        /// <summary>Nearest enemy the unit can get within range of; one flood from the unit answers for all of them.</summary>
        private static Unit? PickReachable(Unit u, Location loc, List<Unit> sortedEnemies, int range)
        {
            Pathfinder? reach = null;
            foreach (var e in sortedEnemies)
            {
                if (u.Pos.DistanceTo(e.Pos) <= range) return e;
                reach ??= loc.FloodFrom(u);
                if (reach.CanReach(e.Pos, range)) return e;
            }
            return null;
        }

        private static bool TryFetchLoot(Unit u, Location loc, int tick)
        {
            var inv = u.Character!.Inventory;
            var items = new List<GroundItem>();
            foreach (var g in loc.GroundItems)
                if (g.Count > 0 && inv.CanAcceptAny(loc.Db.Item(g.ItemId))) items.Add(g);
            items.Sort((a, b) =>
            {
                int c = u.Pos.DistanceTo(a.Pos).CompareTo(u.Pos.DistanceTo(b.Pos));
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            foreach (var g in items)
            {
                if (g.Pos == u.Pos) return true; // picked up at the end of this tick
                if (loc.IsOccupiedByOther(g.Pos, u)) continue; // someone stands on it; units never share a tile
                if (loc.TryStep(u, g.Pos, 0, tick)) return true;
            }
            return false;
        }
    }
}
