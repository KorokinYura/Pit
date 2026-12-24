using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// The exclusive buffs rule, the one place of it (Plan 06 M3): an effect is exclusive with itself and with every effect
    /// of its group (EffectBlob.GroupId), so a unit holds at most one of them, its rival for a new application. A new
    /// application replaces the rival when its level is higher, or equal and the time it would get is at least the rival's
    /// time left; otherwise it is refused, so at an equal level the longer one stays (Yura, 2026-12-22). Damage over time goes
    /// by its damage instead (Yura, 2026-12-24, for bleeding): of two applications of one effect the one that takes more a
    /// second stays, whatever their levels and times, and an equal one replaces. A stun is landed by another rule
    /// (ApplyEffectSystem).
    /// ApplyEffectSystem lands by it, the swing start and hand use refuse a buff nobody would take by it
    /// (SkillHits.CollectStartTargets), and autobattle wants a buff by it. It walks the unit's few active effects and
    /// allocates nothing. Stateless; call it through default.
    /// </summary>
    public readonly struct ExclusiveEffects
    {
        /// <summary>
        /// Whether the unit would take <paramref name="effectId"/>, an effect without damage over time, at
        /// <paramref name="level"/>: false when it holds the same effect, or an effect of the same group, at a higher level, or
        /// at the same level with more time left than the new one's.
        /// </summary>
        /// <param name="ticks">The time the new one would get: its EffectBlob.FullTicks, a debuff's shortened by the resistance.</param>
        public bool WouldTake(DynamicBuffer<ActiveEffect> effects, ContentId effectId, int level, int ticks, ref ContentBlob content)
        {
            return WouldTake(effects, effectId, level, ticks, 0, ref content, out _);
        }

        /// <summary>
        /// The same for any effect but a stun, with the index of the rival it would replace (IndexOfRival; -1 with none), for
        /// the system that lands it. Damage over time is refused only by a higher ActiveEffect.HitDamage: only debuffs have it and
        /// only buffs have groups (a content bake refuses others), so its rival is the same effect, whose interval is the same,
        /// and more a hit is more a second.
        /// </summary>
        /// <param name="hitDamage">What each hit of the new one would take (EffectRules.CalculateHitDamage); 0 without damage over time.</param>
        public bool WouldTake(DynamicBuffer<ActiveEffect> effects, ContentId effectId, int level, int ticks, int hitDamage, ref ContentBlob content, out int rival)
        {
            rival = IndexOfRival(effects, effectId, ref content);
            if (rival < 0)
            {
                return true;
            }

            var held = effects[rival];
            if (hitDamage > 0)
            {
                return held.HitDamage <= hitDamage;
            }

            return held.Level < level || (held.Level == level && held.RemainingTicks <= ticks);
        }

        /// <summary>
        /// Whether a new application at <paramref name="level"/> would change anything worth a use: the unit holds neither
        /// the effect nor one of its group at that level or higher. What autobattle wants, so it never casts a buff that
        /// would be refused (a higher level always lands) and never casts an equal one again before it ends.
        /// </summary>
        public bool WouldGain(DynamicBuffer<ActiveEffect> effects, ContentId effectId, int level, ref ContentBlob content)
        {
            return LevelHeld(effects, effectId, ref content) < level;
        }

        /// <summary>
        /// Whether a use of the skill at <paramref name="level"/> is a buff and nothing more: its effect is not a debuff, and
        /// the level neither damages, heals nor restores mana. Only such a use is refused when none of its targets would take
        /// its effect; an attack, a heal or a mana restore is used anyway, and only its effect is dropped where it isn't taken.
        /// </summary>
        public bool IsBuffOnly(ref SkillBlob skill, ref SkillLevelBlob level, ref ContentBlob content)
        {
            if (skill.EffectId.IsNone || level.Damages || level.Heals || level.RestoresMana)
            {
                return false;
            }

            int effectIndex = content.FindEffect(skill.EffectId);
            return effectIndex >= 0 && !content.Effects[effectIndex].IsDebuff;
        }

        /// <summary>
        /// The index of the effect a new application of <paramref name="effectId"/> would replace: the same effect, or an
        /// effect of its group; -1 with none. An active effect no longer in content counts by its id alone.
        /// </summary>
        public int IndexOfRival(DynamicBuffer<ActiveEffect> effects, ContentId effectId, ref ContentBlob content)
        {
            int effectIndex = content.FindEffect(effectId);
            var groupId = effectIndex >= 0 ? content.Effects[effectIndex].GroupId : default;
            for (int i = 0; i < effects.Length; i++)
            {
                var heldId = effects[i].EffectId;
                if (heldId == effectId || (!groupId.IsNone && GroupOf(heldId, ref content) == groupId))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The level of the rival on the unit (IndexOfRival); 0 with none, so a new application at any level would take it.</summary>
        private int LevelHeld(DynamicBuffer<ActiveEffect> effects, ContentId effectId, ref ContentBlob content)
        {
            int rival = IndexOfRival(effects, effectId, ref content);
            return rival >= 0 ? effects[rival].Level : 0;
        }

        private ContentId GroupOf(ContentId effectId, ref ContentBlob content)
        {
            int index = content.FindEffect(effectId);
            return index >= 0 ? content.Effects[index].GroupId : default;
        }
    }
}
