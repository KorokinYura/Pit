using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A character's own setting, for both control modes: whether it uses its basic attack without an attack order
    /// (CharacterDecisionSystem).
    /// On autobattle: on, it fights with it between the looped skills; off, it waits for its looped attack skills at their reach,
    /// or without any keeps to its leader.
    /// Under manual control, without an order or a use by hand: on, it walks up to the nearest enemy within
    /// DecisionRules.AutoAttackRadius, or while it holds its place (ManualOrder.IsHoldingPlace) to nobody; off, it stands.
    /// </summary>
    public struct AutoAttack : IComponentData
    {
        public bool IsOn;
    }
}
