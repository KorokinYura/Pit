using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A blow back that waits since a parry: SkillImpactSystem enables it, CounterSystem ends it CombatRules.CounterDelayTicks
    /// later. While it is enabled another parry leaves it alone. A passage (UnitFactory.MoveUnit) and a recall (RecallGroupSystem)
    /// end it too. On characters alone (CharacterFactory), disabled, and not saved.
    /// </summary>
    public struct Counter : IComponentData, IEnableableComponent
    {
        /// <summary>Whose blow was parried. It may have died, left or been destroyed since.</summary>
        public Entity Target;
        /// <summary>The tick of the parry.</summary>
        public uint StartTick;
    }
}
