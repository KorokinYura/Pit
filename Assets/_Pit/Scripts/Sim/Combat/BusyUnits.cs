using Pit.Sim.Movement;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Which units start nothing new now: one whose swing is still to land, one on its charge, and one a knockback carries. The
    /// one answer for the decisions, for a use by hand (it waits) and for the swing start; a stunned unit's use is refused instead
    /// (SkillUsability).
    /// A system creates it in OnCreate and updates it at the start of every OnUpdate.
    /// </summary>
    public struct BusyUnits
    {
        private ComponentLookup<Swing> _swings;
        private ComponentLookup<Push> _pushes;
        private ComponentLookup<Charge> _charges;

        /// <summary>Takes the read-only lookups it needs; call in the system's OnCreate.</summary>
        public BusyUnits(ref SystemState state)
        {
            _swings = state.GetComponentLookup<Swing>(true);
            _pushes = state.GetComponentLookup<Push>(true);
            _charges = state.GetComponentLookup<Charge>(true);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _swings.Update(ref state);
            _pushes.Update(ref state);
            _charges.Update(ref state);
        }

        /// <summary>False for whoever is no unit (in the hub, or gone).</summary>
        public bool IsBusy(Entity unit)
        {
            return (_swings.HasComponent(unit) && _swings.IsComponentEnabled(unit))
                || (_pushes.HasComponent(unit) && _pushes.IsComponentEnabled(unit))
                || TryGetCharge(unit, out _);
        }

        /// <summary>The charge the unit is on; false for one broken off (Charge.IsCancelled), which holds nobody any more.</summary>
        public bool TryGetCharge(Entity unit, out Charge charge)
        {
            // The bit first: most who are asked don't charge, and nothing is copied for them.
            if (!_charges.HasComponent(unit) || !_charges.IsComponentEnabled(unit))
            {
                charge = default;
                return false;
            }

            charge = _charges[unit];
            return !charge.IsCancelled;
        }
    }
}
