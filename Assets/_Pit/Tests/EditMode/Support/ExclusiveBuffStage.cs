using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// What the exclusive buff tests of the swing start and of autobattle set and read on a unit of a test world: an effect
    /// put on directly, the level of one, a skill's cooldown and an item count.
    /// </summary>
    public sealed class ExclusiveBuffStage
    {
        private readonly SimTestWorld _sim;

        public ExclusiveBuffStage(SimTestWorld sim)
        {
            _sim = sim;
        }

        /// <summary>Puts the effect on the unit as if applied (its source the unit itself unless given).</summary>
        public void AddEffect(Entity unit, string effectKey, int level, int powerPercent = 100, int remainingTicks = 10000, Entity source = default)
        {
            var effect = new ActiveEffect
            {
                EffectId = new ContentId(effectKey),
                Source = source == Entity.Null ? unit : source,
                Level = level,
                PowerPercent = powerPercent,
                RemainingTicks = remainingTicks,
            };
            _sim.EntityManager.GetBuffer<ActiveEffect>(unit).Add(effect);
        }

        /// <summary>The effect on the unit; default (level 0) without it.</summary>
        public ActiveEffect EffectOf(Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return _sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().SingleOrDefault(effect => effect.EffectId == id);
        }

        /// <summary>The level of the effect on the unit; 0 without it.</summary>
        public int LevelOf(Entity unit, string effectKey)
        {
            return EffectOf(unit, effectKey).Level;
        }

        /// <summary>Whether the unit's skill is ready in the current tick: false while a cooldown it started runs.</summary>
        public bool IsReady(Entity unit, string skillKey)
        {
            return new SkillCooldownEditor(_sim.EntityManager.GetBuffer<SkillCooldown>(unit)).IsReady(new ContentId(skillKey), _sim.CurrentTick);
        }

        public int CountOf(Entity unit, string itemKey)
        {
            var id = new ContentId(itemKey);
            return _sim.EntityManager.GetBuffer<InventorySlot>(unit).AsNativeArray().ToArray().Where(slot => slot.ItemId == id).Sum(slot => slot.Count);
        }
    }
}
