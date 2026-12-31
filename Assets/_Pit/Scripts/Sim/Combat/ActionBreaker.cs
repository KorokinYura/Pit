using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Breaks off what a unit is doing, a swing or a charge, whose cooldown and mana stay spent: a stun (ApplyEffectSystem), a
    /// push (ApplyPushSystem), a stop order (ManualCommandSystem) and a passage (UsePassageSystem) whatever it is, a move, follow or approach order only a basic attack.
    /// Made in OnUpdate from up-to-date lookups.
    /// </summary>
    public struct ActionBreaker
    {
        private ComponentLookup<Swing> _swings;
        private ComponentLookup<Charge> _charges;

        public ActionBreaker(ComponentLookup<Swing> swings, ComponentLookup<Charge> charges)
        {
            _swings = swings;
            _charges = charges;
        }

        /// <summary>
        /// Breaks off the swing of a basic attack, a pair's second blow included. A skill's cast, its later hits and a charge go on,
        /// so a stray click costs no spell.
        /// </summary>
        public void BreakBasicAttack(Entity unit, ref ContentBlob content)
        {
            if (!_swings.IsComponentEnabled(unit))
            {
                return;
            }

            int skill = content.FindSkill(_swings[unit].SkillId);
            if (skill >= 0 && content.Skills[skill].IsBasicAttack)
            {
                _swings.SetComponentEnabled(unit, false);
            }
        }

        /// <summary>The unit must be one in a location; most enemies have no charge.</summary>
        public void Break(Entity unit)
        {
            _swings.SetComponentEnabled(unit, false);
            if (_charges.HasComponent(unit) && _charges.IsComponentEnabled(unit))
            {
                _charges.GetRefRW(unit).ValueRW.IsCancelled = true;
            }
        }
    }
}
