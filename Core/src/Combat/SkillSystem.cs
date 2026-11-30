using System.Collections.Generic;
using Pit.Core.Content;
using Pit.Core.Effects;
using Pit.Core.Sim;
using Pit.Core.Stats;
using Pit.Core.Units;

namespace Pit.Core.Combat
{
    public static class SkillSystem
    {
        /// <summary>The skill's cooldown has run out (or never started) for this unit.</summary>
        public static bool IsReady(Unit user, string skillId, int tick) =>
            !user.ReadyAtTick.TryGetValue(skillId, out int readyAt) || tick >= readyAt;

        public static SkillUseResult TryUse(Unit user, SkillDef skill, Unit? target, IReadOnlyList<Unit> allies,
            ContentDb db, SimRandom rng, int tick, bool isBasicAttack)
        {
            if (!IsReady(user, skill.Id, tick))
                return SkillUseResult.OnCooldown;

            var targets = new List<Unit>();
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    targets.Add(user);
                    break;
                case SkillTarget.Enemy:
                    if (target == null || target.IsDead || target.Team == user.Team) return SkillUseResult.InvalidTarget;
                    if (user.Pos.DistanceTo(target.Pos) > skill.Range) return SkillUseResult.OutOfRange;
                    targets.Add(target);
                    break;
                case SkillTarget.Ally:
                    if (target == null || target.IsDead || target.Team != user.Team) return SkillUseResult.InvalidTarget;
                    if (user.Pos.DistanceTo(target.Pos) > skill.Range) return SkillUseResult.OutOfRange;
                    targets.Add(target);
                    break;
                case SkillTarget.Group:
                    targets.Add(user);
                    if (user.GroupId != null)
                        foreach (var a in allies)
                            if (a != user && !a.IsDead && a.GroupId == user.GroupId) targets.Add(a);
                    break;
            }

            EffectDef? fx = skill.EffectId != null ? db.Effect(skill.EffectId) : null;
            int damagePercent = skill.Target == SkillTarget.Enemy ? skill.DamagePercent : 0; // only hostile skills deal damage
            foreach (var t in targets)
            {
                int dmg = CombatRules.Damage(user.Stats.Get(StatType.Attack), damagePercent, t.Stats.Get(StatType.Defense));
                if (dmg > 0)
                {
                    t.Hp -= dmg;
                    t.LastDamagedBy = user.Id;
                }
                if (fx != null) EffectSystem.TryApply(t, fx, skill, user.Id, rng);
            }

            user.ReadyAtTick[skill.Id] = tick + CombatRules.CooldownTicks(skill, isBasicAttack, user.Stats.Get(StatType.AttackSpeed));
            return SkillUseResult.Used;
        }
    }
}
