using System.Collections.Generic;
using Pit.Core.Content;
using Pit.Core.Sim;
using Pit.Core.Stats;
using Pit.Core.Units;

namespace Pit.Core.Effects
{
    public static class EffectSystem
    {
        public static bool TryApply(Unit target, EffectDef fx, SkillDef skill, int sourceUnitId, SimRandom rng)
        {
            if (fx.IsDebuff)
            {
                int chance = skill.EffectChancePermille * 100 / (100 + target.Stats.Get(StatType.DebuffResist));
                if (!rng.RollPermille(chance)) return false;
            }

            foreach (var e in target.Effects)
            {
                if (e.EffectId != fx.Id) continue;
                e.RemainingTicks = fx.DurationTicks;
                e.SourceUnitId = sourceUnitId;
                return true;
            }
            target.Effects.Add(new ActiveEffect { EffectId = fx.Id, SourceUnitId = sourceUnitId, RemainingTicks = fx.DurationTicks });
            return true;
        }

        public static void Tick(Unit u, ContentDb db, int tick)
        {
            bool damageTick = tick % SimConstants.TicksPerSecond == 0;
            for (int i = 0; i < u.Effects.Count; i++)
            {
                var e = u.Effects[i];
                if (damageTick && !u.IsDead) // the lethal tick keeps its kill credit
                {
                    int dps = db.Effect(e.EffectId).DamagePerSecond;
                    if (dps > 0)
                    {
                        u.Hp -= dps;
                        u.LastDamagedBy = e.SourceUnitId;
                    }
                }
                e.RemainingTicks--;
            }
            u.Effects.RemoveAll(e => e.RemainingTicks <= 0);
        }

        public static IEnumerable<StatModifier> Modifiers(Unit u, ContentDb db)
        {
            foreach (var e in u.Effects)
                foreach (var m in db.Effect(e.EffectId).Modifiers)
                    yield return m;
        }
    }
}
