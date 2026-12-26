using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A character's own setting: whether, under manual control and without an order or a use by hand, it walks up to the nearest
    /// enemy within DecisionRules.AutoAttackRadius and uses its basic attack (CharacterDecisionSystem). While it holds its
    /// place (ManualOrder.IsHoldingPlace) it walks to nobody. Off, it stands and hits nobody. Autobattle and orders ignore it.
    /// </summary>
    public struct AutoAttack : IComponentData
    {
        public bool IsOn;
    }
}
