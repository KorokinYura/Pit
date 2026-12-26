using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Breaks off what a unit is doing, a swing or a charge, whose cooldown and mana stay spent: a move or follow order does
    /// (ManualCommandSystem), a stun (ApplyEffectSystem) and a push (ApplyPushSystem). Made in OnUpdate from up-to-date lookups.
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

        /// <summary>The unit must be one in a location; an enemy has no charge.</summary>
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
