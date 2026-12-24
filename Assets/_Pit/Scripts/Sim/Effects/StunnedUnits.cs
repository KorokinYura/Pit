using Unity.Entities;

namespace Pit.Sim.Effects
{
    /// <summary>
    /// Which units a stun holds, the one read of <see cref="Stunned"/> for the systems that ask about any entity: a character that is
    /// in no location is no unit and has no tag, so nothing stuns it. A system (or a lookup struct of its own) creates it in OnCreate
    /// and updates it at the start of every OnUpdate.
    /// </summary>
    public struct StunnedUnits
    {
        private ComponentLookup<Stunned> _stunned;

        /// <summary>Takes the read-only lookup it needs; call in the system's OnCreate.</summary>
        public StunnedUnits(ref SystemState state)
        {
            _stunned = state.GetComponentLookup<Stunned>(true);
        }

        /// <summary>Brings the lookup up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _stunned.Update(ref state);
        }

        public bool Contains(Entity unit)
        {
            return _stunned.HasComponent(unit) && _stunned.IsComponentEnabled(unit);
        }
    }
}
