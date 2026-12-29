using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// A character's own setting for autobattle: whether it walks to ground loot (CharacterDecisionSystem). Off, loot changes none
    /// of its decisions. What it passes it picks up either way (LootPickupSystem), and under manual control it never walks to loot
    /// by itself.
    /// </summary>
    public struct AutoLoot : IComponentData
    {
        public bool IsOn;
    }
}
